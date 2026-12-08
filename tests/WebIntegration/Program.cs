using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TvRemote.Web;
using static UniversalTvRemote.GoogleTvWire;

var directory = Path.Combine(Path.GetTempPath(), "tvremote-http-test-" + Guid.NewGuid().ToString("N"));
var previousToken = Environment.GetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN");
var previousData = Environment.GetEnvironmentVariable("TVREMOTE_DATA");
Environment.SetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
Environment.SetEnvironmentVariable("TVREMOTE_DATA", directory);
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
var token = timeout.Token;
using var rsa = RSA.Create(2048);
var request = new CertificateRequest("CN=Google TV emulator", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
using var certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pkcs12, ""), "");
var pairingListener = new TcpListener(IPAddress.Loopback, 6467);
var remoteListener = new TcpListener(IPAddress.Loopback, 6466);
pairingListener.Start(); remoteListener.Start();
WebApplication? app = null;
HttpClient? http = null;
try
{
    await StartWebAsync();
    TestInvitationLifecycle();
    var browserCookie = await TestBrowserAccessAsync();
    // Real browser-history routes must work on reload, while API typos stay JSON 404s.
    using (var page = await http!.GetAsync("/tvs/00000000-0000-0000-0000-000000000001/remote", token))
    {
        var html = await page.Content.ReadAsStringAsync(token);
        if (page.StatusCode != HttpStatusCode.OK || page.Content.Headers.ContentType?.MediaType != "text/html" || !html.Contains("type=\"module\""))
            throw new Exception("Vue browser-history fallback not served.");
        var asset = System.Text.RegularExpressions.Regex.Match(html, "src=\"(?<path>/assets/[^\"]+\\.js)\"");
        if (!asset.Success) throw new Exception("Built frontend module missing.");
        using var module = await http.GetAsync(asset.Groups["path"].Value, token);
        if (module.StatusCode != HttpStatusCode.OK) throw new Exception("Frontend module not published.");
    }
    await CallAsync(HttpMethod.Get, "/api/does-not-exist", expected: 404);
    // Exercise cancellation before any credentials can be persisted.
    var cancelCode = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    var cancelledPeer = ServePairingAsync(cancelCode, success: false);
    var session = await StartPairingAsync();
    await cancelCode.Task.WaitAsync(token);
    await CallAsync(HttpMethod.Post, "/api/pairings", new { name = "Busy", address = "192.168.50.40" }, 409);
    await CallAsync(HttpMethod.Delete, $"/api/pairings/{session}", null, 204);
    await cancelledPeer.WaitAsync(token);
    if ((await CallAsync(HttpMethod.Get, "/api/tvs")).GetArrayLength() != 0) throw new Exception("Cancelled pairing saved credentials.");

    // A well-formed but cryptographically incorrect PIN must terminate cleanly.
    var wrongCode = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    var wrongPeer = ServePairingAsync(wrongCode, success: false);
    session = await StartPairingAsync();
    var valid = await wrongCode.Task.WaitAsync(token);
    var wrong = ((Convert.ToByte(valid[..2], 16) ^ 1).ToString("X2")) + valid[2..];
    await CallAsync(HttpMethod.Post, $"/api/pairings/{session}/code", new { code = wrong }, 400);
    await wrongPeer.WaitAsync(token);
    await CallAsync(HttpMethod.Delete, $"/api/pairings/{session}", null, 204);

    // Real TLS client certificate + Google TV PIN hash + HTTP round-trip.
    var correctCode = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    var successPeer = ServePairingAsync(correctCode, success: true);
    session = await StartPairingAsync();
    await CallAsync(HttpMethod.Post, $"/api/pairings/{session}/code", new { code = "xyz" }, 400);
    var paired = await CallAsync(HttpMethod.Post, $"/api/pairings/{session}/code", new { code = await correctCode.Task.WaitAsync(token) });
    await successPeer.WaitAsync(token);
    var id = paired.GetProperty("id").GetGuid();
    var list = await CallAsync(HttpMethod.Get, "/api/tvs");
    if (list.GetArrayLength() != 1 || list[0].TryGetProperty("pairing", out _)) throw new Exception("Profile list invalid or leaked secrets.");
    await CallAsync(HttpMethod.Put, $"/api/tvs/{id}", new { name = "Нова назва", address = "192.168.50.41", macAddress = "02-11-22-33-44-55" });
    await CallAsync(HttpMethod.Post, $"/api/tvs/{id}/commands", new { action = "unsupported" }, 400);
    await CallAsync(HttpMethod.Post, $"/api/tvs/{id}/commands", new { action = "setVolume", volume = 101 }, 400);
    // Recreate the entire web host, not just the store object.
    http!.Dispose(); await app!.StopAsync(token); await app.DisposeAsync(); app = null;
    await StartWebAsync();
    using (var restored = new HttpRequestMessage(HttpMethod.Get, "/api/access/session"))
    {
        // No administrator header: the browser cookie survives a web host restart.
        restored.Headers.Add("Cookie", browserCookie);
        using var client = new HttpClient { BaseAddress = http!.BaseAddress };
        using var response = await client.SendAsync(restored, token);
        if (response.StatusCode != HttpStatusCode.OK) throw new Exception("Browser session lost after restart.");
    }
    var persisted = (await CallAsync(HttpMethod.Get, "/api/tvs"))[0];
    if (persisted.GetProperty("id").GetGuid() != id || persisted.GetProperty("address").GetString() != "192.168.50.41" || persisted.GetProperty("macAddress").GetString() != "02:11:22:33:44:55")
        throw new Exception("Profile edit did not survive web host restart.");
    var keyPeer = ServeRemoteAsync(certificate, expectedKey: 19);
    await CallAsync(HttpMethod.Post, $"/api/tvs/{id}/commands", new { action = "up" });
    await keyPeer.WaitAsync(token);
    foreach (var action in new[] { "powerOff", "power" })
    {
        var powerPeer = ServeRemoteAsync(certificate, expectedKey: 26, reportedPower: false);
        await CallAsync(HttpMethod.Post, $"/api/tvs/{id}/commands", new { action });
        await powerPeer.WaitAsync(token);
    }
    var unconfirmedPeer = ServeRemoteAsync(certificate, expectedKey: 26);
    var failure = await CallAsync(HttpMethod.Post, $"/api/tvs/{id}/commands", new { action = "powerOff" }, 502);
    if (failure.GetProperty("error").GetString() != "ТВ не підтвердив стан живлення.")
        throw new Exception("Missing power confirmation must not report success.");
    await unconfirmedPeer.WaitAsync(token);
    // Changed TV certificate is never trusted just because the address matches.
    using var otherRsa = RSA.Create(2048);
    var otherRequest = new CertificateRequest("CN=Untrusted TV", otherRsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    using var otherCertificate = otherRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    var untrustedPeer = ServeRemoteAsync(otherCertificate, expectedKey: null);
    await CallAsync(HttpMethod.Post, $"/api/tvs/{id}/commands", new { action = "up" }, 502);
    await untrustedPeer.WaitAsync(token);
    await CallAsync(HttpMethod.Delete, $"/api/tvs/{id}", null, 204);
    // Host shutdown while waiting for a code closes the TV socket without saving.
    var shutdownCode = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    var shutdownPeer = ServePairingAsync(shutdownCode, success: false);
    await StartPairingAsync();
    await shutdownCode.Task.WaitAsync(token);
    await app!.StopAsync(token);
    await shutdownPeer.WaitAsync(token);
    if (new ProfileStore().List().Length != 0) throw new Exception("Shutdown saved an unfinished pairing.");
    await app.DisposeAsync(); app = null;
    Environment.SetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    await StartWebAsync();
    using (var previousBrowser = new HttpClient { BaseAddress = http!.BaseAddress })
    {
        previousBrowser.DefaultRequestHeaders.Add("Cookie", browserCookie);
        using var rejected = await previousBrowser.GetAsync("/api/access/session", token);
        if (rejected.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Key rotation did not invalidate browser sessions.");
    }
    Console.WriteLine("PASS: browser code/QR single use and expiry, global/IP limits, protected invitation creation, HttpOnly cookie, origin guard, replay/tamper rejection, restart persistence, logout and key rotation.");
    Console.WriteLine("PASS: HTTP → real Google TV TLS pairing/PIN proof → persistence → host restart → remote key; invalid code, malformed code, conflict, cancel, changed-certificate rejection, shutdown cleanup.");
}
finally
{
    http?.Dispose();
    if (app is not null) { await app.StopAsync(); await app.DisposeAsync(); }
    pairingListener.Stop(); remoteListener.Stop();
    Environment.SetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN", previousToken);
    Environment.SetEnvironmentVariable("TVREMOTE_DATA", previousData);
    File.Delete(Path.Combine(directory, "profiles.json")); File.Delete(Path.Combine(directory, "profiles.json.tmp"));
    var keys = Path.Combine(directory, "browser-keys");
    if (Directory.Exists(keys))
    {
        foreach (var key in Directory.GetFiles(keys, "key-*.xml")) File.Delete(key);
        Directory.Delete(keys);
    }
    if (Directory.Exists(directory)) Directory.Delete(directory);
}

void TestInvitationLifecycle()
{
    var clock = new TestClock();
    var access = new BrowserAccess(clock);
    var invitation = access.Create();
    var winners = Enumerable.Range(0, 2).AsParallel().Count(i => access.Redeem(i == 0 ? invitation.Code : invitation.Secret, "one-client").Accepted);
    if (winners != 1) throw new Exception("Invitation was not single use across QR and manual redemption.");
    var expired = access.Create();
    clock.Now = clock.Now.AddMinutes(5);
    if (access.Redeem(expired.Code, "new-client").Accepted) throw new Exception("Expired code accepted.");
    for (var i = 0; i < 4; i++) access.Redeem("bad", "new-client");
    if (!access.Redeem("bad", "new-client").Limited) throw new Exception("Code guessing not limited.");
    clock.Now = clock.Now.AddMinutes(1);
    if (access.Redeem("bad", "new-client").Limited) throw new Exception("Code limiter did not reset.");
    var oldest = access.Create();
    for (var i = 0; i < 8; i++) access.Create();
    if (access.Redeem(oldest.Secret, "new-client").Accepted) throw new Exception("Invitation capacity not bounded.");
    for (var i = 0; i < 60; i++) access.Redeem("bad", $"client-{i}");
    if (!access.Redeem("bad", "another-client").Limited) throw new Exception("Global guessing budget missing.");
}

async Task<string> TestBrowserAccessAsync()
{
    using var browser = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = http!.BaseAddress };
    using (var denied = await browser.PostAsJsonAsync("/api/access/invitations", new { }, token))
        if (denied.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Unauthenticated browser created an invitation.");
    var invitation = await CallAsync(HttpMethod.Post, "/api/access/invitations");
    var link = new Uri(invitation.GetProperty("url").GetString()!);
    if (!link.Fragment.StartsWith("#invite=") || link.Query.Length != 0 || link.ToString().Contains(Environment.GetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN")!))
        throw new Exception("Invitation URL exposed the server key or used a query credential.");
    using var accepted = await browser.PostAsJsonAsync("/api/access/redeem", new { code = invitation.GetProperty("code").GetString() }, token);
    if (accepted.StatusCode != HttpStatusCode.OK) throw new Exception("Manual code login failed.");
    var cookieHeader = accepted.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("tvremote-session="));
    if (!cookieHeader.Contains("httponly", StringComparison.OrdinalIgnoreCase) || !cookieHeader.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase))
        throw new Exception("Browser cookie protections missing.");
    var cookie = cookieHeader.Split(';')[0];
    browser.DefaultRequestHeaders.Add("Cookie", cookie);
    using (var authenticated = await browser.GetAsync("/api/tvs", token))
        if (authenticated.StatusCode != HttpStatusCode.OK) throw new Exception("Cookie did not authorize TV list.");
    using (var csrf = new HttpRequestMessage(HttpMethod.Post, "/api/access/invitations"))
    {
        csrf.Headers.Add("Origin", "https://another-site.example");
        using var response = await browser.SendAsync(csrf, token);
        if (response.StatusCode != HttpStatusCode.Forbidden) throw new Exception("Cross-origin cookie request accepted.");
    }
    using (var replay = await browser.PostAsJsonAsync("/api/access/redeem", new { code = link.Fragment[8..] }, token))
        if (replay.StatusCode != HttpStatusCode.BadRequest) throw new Exception("Consumed code replay accepted.");
    using var badCookie = new HttpRequestMessage(HttpMethod.Get, "/api/tvs");
    badCookie.Headers.Add("Cookie", "tvremote-session=invalid");
    using var anonymous = new HttpClient { BaseAddress = http.BaseAddress };
    using (var denied = await anonymous.SendAsync(badCookie, token))
        if (denied.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Forged browser session accepted.");
    var qr = await CallAsync(HttpMethod.Post, "/api/access/invitations");
    using (var qrLogin = await browser.PostAsJsonAsync("/api/access/redeem", new { code = new Uri(qr.GetProperty("url").GetString()!).Fragment[8..] }, token))
        if (qrLogin.StatusCode != HttpStatusCode.OK) throw new Exception("QR redemption failed.");
    using (var foreign = new HttpRequestMessage(HttpMethod.Post, "/api/access/redeem"))
    {
        foreign.Headers.Add("Origin", "https://another-site.example");
        foreign.Content = JsonContent.Create(new { code = "12345678" });
        using var response = await anonymous.SendAsync(foreign, token);
        if (response.StatusCode != HttpStatusCode.Forbidden) throw new Exception("Cross-origin code redemption accepted.");
    }
    for (var i = 0; i < 2; i++)
    {
        using var invalid = await browser.PostAsJsonAsync("/api/access/redeem", new { code = "invalid" }, token);
        if (invalid.StatusCode != HttpStatusCode.BadRequest) throw new Exception("Invalid invitation accepted.");
    }
    using (var limited = await browser.PostAsJsonAsync("/api/access/redeem", new { code = "invalid" }, token))
        if ((int)limited.StatusCode != 429) throw new Exception("HTTP code rate limit missing.");
    using (var logout = await browser.PostAsync("/api/access/logout", null, token))
        if (logout.StatusCode != HttpStatusCode.NoContent || !logout.Headers.GetValues("Set-Cookie").Any(x => x.StartsWith("tvremote-session=;")))
            throw new Exception("Logout did not clear the browser cookie.");
    return cookie;
}

async Task StartWebAsync()
{
    app = WebServer.Build(["--urls", "http://127.0.0.1:0", "--contentRoot", Path.GetFullPath("src/Web")], builder =>
    {
        builder.Logging.ClearProviders();
        // Only tests redirect a validated private IP to loopback; no production config bypass.
        builder.Services.AddSingleton<GoogleTvTransport, LoopbackTransport>();
    });
    await app.StartAsync(token);
    var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    http = new HttpClient { BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(15) };
    http.DefaultRequestHeaders.Add("X-Remote-Token", Environment.GetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN"));
}
async Task<Guid> StartPairingAsync() => (await CallAsync(HttpMethod.Post, "/api/pairings", new { name = "Вітальня", address = "192.168.50.40" })).GetProperty("id").GetGuid();
async Task<JsonElement> CallAsync(HttpMethod method, string path, object? body = null, int expected = 200)
{
    using var message = new HttpRequestMessage(method, path);
    if (body is not null) message.Content = JsonContent.Create(body);
    using var response = await http!.SendAsync(message, token);
    var text = await response.Content.ReadAsStringAsync(token);
    if ((int)response.StatusCode != expected) throw new Exception($"{method} {path}: expected {expected}, got {(int)response.StatusCode}: {text}");
    if (text.Contains("Certificate", StringComparison.OrdinalIgnoreCase) || text.Contains("Fingerprint", StringComparison.OrdinalIgnoreCase)) throw new Exception("HTTP leaked pairing secrets.");
    return string.IsNullOrEmpty(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
}
async Task<SslStream> AcceptTlsAsync(TcpListener listener, X509Certificate2 server)
{
    var tcp = await listener.AcceptTcpClientAsync(token);
    var stream = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true);
    try
    {
        await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = server, ClientCertificateRequired = true }, token);
        return stream;
    }
    catch { stream.Dispose(); tcp.Dispose(); throw; }
}
async Task ServePairingAsync(TaskCompletionSource<string> code, bool success)
{
    using var stream = await AcceptTlsAsync(pairingListener, certificate);
    foreach (var (incoming, outgoing) in new[] { (10, 11), (20, 20), (30, 31) })
    {
        var fields = ReadFields(await ReceiveAsync(stream, token));
        if (!fields.Any(f => f.Number == incoming)) throw new Exception("Invalid pairing message.");
        await SendAsync(stream, Message(Number(1, 2), Number(2, 200), Bytes(outgoing, [])), token);
    }
    using var clientCertificate = X509CertificateLoader.LoadCertificate(stream.RemoteCertificate!.GetRawCertData());
    using var clientKey = clientCertificate.GetRSAPublicKey();
    using var serverKey = certificate.GetRSAPublicKey();
    var own = clientKey!.ExportParameters(false); var peer = serverKey!.ExportParameters(false);
    var pinSuffix = new byte[] { 0x12, 0x34 };
    var proof = SHA256.HashData(Message(own.Modulus!, own.Exponent!, peer.Modulus!, peer.Exponent!, pinSuffix));
    code.SetResult(Convert.ToHexString([proof[0], ..pinSuffix]));
    if (!success)
    {
        if (await stream.ReadAsync(new byte[1], token) != 0) throw new Exception("Cancelled/invalid pairing submitted a secret.");
        return;
    }
    var secret = ReadFields(ReadFields(await ReceiveAsync(stream, token)).Single(f => f.Number == 40).Data!).Single(f => f.Number == 1).Data!;
    if (!CryptographicOperations.FixedTimeEquals(secret, proof)) throw new Exception("Pairing proof mismatch.");
    await SendAsync(stream, Message(Number(1, 2), Number(2, 200), Bytes(41, [])), token);
}
async Task ServeRemoteAsync(X509Certificate2 server, uint? expectedKey, bool? reportedPower = null)
{
    try
    {
        using var stream = await AcceptTlsAsync(remoteListener, server);
        if (expectedKey is null)
        {
            if (await stream.ReadAsync(new byte[1], token) != 0) throw new Exception("Command sent to untrusted TV.");
            return;
        }
        await SendAsync(stream, Bytes(1, Number(1, 639)), token);
        var configure = ReadFields(await ReceiveAsync(stream, token));
        if (configure.Single().Number != 1) throw new Exception("Missing configure.");
        var features = ReadFields(configure.Single().Data!).Single(f => f.Number == 1).Value;
        if ((features & 16) == 0) throw new Exception("Missing Sony system-control feature.");
        await SendAsync(stream, Bytes(2, []), token);
        if (ReadFields(await ReceiveAsync(stream, token)).Single().Number != 2) throw new Exception("Missing activation.");
        await SendAsync(stream, Bytes(40, Number(1, 1)), token);
        var key = ReadFields(ReadFields(await ReceiveAsync(stream, token)).Single(f => f.Number == 10).Data!);
        var direction = expectedKey == 26 ? 1u : 3u;
        if (key.Single(f => f.Number == 1).Value != expectedKey || key.Single(f => f.Number == 2).Value != direction) throw new Exception("Wrong remote key.");
        if (expectedKey == 26)
        {
            var up = ReadFields(ReadFields(await ReceiveAsync(stream, token)).Single(f => f.Number == 10).Data!);
            if (up.Single(f => f.Number == 1).Value != 26 || up.Single(f => f.Number == 2).Value != 2)
                throw new Exception("POWER was not released.");
            if (reportedPower is { } on)
                await SendAsync(stream, Bytes(40, Number(1, on ? 1u : 0u)), token);
            if (await stream.ReadAsync(new byte[1], token) != 0)
                throw new Exception("POWER must not be retried.");
        }
    }
    catch (Exception error) when (expectedKey is null && error is AuthenticationException or IOException) { }
}
sealed class LoopbackTransport : GoogleTvTransport
{
    protected override IPAddress ResolveAddress(IPAddress address) => IPAddress.Loopback;
}
sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => Now;
}
