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

    /// <summary>Sucht die Datei im Ordner des Dokuments, dann (wie ein Vault) in bis zu zwei Ordnern darüber samt Unterordnern.</summary>
    private static string? Find(string target, string baseDir, bool embed)
    {
        var name = DefaultName(target, embed);
        var rel = name.Replace('/', Path.DirectorySeparatorChar);
        var direct = Path.Combine(baseDir, rel);
        if (File.Exists(direct)) return direct;

        var dir = baseDir;
        for (var up = 0; up < 3 && dir is not null; up++, dir = Path.GetDirectoryName(dir))
        {
            try
            {
                var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
                var hit = Directory.EnumerateFiles(dir, Path.GetFileName(rel), opts).Take(1).FirstOrDefault();
                if (hit is not null) return hit;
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
