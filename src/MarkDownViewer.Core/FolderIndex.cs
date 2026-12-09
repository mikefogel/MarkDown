using System.Security.Cryptography;
using System.Text;

namespace MarkDownViewer.Core;

/// <summary>
/// „Ordner öffnen“: erzeugt eine Übersichtsseite (Markdown) mit allen Markdown-Dateien eines Ordners, gegliedert nach Unterordnern.
/// Die Seite wird in den Temp-Ordner geschrieben und wie ein normales Dokument geöffnet; Baum, Suche, Linkprüfung und Baumdruck
/// arbeiten dadurch für den ganzen Ordner.
/// </summary>
public static class FolderIndex
{
    public const int MaxFiles = 2000;

    public static string Title(string folder) => "Ordner: " + FolderName(folder);

    public static string FolderName(string folder)
    {
        var full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(full);
        return name.Length > 0 ? name : full;
    }

    /// <summary>Schreibt die Übersicht und gibt den Pfad der erzeugten Datei zurück.</summary>
    public static string Write(string folder, MarkdownEngine engine)
    {
        folder = Path.GetFullPath(folder);
        var dir = Path.Combine(Path.GetTempPath(), "MarkDownViewer", "folders");
        Directory.CreateDirectory(dir);
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))[..16].ToLowerInvariant();
        var file = Path.Combine(dir, $"folder-{id}.md");
        File.WriteAllText(file, BuildMarkdown(folder, engine), new UTF8Encoding(false));
        return file;
    }

    public static bool IsIndexFile(string path) =>
        Path.GetFileName(path).StartsWith("folder-", StringComparison.Ordinal) &&
        string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), "folders", StringComparison.Ordinal) &&
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(), "MarkDownViewer")), StringComparison.Ordinal);

    public static string BuildMarkdown(string folder, MarkdownEngine engine)
    {
        folder = Path.GetFullPath(folder);
        var files = new List<string>();
        var truncated = false;
        foreach (var f in Enumerate(folder))
        {
            if (files.Count >= MaxFiles) { truncated = true; break; }
            files.Add(f);
        }

        var sb = new StringBuilder();
        sb.Append("# ").Append(Esc(Title(folder))).Append("\n\n");
        sb.Append(files.Count).Append(files.Count == 1 ? " Markdown-Datei in `" : " Markdown-Dateien in `").Append(folder.Replace("`", "")).Append("`");
        if (truncated) sb.Append(" (nur die ersten ").Append(MaxFiles).Append(" angezeigt)");
        sb.Append("\n\n");
        var pdfs = EnumeratePdfs(folder).Take(MaxFiles).ToList();
        var images = engine.ImagesInTree ? EnumerateImages(folder).Take(MaxImages).ToList() : [];
        if (files.Count == 0 && pdfs.Count == 0 && images.Count == 0) { sb.Append("*Keine Markdown-Dateien gefunden.*\n"); return sb.ToString(); }

        foreach (var group in files.GroupBy(f => Path.GetDirectoryName(f)!))
        {
            var rel = Path.GetRelativePath(folder, group.Key).Replace('\\', '/');
            sb.Append("## ").Append(rel == "." ? "Hauptordner" : Esc(rel)).Append("\n\n");
            foreach (var f in group)
            {
                string title;
                try { title = engine.GetTitle(f); } catch { title = Path.GetFileNameWithoutExtension(f); }
                // Ein Ein-Zeichen-Titel wie „X“ ergäbe „- [X](…)“, und Markdig liest „[X]“ als Aufgabenlisten-Kästchen:
                // ein unsichtbares Zeichen dahinter verhindert das.
                var label = Esc(title) + (title.Trim().Length == 1 ? "\u200B" : "");
                sb.Append("- [").Append(label).Append("](<").Append(new Uri(f).AbsoluteUri).Append(">) – `")
                  .Append(Path.GetFileName(f).Replace("`", "")).Append("`\n");
            }
            sb.Append('\n');
        }
        if (pdfs.Count > 0)
        {
            sb.Append("## PDF-Dateien\n\n");
            foreach (var f in pdfs)
            {
                var rel = Path.GetRelativePath(folder, f).Replace('\\', '/');
                sb.Append("- [").Append(Esc(Path.GetFileNameWithoutExtension(f))).Append("](<").Append(new Uri(f).AbsoluteUri).Append(">) – `")
                  .Append(rel.Replace("`", "")).Append("`\n");
            }
            sb.Append('\n');
        }
        if (images.Count > 0)
        {
            sb.Append("\n## Bilder\n\n");
            foreach (var f in images)
            {
                var url = new Uri(f).AbsoluteUri;
                var name = Path.GetFileName(f).Replace("]", "").Replace("[", "");
                sb.Append("[![").Append(name).Append("](<").Append(url).Append(">)](<").Append(url).Append(">){.thumb} ");
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>PDF-Dateien des Ordners (rekursiv, gleiche Ausschlüsse wie bei Markdown), alphabetisch nach Pfad.</summary>
    public static IEnumerable<string> EnumeratePdfs(string folder)
    {
        var queue = new Queue<string>();
        queue.Enqueue(folder);
        while (queue.Count > 0)
        {
            var d = queue.Dequeue();
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(d); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (var f in entries.Where(e => !Directory.Exists(e) && LinkResolver.IsPdf(e)).OrderBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase))
                yield return Path.GetFullPath(f);
            foreach (var sub in entries.Where(Directory.Exists).OrderBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase))
            {
                var n = Path.GetFileName(sub);
                if (n.StartsWith('.') || n is "node_modules" or "bin" or "obj") continue;
                try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                queue.Enqueue(sub);
            }
        }
    }

    public const int MaxImages = 200;

    /// <summary>Bilddateien des Ordners (rekursiv, gleiche Ausschlüsse), alphabetisch nach Pfad.</summary>
    public static IEnumerable<string> EnumerateImages(string folder)
    {
        var queue = new Queue<string>();
        queue.Enqueue(folder);
        while (queue.Count > 0)
        {
            var d = queue.Dequeue();
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(d); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (var f in entries.Where(e => !Directory.Exists(e) && LinkResolver.IsImage(e)).OrderBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase))
                yield return Path.GetFullPath(f);
            foreach (var sub in entries.Where(Directory.Exists).OrderBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase))
            {
                var n = Path.GetFileName(sub);
                if (n.StartsWith('.') || n is "node_modules" or "bin" or "obj") continue;
                try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                queue.Enqueue(sub);
            }
        }
    }

    /// <summary>Markdown-Dateien in Leseordnung: je Ordner zuerst index/README, dann alphabetisch; Unterordner danach.</summary>
    public static IEnumerable<string> Enumerate(string folder)
    {
        var queue = new Queue<string>();
        queue.Enqueue(folder);
        while (queue.Count > 0)
        {
            var d = queue.Dequeue();
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(d); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            var docs = entries.Where(e => !Directory.Exists(e) && LinkResolver.IsMarkdown(e))
                .OrderBy(e => Array.FindIndex(LinkResolver.IndexNames, n => string.Equals(n, Path.GetFileName(e), StringComparison.OrdinalIgnoreCase)) is var i && i >= 0 ? 0 : 1)
                .ThenBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase);
            foreach (var f in docs) yield return Path.GetFullPath(f);

            foreach (var sub in entries.Where(Directory.Exists).OrderBy(e => Path.GetFileName(e), StringComparer.OrdinalIgnoreCase))
            {
                var n = Path.GetFileName(sub);
                if (n.StartsWith('.') || n is "node_modules" or "bin" or "obj") continue;
                try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                queue.Enqueue(sub);
            }
        }
    }

    private static string Esc(string s)
    {
        var sb = new StringBuilder(s.Length + 4);
        foreach (var c in s)
        {
            if (c is '\\' or '[' or ']' or '<' or '>' or '*' or '_' or '`' or '#' or '|') sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }
}
