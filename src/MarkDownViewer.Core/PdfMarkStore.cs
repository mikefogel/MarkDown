using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarkDownViewer.Core;

/// <summary>Ein Rechteck einer Markierung auf einer Seite; alle Werte relativ zur Seitengröße (0…1).</summary>
public sealed record PdfRect([property: JsonPropertyName("p")] int Page, [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y, [property: JsonPropertyName("w")] double W, [property: JsonPropertyName("h")] double H);

public sealed record PdfMark(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("quote")] string Quote,
    [property: JsonPropertyName("color")] string Color,
    [property: JsonPropertyName("note")] string Note,
    [property: JsonPropertyName("rects")] List<PdfRect> Rects);

/// <summary>Markierungen und Notizen zu PDFs: nie in der PDF, sondern je Datei im Benutzerordner (<c>pdfmarks/&lt;hash&gt;.json</c>).</summary>
public sealed class PdfMarkStore
{
    private readonly string _dir;
    public PdfMarkStore(string? dir = null) =>
        _dir = dir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MarkDownViewer", "pdfmarks");

    private string FileFor(string pdfPath) =>
        Path.Combine(_dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(pdfPath)))).ToLowerInvariant()[..16] + ".json");

    public IReadOnlyList<PdfMark> Load(string pdfPath)
    {
        try { return JsonSerializer.Deserialize<List<PdfMark>>(File.ReadAllText(FileFor(pdfPath))) ?? []; }
        catch { return []; }
    }

    public string LoadJson(string pdfPath) => JsonSerializer.Serialize(Load(pdfPath));

    private void Save(string pdfPath, List<PdfMark> list)
    {
        try
        {
            Directory.CreateDirectory(_dir);
            var f = FileFor(pdfPath);
            if (list.Count == 0) { File.Delete(f); return; }
            File.WriteAllText(f, JsonSerializer.Serialize(list));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Fügt hinzu oder ersetzt (gleiche Id), z. B. wenn die Notiz geändert wurde.</summary>
    public void Upsert(string pdfPath, PdfMark m)
    {
        if (string.IsNullOrEmpty(m.Id) || m.Rects is null || m.Rects.Count == 0 || m.Rects.Count > 2000) return;
        if (m.Quote.Length > 4000) m = m with { Quote = m.Quote[..4000] };
        if (m.Note.Length > 8000) m = m with { Note = m.Note[..8000] };
        var list = Load(pdfPath).ToList();
        var i = list.FindIndex(x => x.Id == m.Id);
        if (i >= 0) list[i] = m;
        else { if (list.Count >= 1000) list.RemoveAt(0); list.Add(m); }
        Save(pdfPath, list);
    }

    public void Remove(string pdfPath, string id) => Save(pdfPath, Load(pdfPath).Where(x => x.Id != id).ToList());
}
