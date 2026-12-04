using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MarkDownViewer.Core;

/// <param name="Prefix">Text direkt vor der Markierung (zum Wiederfinden)</param>
/// <param name="Suffix">Text direkt danach</param>
public sealed record Highlight(string Id, string Quote, string Prefix, string Suffix, string Color);

/// <summary>
/// Textmarker: Die Markierungen stehen nie in der Markdown-Datei, sondern in einer Zusatzdatei je Dokument im Benutzerordner.
/// </summary>
public sealed class HighlightStore
{
    private readonly string _dir;
    public HighlightStore(string? dir = null) =>
        _dir = dir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MarkDownViewer", "highlights");

    private string FileFor(string docPath) =>
        Path.Combine(_dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(docPath)))).ToLowerInvariant()[..16] + ".json");

    public IReadOnlyList<Highlight> Load(string docPath)
    {
        try { return JsonSerializer.Deserialize<List<Highlight>>(File.ReadAllText(FileFor(docPath))) ?? []; }
        catch { return []; }
    }

    public string LoadJson(string docPath) => JsonSerializer.Serialize(Load(docPath));

    private void Save(string docPath, List<Highlight> list)
    {
        try
        {
            Directory.CreateDirectory(_dir);
            var f = FileFor(docPath);
            if (list.Count == 0) { File.Delete(f); return; }
            File.WriteAllText(f, JsonSerializer.Serialize(list));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Add(string docPath, Highlight h)
    {
        if (string.IsNullOrWhiteSpace(h.Quote) || h.Quote.Length > 2000) return;
        var list = Load(docPath).Where(x => x.Id != h.Id).ToList();
        if (list.Count >= 500) list.RemoveAt(0);
        list.Add(h);
        Save(docPath, list);
    }

    public void Remove(string docPath, string id) => Save(docPath, Load(docPath).Where(x => x.Id != id).ToList());
}
