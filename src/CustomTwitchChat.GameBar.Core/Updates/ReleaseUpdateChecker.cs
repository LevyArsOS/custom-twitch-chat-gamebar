using System.Net.Http.Headers;
using System.Text.Json;

namespace CustomTwitchChat.GameBar.Core.Updates;

/// <summary>
/// Result of checking GitHub Releases for a newer application version.
/// </summary>
public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseUrl,
    string InstallerUrl);

/// <summary>
/// Checks GitHub Releases for a newer SemVer release and resolves the best installer URL.
/// </summary>
public sealed class ReleaseUpdateChecker
{
    public const string DefaultLatestReleaseApiUrl =
        "https://api.github.com/repos/LevyArsOS/custom-twitch-chat-gamebar/releases/latest";

    private readonly HttpClient _http;
    private readonly string _apiUrl;

    public ReleaseUpdateChecker(HttpMessageHandler? handler = null, string apiUrl = DefaultLatestReleaseApiUrl)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _http.Timeout = TimeSpan.FromSeconds(8);
        _apiUrl = string.IsNullOrWhiteSpace(apiUrl) ? DefaultLatestReleaseApiUrl : apiUrl;
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(string currentVersion, CancellationToken ct = default)
    {
        var current = NormalizeVersionText(currentVersion);
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, _apiUrl);
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue("CustomTwitchChat-GameBar", string.IsNullOrEmpty(current) ? "0.0.0" : current));
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                return NoUpdate(current);
            }

            var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return NoUpdate(current);
            }

            var tagName = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
            var latest = NormalizeVersionText(tagName);
            if (string.IsNullOrEmpty(latest) || !IsNewerVersion(latest, current))
            {
                return NoUpdate(current);
            }

            var releaseUrl = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() ?? string.Empty : string.Empty;
            var installerUrl = SelectBestInstallerUrl(root, releaseUrl);
            return new UpdateCheckResult(true, current, latest, releaseUrl, installerUrl);
        }
        catch
        {
            return NoUpdate(current);
        }
    }

    public static bool IsNewerVersion(string candidate, string current)
    {
        if (!TryParseSemVer(candidate, out var candVer, out var candPre)) return false;
        if (!TryParseSemVer(current, out var currVer, out var currPre)) return false;

        var cmp = candVer.CompareTo(currVer);
        if (cmp != 0) return cmp > 0;
        if (currPre && !candPre) return true;
        return false;
    }

    private static bool TryParseSemVer(string raw, out Version version, out bool isPreRelease)
    {
        version = new Version(0, 0, 0);
        isPreRelease = false;
        var clean = NormalizeVersionText(raw);
        if (string.IsNullOrEmpty(clean)) return false;

        var plusIdx = clean.IndexOf('+');
        if (plusIdx >= 0) clean = clean[..plusIdx];

        var dashIdx = clean.IndexOf('-');
        if (dashIdx >= 0)
        {
            isPreRelease = true;
            clean = clean[..dashIdx];
        }

        var parts = clean.Split('.');
        if (parts.Length is < 2 or > 4) return false;
        if (!int.TryParse(parts[0], out var major) || major < 0) return false;
        if (!int.TryParse(parts[1], out var minor) || minor < 0) return false;
        var patch = 0;
        if (parts.Length >= 3 && (!int.TryParse(parts[2], out patch) || patch < 0)) return false;

        version = new Version(major, minor, patch);
        return true;
    }

    private static string SelectBestInstallerUrl(JsonElement root, string fallbackUrl)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return fallbackUrl;
        }

        string? appInstaller = null;
        string? zipBundle = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? string.Empty : string.Empty;
            var url = asset.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(url)) continue;

            if (name.EndsWith(".appinstaller", StringComparison.OrdinalIgnoreCase))
            {
                appInstaller ??= url;
            }
            else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                zipBundle ??= url;
            }
        }

        return appInstaller ?? zipBundle ?? fallbackUrl;
    }

    private static string NormalizeVersionText(string? raw) =>
        (raw ?? string.Empty).Trim().TrimStart('v', 'V');

    private static UpdateCheckResult NoUpdate(string current) =>
        new(false, current, string.Empty, string.Empty, string.Empty);
}
