using UglyToad.PdfPig;

namespace MarkDownViewer.Core;

/// <summary>PDF-Text für Baumsuche und Titel (PdfPig, nur lesend). Ergebnisse werden je Datei und Änderungszeit zwischengespeichert.</summary>
public static class PdfText
{
    private sealed record Entry(DateTime Stamp, long Size, string Title, IReadOnlyList<string> Pages);
    private static readonly Dictionary<string, Entry> Cache = new(LinkResolver.PathComparer);
    private static readonly object Gate = new();
    private const int MaxPages = 3000;

    /// <summary>Seitentexte (Index 0 = Seite 1). Leer, wenn die PDF nicht lesbar oder verschlüsselt ist.</summary>
    public static IReadOnlyList<string> Pages(string path) => Load(path).Pages;

    /// <summary>Titel aus den PDF-Metadaten, sonst der Dateiname.</summary>
    public static string Title(string path) => Load(path).Title;

    private static Entry Load(string path)
    {
        path = Path.GetFullPath(path);
        FileInfo fi;
        try { fi = new FileInfo(path); if (!fi.Exists) return new Entry(default, 0, Fallback(path), []); }
        catch { return new Entry(default, 0, Fallback(path), []); }
        lock (Gate)
            if (Cache.TryGetValue(path, out var hit) && hit.Stamp == fi.LastWriteTimeUtc && hit.Size == fi.Length) return hit;

        var title = Fallback(path);
        var pages = new List<string>();
        try
        {
            using var doc = PdfDocument.Open(path);
            if (doc.Information.Title is { Length: > 0 } t && t.Trim().Length > 0) title = t.Trim();
            var n = Math.Min(doc.NumberOfPages, MaxPages);
            for (var i = 1; i <= n; i++)
            {
                try { pages.Add(doc.GetPage(i).Text ?? ""); }
                catch { pages.Add(""); }
            }
        }
        catch { /* verschlüsselt oder defekt: kein Text */ }
        var entry = new Entry(fi.LastWriteTimeUtc, fi.Length, title, pages);
        lock (Gate)
        {
            if (Cache.Count > 64) Cache.Clear();
            Cache[path] = entry;
        }
        return entry;
    }

    private static string Fallback(string path) => Path.GetFileNameWithoutExtension(path);

    /// <summary>Treffer in einer PDF: je Seite höchstens ein Treffer; <c>Line</c> ist die Seitennummer.</summary>
    public static IEnumerable<SearchHit> Search(string path, string query)
    {
        var pages = Pages(path);
        for (var i = 0; i < pages.Count; i++)
        {
            var text = pages[i];
            var idx = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) continue;
            var from = Math.Max(0, idx - 40);
            var len = Math.Min(text.Length - from, query.Length + 80);
            var snip = text.Substring(from, len).Replace('\n', ' ').Replace('\r', ' ').Trim();
            yield return new SearchHit(path, i + 1, snip);
        }
    }
}
