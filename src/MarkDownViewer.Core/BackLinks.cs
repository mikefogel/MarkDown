namespace MarkDownViewer.Core;

public sealed record BackLink(string Path, string Title);

public sealed record BackLinkResult(string Root, IReadOnlyList<BackLink> Links, bool Complete);

/// <summary>
/// „Wo wird diese Seite verlinkt?“ – durchsucht den Projektordner (nächster Ordner mit .git oder .obsidian,
/// sonst der übergeordnete Ordner) nach Markdown-Dateien, die auf das Dokument zeigen. Begrenzt in Dateizahl und Zeit.
/// </summary>
public static class BackLinks
{
    private static readonly object Gate = new();
    private static (string Root, DateTime At, Dictionary<string, List<string>> Index, bool Complete, List<string> Files)? _cache;

    public static string FindRoot(string file)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        var d = dir;
        for (var i = 0; i < 8 && d is not null; i++, d = Path.GetDirectoryName(d))
            if (Directory.Exists(Path.Combine(d, ".git")) || Directory.Exists(Path.Combine(d, ".obsidian"))) return d;
        var parent = Path.GetDirectoryName(dir);
        return parent is not null && parent.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length >= 3 ? parent : dir;
    }

    public static BackLinkResult Find(string target, MarkdownEngine engine, int maxFiles = 3000, int budgetMs = 5000)
    {
        target = Path.GetFullPath(target);
        var root = FindRoot(target);
        var (index, complete, _) = GetIndex(root, engine, maxFiles, budgetMs);
        var links = index.TryGetValue(target, out var src)
            ? src.Where(p => !LinkResolver.PathComparer.Equals(p, target)).Select(p => new BackLink(p, engine.GetTitle(p))).OrderBy(b => b.Path, LinkResolver.PathComparer).ToList()
            : [];
        return new BackLinkResult(root, links, complete);
    }

    private static (Dictionary<string, List<string>> Index, bool Complete, List<string> Files) GetIndex(string root, MarkdownEngine engine, int maxFiles, int budgetMs)
    {
        lock (Gate)
        {
            if (_cache is { } c && c.Root == root && DateTime.UtcNow - c.At < TimeSpan.FromSeconds(20)) return (c.Index, c.Complete, c.Files);
            var (index, complete, files) = BuildIndex(root, engine, maxFiles, budgetMs);
            _cache = (root, DateTime.UtcNow, index, complete, files);
            return (index, complete, files);
        }
    }

    /// <summary>Markdown-Dateien im Projektordner von <paramref name="anyFile"/>, auf die kein anderes Dokument verweist (ohne index/README, die Einstiegspunkte sind).</summary>
    public static (string Root, IReadOnlyList<BackLink> Orphans, bool Complete) FindOrphans(string anyFile, MarkdownEngine engine, int maxFiles = 3000, int budgetMs = 5000)
    {
        var root = FindRoot(anyFile);
        var (index, complete, files) = GetIndex(root, engine, maxFiles, budgetMs);
        var orphans = files
            .Where(f => !LinkResolver.IndexNames.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase) && (!index.TryGetValue(f, out var src) || src.All(s => LinkResolver.PathComparer.Equals(s, f))))
            .Select(f => new BackLink(f, engine.GetTitle(f)))
            .ToList();
        return (root, orphans, complete);
    }

    public static void ClearCache() { lock (Gate) _cache = null; }

    private static (Dictionary<string, List<string>>, bool, List<string>) BuildIndex(string root, MarkdownEngine engine, int maxFiles, int budgetMs)
    {
        var index = new Dictionary<string, List<string>>(LinkResolver.PathComparer);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var count = 0;
        var complete = true;
        var files = new List<string>();
        foreach (var file in EnumerateMarkdown(root))
        {
            if (++count > maxFiles || sw.ElapsedMilliseconds > budgetMs) { complete = false; break; }
            files.Add(file);
            foreach (var linked in engine.GetLinkedMarkdownFiles(file))
            {
                if (!index.TryGetValue(linked, out var list)) index[linked] = list = [];
                list.Add(file);
            }
        }
        return (index, complete, files);
    }

    private static IEnumerable<string> EnumerateMarkdown(string root)
    {
        var queue = new Queue<string>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            var d = queue.Dequeue();
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(d); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (var e in entries.Order(StringComparer.Ordinal))
            {
                var name = Path.GetFileName(e);
                if (Directory.Exists(e))
                {
                    if (!name.StartsWith('.') && name is not ("node_modules" or "bin" or "obj")
                        && (File.GetAttributes(e) & FileAttributes.ReparsePoint) == 0) queue.Enqueue(e);
                }
                else if (LinkResolver.IsMarkdown(e)) yield return Path.GetFullPath(e);
            }
        }
    }
}
