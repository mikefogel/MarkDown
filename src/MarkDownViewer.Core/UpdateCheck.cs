using System.Net.Http.Headers;
using System.Text.Json;

namespace MarkDownViewer.Core;

public sealed record LatestRelease(string Tag, string Url);

/// <summary>Fragt die neueste GitHub-Release ab (nur lesend, ohne Anmeldung, ohne Daten über den Anwender zu senden).</summary>
public static class UpdateCheck
{
    public const string DefaultUrl = "https://api.github.com/repos/mikefogel/MarkDown/releases/latest";

    /// <summary>true, wenn <paramref name="latestTag"/> (z. B. "v1.7.0") höher ist als die laufende Version.</summary>
    public static bool IsNewer(string latestTag, Version current)
    {
        if (!TryParse(latestTag, out var latest)) return false;
        var cur = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
        return latest > cur;
    }

    public static bool TryParse(string tag, out Version version)
    {
        tag = (tag ?? "").Trim().TrimStart('v', 'V');
        var cut = tag.IndexOfAny(['-', '+']);
        if (cut >= 0) tag = tag[..cut];
        return Version.TryParse(tag, out version!) && version.Build >= 0 || Version.TryParse(tag + ".0", out version!);
    }

    public static async Task<LatestRelease?> FetchLatestAsync(string? url = null, CancellationToken ct = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MarkDownViewer", "1"));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var res = await http.GetAsync(url ?? DefaultUrl, ct);
        if (!res.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        if (!root.TryGetProperty("tag_name", out var tag) || tag.GetString() is not { Length: > 0 } t) return null;
        var page = root.TryGetProperty("html_url", out var u) ? u.GetString() : null;
        return new LatestRelease(t, page is { Length: > 0 } ? page : "https://github.com/mikefogel/MarkDown/releases/latest");
    }
}
