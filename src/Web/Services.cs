using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using UniversalTvRemote;

namespace TvRemote.Web;

public sealed record TvProfile(Guid Id, string Name, string Address, GoogleTvPairing Pairing, string? MacAddress = null)
{
    public TvSummary Summary() => new(Id, Name, Address, MacAddress);
}
public sealed record TvSummary(Guid Id, string Name, string Address, string? MacAddress);

public sealed class ProfileStore
{
    private readonly string path;
    private readonly object gate = new();
    private List<TvProfile> profiles;

    public ProfileStore()
    {
        var directory = Path.GetFullPath(Environment.GetEnvironmentVariable("TVREMOTE_DATA") ?? "data");
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        path = Path.Combine(directory, "profiles.json");
        // Fail visibly on corrupt data instead of silently losing TV credentials.
        profiles = File.Exists(path) ? JsonSerializer.Deserialize<List<TvProfile>>(File.ReadAllText(path))
            ?? throw new IOException("Invalid profile store.") : [];
    }

    public TvSummary[] List() { lock (gate) return profiles.Select(p => p.Summary()).ToArray(); }
    public TvProfile Get(Guid id) { lock (gate) return profiles.Find(p => p.Id == id) ?? throw new KeyNotFoundException(); }
    public TvProfile Save(string name, string address, GoogleTvPairing pairing)
    {
        lock (gate)
        {
            var existing = profiles.Find(p => p.Address == address);
            var profile = new TvProfile(existing?.Id ?? Guid.NewGuid(), name, address, pairing, existing?.MacAddress);
            var updated = profiles.Where(p => p.Address != address).Append(profile).ToList();
            Persist(updated);
            profiles = updated;
            return profile;
        }
    }
    public TvSummary Update(Guid id, string? name, string? address, string? macAddress)
    {
        var ip = LanAddress.Parse(address).ToString();
        name = ValidateName(name);
        var mac = NormalizeMac(macAddress);
        lock (gate)
        {
            var existing = profiles.Find(p => p.Id == id) ?? throw new KeyNotFoundException();
            if (profiles.Any(p => p.Id != id && p.Address == ip)) throw new InvalidOperationException("Ця адреса вже належить іншому профілю.");
            var changed = existing with { Name = name, Address = ip, MacAddress = mac };
            var updated = profiles.Select(p => p.Id == id ? changed : p).ToList();
            Persist(updated);
            profiles = updated;
            return changed.Summary();
        }
    }
    public static string ValidateName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 80 ? name.Trim()
            : throw new ArgumentException("Назва має містити від 1 до 80 символів.");
    public static string? NormalizeMac(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var mac = value.Trim().Replace(":", "").Replace("-", "");
        if (mac.Length != 12 || !mac.All(Uri.IsHexDigit)) throw new ArgumentException("MAC має містити 6 шістнадцяткових байтів.");
        var bytes = Convert.FromHexString(mac);
        if (bytes.All(b => b == 0) || (bytes[0] & 1) != 0) throw new ArgumentException("Вкажи unicast MAC телевізора.");
        return string.Join(":", bytes.Select(b => b.ToString("X2")));
    }
    public void Delete(Guid id)
    {
        lock (gate)
        {
            if (!profiles.Any(p => p.Id == id)) throw new KeyNotFoundException();
            var updated = profiles.Where(p => p.Id != id).ToList();
            Persist(updated);
            profiles = updated;
        }
    }
    private void Persist(List<TvProfile> updated)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(updated));
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(temporary, path, overwrite: true);
    }
}

public static class LanAddress
{
    public static IPAddress Parse(string? value)
    {
        if (!IPAddress.TryParse(value, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("Введи приватну IPv4-адресу телевізора.");
        var b = ip.GetAddressBytes();
        if (!(b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168)))
            throw new ArgumentException("Підтримуються лише приватні IPv4-адреси локальної мережі.");
        return ip;
    }
}


// The browser can leave at any point; timeout and host shutdown always close TV TLS.
public sealed class PairingService(ProfileStore store, GoogleTvTransport transport,
    IHostApplicationLifetime lifetime, ILogger<PairingService> logger) : IDisposable
{
    private readonly object gate = new();
    private Session? current;
    private sealed class Session(string name, string address, CancellationToken shutdown) : IDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Name { get; } = name;
        public string Address { get; } = address;
        public DateTimeOffset Expires { get; set; }
        public CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(shutdown);
        public TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<string?> Code { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<TvProfile> Result { get; set; } = null!;
        public void Dispose() => Cancellation.Dispose();
    }
    public async Task<object> StartAsync(string? name, string? address, CancellationToken request = default)
    {
        var ip = LanAddress.Parse(address);
        var displayName = ProfileStore.ValidateName(name);
        Session session;
        lock (gate)
        {
            if (current is { Result.IsCompleted: false }) throw new InvalidOperationException("Спарювання вже триває. Скасуй його або дочекайся завершення.");
            current?.Dispose();
            session = new(displayName, ip.ToString(), lifetime.ApplicationStopping);
            current = session;
            session.Result = RunAsync(session, ip);
            _ = session.Result.ContinueWith(t => logger.LogWarning("Pairing ended: {Type}", t.Exception!.GetBaseException().GetType().Name), TaskContinuationOptions.OnlyOnFaulted);
        }
        try { await session.Ready.Task.WaitAsync(request); }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            lock (gate) { if (ReferenceEquals(current, session)) session.Cancellation.Cancel(); }
            throw;
        }
        return new { session.Id, session.Expires };
    }
    private async Task<TvProfile> RunAsync(Session s, IPAddress ip)
    {
        try
        {
            var pairing = await transport.PairAsync(ip, async incorrect =>
            {
                if (incorrect) throw new ArgumentException("Неправильний код ТВ. Почни спарювання знову.");
                s.Expires = DateTimeOffset.UtcNow.AddMinutes(2);
                s.Cancellation.CancelAfter(TimeSpan.FromMinutes(2));
                s.Ready.TrySetResult();
                return await s.Code.Task.WaitAsync(s.Cancellation.Token);
            }, s.Cancellation.Token);
            s.Cancellation.Token.ThrowIfCancellationRequested();
            if (pairing is null) throw new OperationCanceledException();
            return store.Save(s.Name, s.Address, pairing);
        }
        catch (Exception e) { s.Ready.TrySetException(e); throw; }
        finally { s.Cancellation.CancelAfter(Timeout.InfiniteTimeSpan); }
    }
    public async Task<TvSummary> CompleteAsync(Guid id, string? code)
    {
        Session s;
        lock (gate)
        {
            s = current is { } active && active.Id == id ? active : throw new KeyNotFoundException();
            if (s.Result.IsCompleted || DateTimeOffset.UtcNow > s.Expires) throw new InvalidOperationException("Спарювання завершене або прострочене. Почни знову.");
            if (code is null || code.Length != 6 || !code.All(Uri.IsHexDigit)) throw new ArgumentException("Введи шість шістнадцяткових символів з екрана ТВ.");
            if (!s.Code.TrySetResult(code)) throw new InvalidOperationException("Код уже надіслано.");
        }
        return (await s.Result).Summary();
    }
    public async Task CancelAsync(Guid id)
    {
        Session s;
        lock (gate)
        {
            s = current is { } active && active.Id == id ? active : throw new KeyNotFoundException();
            s.Cancellation.Cancel();
        }
        // Cancel is idempotent, including an already failed session.
        try { await s.Result; } catch (Exception e) when (e is OperationCanceledException or ArgumentException or IOException or SocketException or System.Security.Authentication.AuthenticationException) { }
    }
    public void Dispose()
    {
        lock (gate)
        {
            if (current is not { } session) return;
            session.Cancellation.Cancel();
            _ = session.Result.ContinueWith(_ => session.Dispose(), TaskScheduler.Default);
        }
    }
}

// Per-TV leases serialize commands and profile changes without a global TV bottleneck.
public sealed class DeviceOperations
{
    private sealed class Gate
    {
        public readonly SemaphoreSlim Semaphore = new(1);
        public CancellationTokenSource? Read;
        public TaskCompletionSource? ReadFinished;
    }
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, Gate> gates = new();
    public async Task<T> RunAsync<T>(Guid id, Func<Task<T>> action)
    {
        var gate = gates.GetOrAdd(id, _ => new());
        Task? reading;
        lock (gate)
        {
            reading = gate.ReadFinished?.Task;
            gate.Read?.Cancel();
            if (reading is null && !gate.Semaphore.Wait(0)) throw new InvalidOperationException("Телевізор виконує іншу дію. Спробуй ще раз.");
        }
        // User actions preempt a background volume read, never a different command.
        if (reading is not null)
        {
            await reading;
            if (!await gate.Semaphore.WaitAsync(0)) throw new InvalidOperationException("Телевізор виконує іншу дію. Спробуй ще раз.");
        }
        try { return await action(); }
        finally { gate.Semaphore.Release(); }
    }
    public async Task<T> ReadAsync<T>(Guid id, Func<CancellationToken, Task<T>> read, CancellationToken cancellation)
    {
        var gate = gates.GetOrAdd(id, _ => new());
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            if (!gate.Semaphore.Wait(0)) throw new InvalidOperationException("Телевізор виконує іншу дію. Спробуй ще раз.");
            gate.Read = source;
            gate.ReadFinished = finished;
        }
        try { return await read(source.Token); }
        finally
        {
            lock (gate)
            {
                gate.Read = null;
                gate.ReadFinished = null;
                gate.Semaphore.Release();
                finished.TrySetResult();
            }
        }
    }
}
