using System.Net;
using UniversalTvRemote;

namespace TvRemote.Web;

// Shared Google TV protocol only. No Sony REST/IRCC fallback.
public class GoogleTvTransport
{
    protected virtual IPAddress ResolveAddress(IPAddress address) => address;
    public Task<GoogleTvPairing?> PairAsync(IPAddress address, Func<bool, Task<string?>> code, CancellationToken cancellation) =>
        GoogleTvApps.PairAsync(ResolveAddress(address), code, cancellation);

    public async Task<object> CommandAsync(TvProfile tv, CommandRequest request, CancellationToken cancellation)
    {
        var ip = ResolveAddress(LanAddress.Parse(tv.Address));
        var keys = new Dictionary<string, int>
        {
            ["power"] = 0,
            ["input"] = 1,
            ["home"] = 6,
            ["back"] = 8,
            ["up"] = 9,
            ["down"] = 10,
            ["right"] = 11,
            ["left"] = 12,
            ["ok"] = 13,
            ["volumeUp"] = 30,
            ["volumeDown"] = 31,
            ["mute"] = 32
        };
        if (request.Action is not null && keys.TryGetValue(request.Action, out var key))
            await GoogleTvApps.ControlAsync(ip, tv.Pairing, sonyKey: key, cancellation: cancellation);
        else switch (request.Action)
            {
                case "volume":
                    return new { volume = await GoogleTvApps.ControlAsync(ip, tv.Pairing, cancellation: cancellation) };
                case "settings":
                    await GoogleTvApps.OpenSettingsAsync(ip, tv.Pairing, cancellation); break;
                case "wake":
                    if (tv.MacAddress is null) throw new ArgumentException("Спочатку збережи MAC-адресу в налаштуваннях профілю.");
                    await GoogleTvApps.WakeAsync(ip, tv.Pairing, tv.MacAddress, cancellation); break;
                case "powerOn":
                case "powerOff":
                    await GoogleTvApps.ControlAsync(ip, tv.Pairing, power: request.Action == "powerOn", cancellation: cancellation); break;
                case "text":
                    if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 1000) throw new ArgumentException("Текст має містити від 1 до 1000 символів.");
                    await GoogleTvApps.TypeTextAsync(ip, tv.Pairing, request.Text, cancellation); break;
                case "launch":
                    if (request.Package is not ("com.google.android.youtube.tv" or "com.netflix.ninja" or "com.kyivstar.tv.androidtv" or "com.megogo.application" or "tv.sweet.tvplayer"))
                        throw new ArgumentException("Unsupported app shortcut.");
                    await GoogleTvApps.LaunchAsync(ip, tv.Pairing, request.Package, cancellation); break;
                case "setVolume":
                    if (request.Volume is not (>= 0 and <= 100)) throw new ArgumentException("Volume must be 0–100.");
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(30));
                        await GoogleTvApps.SetVolumeAsync(ip, tv.Pairing, request.Volume.Value, _ => { }, timeout.Token);
                    }
                    break;
                default: throw new ArgumentException("Unsupported action.");
            }

        return new { status = "sent" };
    }
}

public record PairRequest(string? Name, string? Address);
public record CodeRequest(string? Code);
public record ProfileRequest(string? Name, string? Address, string? MacAddress);
public record CommandRequest(string? Action, string? Text = null, string? Package = null, int? Volume = null);
