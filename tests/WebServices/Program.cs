using System.Text.Json;
using TvRemote.Web;
using UniversalTvRemote;

var directory = Path.Combine(Path.GetTempPath(), "tvremote-store-test-" + Guid.NewGuid().ToString("N"));
var previous = Environment.GetEnvironmentVariable("TVREMOTE_DATA");
Environment.SetEnvironmentVariable("TVREMOTE_DATA", directory);
try
{
    foreach (var valid in new[] { "10.0.0.1", "172.16.0.1", "172.31.255.254", "192.168.1.50" })
        _ = LanAddress.Parse(valid);
    foreach (var invalid in new[] { "127.0.0.1", "172.32.0.1", "172.15.255.254", "8.8.8.8", "169.254.1.1", "::1", "::ffff:192.168.1.1", "localhost", "invalid" })
    {
        try { LanAddress.Parse(invalid); throw new Exception("Non-LAN address accepted: " + invalid); }
        catch (ArgumentException) { }
    }
    var store = new ProfileStore();
    var pairing = new GoogleTvPairing("private-fingerprint-marker", "private-certificate-marker");
    var first = store.Save("Вітальня", "192.168.1.50", pairing);
    var second = store.Save("Спальня", "192.168.1.51", pairing);
    var replaced = store.Save("Living room", first.Address, pairing);
    if (replaced.Id != first.Id || store.List().Length != 2) throw new Exception("Re-pair duplicated profile.");
    var reloaded = new ProfileStore();
    if (reloaded.Get(first.Id).Pairing != pairing || reloaded.Get(first.Id).Name != "Living room") throw new Exception("Credentials did not survive reload.");
    var json = JsonSerializer.Serialize(reloaded.List());
    if (json.Contains("private-") || json.Contains("Certificate") || json.Contains("Fingerprint")) throw new Exception("Public DTO leaked secrets.");
    var edited = reloaded.Update(first.Id, " Нова назва ", "192.168.1.52", "02-11-22-33-44-55");
    if (edited.Name != "Нова назва" || edited.MacAddress != "02:11:22:33:44:55") throw new Exception("Profile normalization failed.");
    var editedStore = new ProfileStore();
    if (editedStore.Get(first.Id).Pairing != pairing || editedStore.Get(first.Id).Address != "192.168.1.52") throw new Exception("Editing lost credentials or failed persistence.");
    foreach (var invalidMac in new[] { "bad", "00:00:00:00:00:00", "FF:FF:FF:FF:FF:FF", "01:11:22:33:44:55" })
    {
        try { editedStore.Update(first.Id, "Name", "192.168.1.52", invalidMac); throw new Exception("Invalid MAC accepted."); } catch (ArgumentException) { }
    }
    try { editedStore.Update(first.Id, "Duplicate", second.Address, null); throw new Exception("Duplicate address accepted."); } catch (InvalidOperationException) { }
    if (editedStore.Get(first.Id).MacAddress != edited.MacAddress) throw new Exception("Failed edit mutated state.");
    var cleared = editedStore.Update(first.Id, edited.Name, edited.Address, "");
    if (cleared.MacAddress is not null) throw new Exception("MAC not cleared.");
    reloaded = editedStore;
    reloaded.Delete(first.Id);
    var afterDelete = new ProfileStore();
    if (afterDelete.List().Length != 1 || afterDelete.Get(second.Id).Id != second.Id) throw new Exception("Delete did not persist correctly.");
    try { afterDelete.Get(first.Id); throw new Exception("Deleted profile returned."); } catch (KeyNotFoundException) { }
    var file = Path.Combine(directory, "profiles.json");
    File.WriteAllText(file, "broken data");
    try { _ = new ProfileStore(); throw new Exception("Corrupt store silently accepted."); } catch (JsonException) { }
    if (File.ReadAllText(file) != "broken data") throw new Exception("Corrupt store was overwritten.");
    var operations = new DeviceOperations();
    var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var blocked = operations.RunAsync(first.Id, async () => { entered.SetResult(); await release.Task; return 1; });
    await entered.Task;
    try
    {
        try { await operations.RunAsync(first.Id, () => Task.FromResult(2)); throw new Exception("Same TV accepted overlapping commands."); } catch (InvalidOperationException) { }
        if (await operations.RunAsync(second.Id, () => Task.FromResult(3)) != 3) throw new Exception("Another TV was blocked.");
    }
    finally { release.SetResult(); await blocked; }
    try { await operations.RunAsync<int>(first.Id, () => throw new IOException("Test failure")); } catch (IOException) { }
    if (await operations.RunAsync(first.Id, () => Task.FromResult(4)) != 4) throw new Exception("Command lease stuck after failure.");
    var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var background = operations.ReadAsync(first.Id, async cancellation =>
    {
        reading.SetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellation);
        return 1;
    }, CancellationToken.None);
    await reading.Task;
    if (await operations.RunAsync(first.Id, () => Task.FromResult(5)) != 5) throw new Exception("Volume read blocked a remote command.");
    try { await background; throw new Exception("Background volume read was not preempted."); } catch (OperationCanceledException) { }
    if (await operations.ReadAsync(first.Id, _ => Task.FromResult(6), CancellationToken.None) != 6) throw new Exception("Volume lease stuck after preemption.");
    Console.WriteLine("PASS: private IPv4, persistent pairing/edit/delete, MAC validation, duplicate rejection, secret-free DTOs, corruption, per-TV concurrency and release after failure.");
}
finally
{
    Environment.SetEnvironmentVariable("TVREMOTE_DATA", previous);
    // Only exact files in the unique test directory; no recursive filesystem cleanup.
    File.Delete(Path.Combine(directory, "profiles.json"));
    File.Delete(Path.Combine(directory, "profiles.json.tmp"));
    if (Directory.Exists(directory)) Directory.Delete(directory);
}
