namespace MarkDownViewer.Core;

public enum QuickKind { Document, Heading }

/// <param name="Title">Dokumenttitel bzw. Überschrift</param>
/// <param name="Detail">bei Überschriften der Dokumenttitel, bei Dokumenten der relative Pfad</param>
public sealed record QuickItem(QuickKind Kind, string Path, string? Fragment, string Title, string Detail);

/// <summary>Schnellwahl (Strg+K): alle Dokumente und Überschriften eines Baums, mit einfacher Rangfolge beim Filtern.</summary>
public static class QuickIndex
{
    public static IReadOnlyList<QuickItem> Build(IEnumerable<string> files, MarkdownEngine engine)
    {
        var list = new List<QuickItem>();
        var all = files.ToList();
        if (all.Count == 0) return list;
        var baseDir = Path.GetDirectoryName(all[0])!;
        foreach (var f in all)
        {
            DocumentInfo info;
            try { info = engine.Analyze(f); } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
            var rel = Path.GetRelativePath(baseDir, f).Replace('\\', '/');
            list.Add(new QuickItem(QuickKind.Document, f, null, info.Title, rel));
            foreach (var h in info.Outline)
                if (h.Text.Length > 0 && h.Id.Length > 0)
                    list.Add(new QuickItem(QuickKind.Heading, f, h.Id, h.Text, info.Title));
        }
        return list;
    }

    /// <summary>Alle Suchwörter müssen vorkommen (Groß-/Kleinschreibung egal). Wortanfang und Titeltreffer ranken höher, Dokumente vor Überschriften.</summary>
    public static IReadOnlyList<QuickItem> Filter(IReadOnlyList<QuickItem> items, string query, int max = 60)
    {
        var tokens = (query ?? "").Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return items.Where(i => i.Kind == QuickKind.Document).Take(max).ToList();
        var scored = new List<(QuickItem Item, int Score)>();
        foreach (var it in items)
        {
            var score = 0;
            var ok = true;
            foreach (var t in tokens)
            {
                var s = Score(it.Title, t, 100) + Score(it.Detail, t, 10);
                if (s == 0) { ok = false; break; }
                score += s;
            }
            if (!ok) continue;
            if (it.Kind == QuickKind.Document) score += 25;
            scored.Add((it, score));
        }
        return scored.OrderByDescending(x => x.Score).ThenBy(x => x.Item.Title.Length).Take(max).Select(x => x.Item).ToList();
    }

    private static int Score(string text, string token, int weight)
    {
        var i = text.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return 0;
        if (i == 0) return weight * 3;                                  // Anfang
        if (!char.IsLetterOrDigit(text[i - 1])) return weight * 2;      // Wortanfang
        return weight;
    }
}
