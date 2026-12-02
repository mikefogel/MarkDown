using System.Text.RegularExpressions;

namespace MarkDownViewer.Core;

public sealed record BrokenLink(string File, int Line, string Text, string Url, string Reason);

/// <summary>Prüft Links und Bilder in Markdown-Dateien: fehlende Dateien und fehlende Überschriften-Anker. Externe Adressen (http, mailto …) werden nicht geprüft.</summary>
public static partial class LinkChecker
{
    public static IReadOnlyList<BrokenLink> Check(IEnumerable<string> files, MarkdownEngine engine)
    {
        var result = new List<BrokenLink>();
        var anchorCache = new Dictionary<string, (HashSet<string> Ids, string Raw)?>(LinkResolver.PathComparer);

        (HashSet<string> Ids, string Raw)? Anchors(string path)
        {
            if (anchorCache.TryGetValue(path, out var c)) return c;
            (HashSet<string>, string)? v = null;
            try
            {
                var ids = engine.Analyze(path).Outline.Select(o => o.Id).Where(i => i.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
                v = (ids, File.ReadAllText(path));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            anchorCache[path] = v;
            return v;
        }

        bool AnchorExists(string path, string fragment)
        {
            if (fragment.StartsWith("fn", StringComparison.OrdinalIgnoreCase) || fragment.StartsWith("user-content-", StringComparison.OrdinalIgnoreCase)) return true; // Fußnoten u. ä.
            if (Anchors(path) is not { } a) return true; // nicht lesbar: nicht als defekt melden
            if (a.Ids.Contains(fragment)) return true;
            // selbst gesetzte Anker: <a name="x"> / id="x"
            return AnchorAttr(fragment).IsMatch(a.Raw);
        }

        foreach (var file in files)
        {
            IReadOnlyList<LinkRef> links;
            try { links = engine.GetLinkRefs(file); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;

            foreach (var l in links)
            {
                var r = LinkResolver.Resolve(l.Url, dir);
                string? reason = null;
                switch (r.Kind)
                {
                    case LinkKind.External: continue;
                    case LinkKind.Anchor:
                        if (r.Fragment is not null && !AnchorExists(file, r.Fragment)) reason = "Anker nicht gefunden";
                        break;
                    default:
                        if (r.Path is null) break;
                        if (!System.IO.File.Exists(r.Path) && !Directory.Exists(r.Path)) reason = l.IsImage ? "Bild nicht gefunden" : "Datei nicht gefunden";
                        else if (r.Kind == LinkKind.Markdown && r.Fragment is not null && !AnchorExists(r.Path, r.Fragment)) reason = "Anker nicht gefunden";
                        break;
                }
                if (reason is not null) result.Add(new BrokenLink(file, l.Line, l.Text, l.Url, reason));
            }
        }
        return result;
    }

    private static Regex AnchorAttr(string id) =>
        new($@"\b(?:id|name)\s*=\s*[""']{Regex.Escape(id)}[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
