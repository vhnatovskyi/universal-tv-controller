using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;

namespace TvRemote.Web;

public sealed record AccessInvitation(string Code, string Secret, DateTimeOffset Expires);

// Invitations are deliberately ephemeral and are consumed atomically by either method.
public sealed class BrowserAccess(TimeProvider clock)
{
    private readonly object gate = new();
    private readonly List<AccessInvitation> invitations = [];
    private readonly List<(string Address, DateTimeOffset Time)> attempts = [];

    public AccessInvitation Create()
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            invitations.RemoveAll(x => x.Expires <= now);
            if (invitations.Count >= 8) invitations.RemoveAt(0);
            string code;
            do { code = RandomNumberGenerator.GetInt32(100_000_000).ToString("D8", CultureInfo.InvariantCulture); }
            while (invitations.Any(x => x.Code == code));
            var invitation = new AccessInvitation(code, Convert.ToHexString(RandomNumberGenerator.GetBytes(24)), now.AddMinutes(5));
            invitations.Add(invitation);
            return invitation;
        }
    }

    public (bool Accepted, bool Limited) Redeem(string? credential, string address)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            attempts.RemoveAll(x => x.Time <= now.AddMinutes(-1));
            // Bounded global budget also covers clients that change their LAN address.
            if (attempts.Count >= 60 || attempts.Count(x => x.Address == address) >= 5) return (false, true);
            attempts.Add((address, now));
            invitations.RemoveAll(x => x.Expires <= now);
            var value = credential?.Trim().Replace(" ", "").Replace("-", "");
            var found = invitations.Find(x => x.Code == value || x.Secret == value);
            if (found is null) return (false, false);
            invitations.Remove(found);
            return (true, false);
        }
    }

    public static string PublicOrigin(HttpRequest request)
    {
        var configured = Environment.GetEnvironmentVariable("TVREMOTE_PUBLIC_URL");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || uri.AbsolutePath != "/" ||
                uri.Query.Length > 0 || uri.Fragment.Length > 0)
                throw new InvalidOperationException("TVREMOTE_PUBLIC_URL має містити http(s) адресу сервера без шляху.");
            return uri.GetLeftPart(UriPartial.Authority);
        }
        var host = request.Host;
        if (host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            IPAddress.TryParse(host.Host, out var ip) && IPAddress.IsLoopback(ip))
        {
            var lan = NetworkInterface.GetAllNetworkInterfaces()
                .Where(x => x.OperationalStatus == OperationalStatus.Up &&
                    x.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
                .Select(x => x.GetIPProperties()).Where(x => x.GatewayAddresses.Count > 0)
                .SelectMany(x => x.UnicastAddresses).Select(x => x.Address)
                .FirstOrDefault(x => x.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                    (x.GetAddressBytes()[0] == 10 || x.GetAddressBytes()[0] == 192 && x.GetAddressBytes()[1] == 168 ||
                    x.GetAddressBytes()[0] == 172 && x.GetAddressBytes()[1] is >= 16 and <= 31));
            if (lan is not null) host = host.Port is int port ? new HostString(lan.ToString(), port) : new HostString(lan.ToString());
        }
        return $"{request.Scheme}://{host}";
    }
}

public sealed record AccessCodeRequest(string? Code);
