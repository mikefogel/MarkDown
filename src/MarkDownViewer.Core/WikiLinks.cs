using System.Text;
using System.Text.RegularExpressions;

namespace MarkDownViewer.Core;

/// <summary>
/// Obsidian-/Wiki-Syntax: <c>[[Seite]]</c>, <c>[[Seite|Text]]</c>, <c>[[Seite#Abschnitt]]</c>, <c>![[Bild.png]]</c>.
/// Wird vor dem Parsen in normale Markdown-Links umgeschrieben (Code-Blöcke und Inline-Code bleiben unberührt).
/// </summary>
public static partial class WikiLinks
{
    public static string Rewrite(string markdown, string baseDirectory)
    {
        if (!markdown.Contains("[[", StringComparison.Ordinal)) return markdown;

        var sb = new StringBuilder(markdown.Length + 64);
        var inFence = false;
        string fenceMark = "";
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw;
            var trimmed = line.TrimStart();
            if (inFence)
            {
                if (trimmed.StartsWith(fenceMark, StringComparison.Ordinal)) inFence = false;
                sb.Append(line).Append('\n');
                continue;
            }
            if (trimmed.StartsWith("```") || trimmed.StartsWith("~~~"))
            {
                inFence = true;
                fenceMark = trimmed[..3];
                sb.Append(line).Append('\n');
                continue;
            }
            // Inline-Code (`…`) auslassen: nur die Teile außerhalb der Backticks umschreiben
            var parts = line.Split('`');
            for (var i = 0; i < parts.Length; i += 2)
                parts[i] = WikiRegex().Replace(parts[i], m => Convert(m, baseDirectory));
            sb.Append(string.Join('`', parts)).Append('\n');
        }
        if (sb.Length > 0) sb.Length--; // letztes angehängtes '\n'
        return sb.ToString();
    }

    private static string Convert(Match m, string baseDir)
    {
        var embed = m.Groups[1].Value == "!";
        var inner = m.Groups[2].Value;
        string? label = null;
        var bar = inner.IndexOf('|');
        if (bar >= 0) { label = inner[(bar + 1)..].Trim(); inner = inner[..bar]; }
        string? fragment = null, heading = null;
        var hash = inner.IndexOf('#');
        if (hash >= 0) { heading = inner[(hash + 1)..].Trim(); fragment = Slug(heading); inner = inner[..hash]; }
        var target = inner.Trim();

        string url;
        if (target.Length == 0) url = "#" + fragment;
        else
        {
            var file = Find(target, baseDir, embed);
            url = EscapePath(file is null ? DefaultName(target, embed) : Path.GetRelativePath(baseDir, file).Replace('\\', '/'))
                  + (string.IsNullOrEmpty(fragment) ? "" : "#" + fragment);
        }
        label = string.IsNullOrEmpty(label) ? (target.Length > 0 ? (string.IsNullOrEmpty(heading) ? target : target + " › " + heading) : heading ?? inner) : label;
        label = label.Replace("[", "\\[").Replace("]", "\\]");
        return embed ? $"![{label}]({url})" : $"[{label}]({url})";
    }

    private static string DefaultName(string target, bool embed) =>
        Path.HasExtension(target) && (embed || LinkResolver.IsMarkdown(target)) ? target : target + ".md";

    private static readonly Dictionary<string, (DateTime At, string? Path)> Cache = new();

    /// <summary>
    /// Sucht die Datei im Ordner des Dokuments, dann in dessen Unterordnern und im übergeordneten Ordner samt Unterordnern.
    /// Die Suche ist begrenzt (Anzahl Einträge, Zeit) und wird kurz zwischengespeichert, damit sie nie hängen kann.
    /// </summary>
    private static string? Find(string target, string baseDir, bool embed)
    {
        var name = DefaultName(target, embed);
        var rel = name.Replace('/', Path.DirectorySeparatorChar);
        var direct = Path.Combine(baseDir, rel);
        if (File.Exists(direct)) return direct;

        var key = baseDir + "\0" + rel;
        lock (Cache)
            if (Cache.TryGetValue(key, out var c) && DateTime.UtcNow - c.At < TimeSpan.FromSeconds(10)) return c.Path;

        var fileName = Path.GetFileName(rel);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var budget = 20000;
        string? found = null;
        var dir = baseDir;
        // höchstens eine Ebene nach oben, und nie bis zur Wurzel des Laufwerks
        for (var up = 0; up < 2 && dir is not null && found is null; up++, dir = Path.GetDirectoryName(dir))
        {
            if (up > 0 && dir.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length < 3) break;
            found = Search(dir, fileName, ref budget, sw);
        }
        lock (Cache) Cache[key] = (DateTime.UtcNow, found);
        return found;
    }

    private static string? Search(string root, string fileName, ref int budget, System.Diagnostics.Stopwatch sw)
    {
        var queue = new Queue<string>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            var d = queue.Dequeue();
            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(d))
                {
                    if (--budget < 0 || sw.ElapsedMilliseconds > 400) return null;
                    var n = Path.GetFileName(entry);
                    if (string.Equals(n, fileName, StringComparison.OrdinalIgnoreCase) && File.Exists(entry)) return entry;
                    if (!n.StartsWith('.') && n is not ("node_modules" or "bin" or "obj") && Directory.Exists(entry)
                        && (File.GetAttributes(entry) & FileAttributes.ReparsePoint) == 0)
                        queue.Enqueue(entry);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    private static string EscapePath(string p) => string.Join('/', p.Split('/').Select(Uri.EscapeDataString));

    private static string Slug(string heading) =>
        Regex.Replace(heading.Trim().ToLowerInvariant().Replace(' ', '-'), @"[^\p{L}\p{N}\-_]", "");

    [GeneratedRegex(@"(!?)\[\[([^\[\]\r\n]+?)\]\]")]
    private static partial Regex WikiRegex();
}
