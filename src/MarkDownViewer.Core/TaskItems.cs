using System.Text;
using System.Text.RegularExpressions;

namespace MarkDownViewer.Core;

public enum ToggleResult { Changed, Unchanged, Stale, ReadOnly, Error }

/// <param name="Line">1-basiert</param>
public sealed record TaskItem(string Path, int Line, bool Checked, string Text);

/// <summary>Aufgaben-Kästchen (GFM-Aufgabenlisten): finden und – als einzige Schreibaktion des Viewers – abhaken.</summary>
public static partial class TaskItems
{
    [GeneratedRegex(@"^(\s*(?:>\s*)*(?:[-*+]|\d{1,9}[.)])\s+\[)([ xX])(\]\s+)(.*)$")]
    private static partial Regex TaskLine();

    [GeneratedRegex(@"^\s*(```|~~~)")]
    private static partial Regex Fence();

    /// <summary>Alle Kästchen einer Datei (Codeblöcke ausgenommen).</summary>
    public static IReadOnlyList<TaskItem> Scan(string path)
    {
        var list = new List<TaskItem>();
        string[] lines;
        try { lines = File.ReadAllLines(path); } catch (IOException) { return list; } catch (UnauthorizedAccessException) { return list; }
        var fence = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (Fence().IsMatch(lines[i])) { fence = !fence; continue; }
            if (fence) continue;
            var m = TaskLine().Match(lines[i]);
            if (m.Success) list.Add(new TaskItem(path, i + 1, m.Groups[2].Value != " ", m.Groups[4].Value.Trim()));
        }
        return list;
    }

    /// <summary>
    /// Setzt das Kästchen in der angegebenen Zeile (1-basiert) auf den gewünschten Zustand. Es wird nur das Zeichen in den Klammern getauscht;
    /// alles andere (Zeilenenden, Kodierung, BOM) bleibt unverändert. <paramref name="expectedWriteTicks"/> &gt; 0: nur schreiben, wenn die Datei
    /// seit dem Rendern nicht geändert wurde (sonst <see cref="ToggleResult.Stale"/>).
    /// </summary>
    public static ToggleResult Toggle(string path, int line, bool check, long expectedWriteTicks = 0)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return ToggleResult.Error;
            if (info.IsReadOnly) return ToggleResult.ReadOnly;
            if (expectedWriteTicks > 0 && info.LastWriteTimeUtc.Ticks != expectedWriteTicks) return ToggleResult.Stale;

            var bytes = File.ReadAllBytes(path);
            var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));

            var start = 0;
            for (var n = 1; n < line; n++)
            {
                var nl = text.IndexOf('\n', start);
                if (nl < 0) return ToggleResult.Stale;
                start = nl + 1;
            }
            var end = text.IndexOf('\n', start);
            if (end < 0) end = text.Length;
            var lineText = text[start..end].TrimEnd('\r');
            var m = TaskLine().Match(lineText);
            if (!m.Success) return ToggleResult.Stale;
            var isChecked = m.Groups[2].Value != " ";
            if (isChecked == check) return ToggleResult.Unchanged;

            var pos = start + m.Groups[1].Length;
            var sb = new StringBuilder(text) { [pos] = check ? 'x' : ' ' };
            var outBytes = new UTF8Encoding(false).GetBytes(sb.ToString());
            if (bom) outBytes = [0xEF, 0xBB, 0xBF, .. outBytes];

            var tmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ".mdv-" + Guid.NewGuid().ToString("N")[..8] + ".tmp");
            File.WriteAllBytes(tmp, outBytes);
            try { File.Move(tmp, path, overwrite: true); }
            catch { try { File.Delete(tmp); } catch { } throw; }
            return ToggleResult.Changed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException) { return ToggleResult.Error; }
    }
}
