using System.Text;
using MarkDownViewer.Core;

namespace MarkDownViewer.Tests;

/// <summary>Baut kleine, gültige PDFs für die Tests (ohne Fremdbibliothek).</summary>
internal static class PdfMaker
{
    public static string Write(string dir, string name, params string[] pageTexts)
    {
        var objs = new List<string>();
        var n = pageTexts.Length;
        objs.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objs.Add($"<< /Type /Pages /Count {n} /Kids [{string.Join(' ', Enumerable.Range(0, n).Select(i => $"{3 + i * 2} 0 R"))}] >>");
        for (var i = 0; i < n; i++)
        {
            var content = $"BT /F1 18 Tf 72 700 Td ({pageTexts[i].Replace("(", "\\(").Replace(")", "\\)")}) Tj ET";
            objs.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents {4 + i * 2} 0 R /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >>");
            objs.Add($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
        }
        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objs.Count; i++)
        {
            offsets.Add(sb.Length);
            sb.Append($"{i + 1} 0 obj\n{objs[i]}\nendobj\n");
        }
        var xref = sb.Length;
        sb.Append($"xref\n0 {objs.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append($"{o:D10} 00000 n \n");
        sb.Append($"trailer\n<< /Size {objs.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes(sb.ToString()));
        return path;
    }
}

public class PdfTextTests
{
    [Fact]
    public void Extracts_text_per_page_and_searches_with_page_numbers()
    {
        var pdf = PdfMaker.Write(Tmp.Dir(), "a.pdf", "Erste Seite Apfel", "Zweite Seite Birne", "Dritte Seite Apfel");
        var pages = PdfText.Pages(pdf);
        Assert.Equal(3, pages.Count);
        Assert.Contains("Birne", pages[1]);
        var hits = PdfText.Search(pdf, "apfel").ToList();
        Assert.Equal([1, 3], hits.Select(h => h.Line));
        Assert.Contains("Apfel", hits[0].Snippet);
    }

    [Fact]
    public void Title_falls_back_to_file_name_and_broken_files_do_not_throw()
    {
        var d = Tmp.Dir();
        var pdf = PdfMaker.Write(d, "mein-buch.pdf", "x");
        Assert.Equal("mein-buch", PdfText.Title(pdf));
        var kaputt = Tmp.File(d, "kaputt.pdf", "das ist keine PDF");
        Assert.Empty(PdfText.Pages(kaputt));
        Assert.Equal("kaputt", PdfText.Title(kaputt));
        Assert.Empty(PdfText.Pages(Path.Combine(d, "gibt-es-nicht.pdf")));
    }

    [Fact]
    public void Tree_search_includes_pdf_files()
    {
        var d = Tmp.Dir();
        var md = Tmp.File(d, "a.md", "# A\nein Birnbaum steht hier");
        var pdf = PdfMaker.Write(d, "b.pdf", "nichts", "auch eine Birne");
        var hits = TreeSearch.Search([md, pdf], "birn");
        Assert.Equal(2, hits.Count);
        Assert.Contains(hits, h => h.Path == pdf && h.Line == 2);
        Assert.Contains(hits, h => h.Path == md && h.Line == 2);
    }
}

public class PdfTreeTests
{
    [Fact]
    public void Markdown_link_to_pdf_becomes_a_pdf_leaf_and_is_not_parsed_as_markdown()
    {
        var d = Tmp.Dir();
        var pdf = PdfMaker.Write(d, "anhang.pdf", "x");
        var a = Tmp.File(d, "a.md", "# A\n[Anhang](anhang.pdf) und [B](b.md)\n");
        Tmp.File(d, "b.md", "# B\n");
        var engine = new MarkdownEngine();
        Assert.Equal([pdf], engine.GetLinkedPdfFiles(a));
        Assert.Empty(engine.GetLinkedMarkdownFiles(pdf));
        var root = DocumentTree.Build(a, engine);
        Assert.Equal(2, root.Children.Count);
        Assert.True(root.Children[0].IsPdf);
        Assert.Equal("anhang.pdf", root.Children[0].Title);
        Assert.DoesNotContain(DocumentTree.Flatten(root), n => n.IsPdf);
        Assert.Equal([pdf], DocumentTree.FlattenPdfs(root).Select(n => n.Path));
    }

    [Fact]
    public void Engine_handles_pdf_paths_without_parsing_them()
    {
        var pdf = PdfMaker.Write(Tmp.Dir(), "x.pdf", "Hallo");
        var engine = new MarkdownEngine();
        Assert.Equal("x", engine.GetTitle(pdf));
        Assert.Empty(engine.Analyze(pdf).Outline);
    }

    [Fact]
    public void Folder_overview_lists_pdf_files()
    {
        var d = Tmp.Dir();
        Tmp.File(d, "a.md", "# A\n");
        PdfMaker.Write(Path.Combine(Directory.CreateDirectory(Path.Combine(d, "unter")).FullName), "papier.pdf", "x");
        var md = FolderIndex.BuildMarkdown(d, new MarkdownEngine());
        Assert.Contains("## PDF-Dateien", md);
        Assert.Contains("papier", md);
        Assert.Contains(".pdf", md);
    }

    [Theory]
    [InlineData("a.pdf", true)]
    [InlineData("A.PDF", true)]
    [InlineData("a.md", false)]
    [InlineData("pdf", false)]
    public void IsPdf_checks_extension_case_insensitively(string name, bool expected) =>
        Assert.Equal(expected, LinkResolver.IsPdf(name));
}

public class PdfMarkStoreTests
{
    [Fact]
    public void Upsert_replaces_by_id_and_remove_deletes_the_file_when_empty()
    {
        var store = new PdfMarkStore(Tmp.Dir());
        var pdf = PdfMaker.Write(Tmp.Dir(), "m.pdf", "x");
        var m = new PdfMark("id1", 1, "Zitat", "yellow", "", [new PdfRect(1, 0.1, 0.2, 0.3, 0.05)]);
        store.Upsert(pdf, m);
        store.Upsert(pdf, m with { Note = "Notiz", Color = "green" });
        store.Upsert(pdf, new PdfMark("id2", 2, "Zwei", "blue", "", [new PdfRect(2, 0, 0, 0.5, 0.1)]));
        var all = store.Load(pdf);
        Assert.Equal(2, all.Count);
        Assert.Equal("Notiz", all.First(x => x.Id == "id1").Note);
        Assert.Contains("\"rects\"", store.LoadJson(pdf));
        store.Remove(pdf, "id1"); store.Remove(pdf, "id2");
        Assert.Empty(store.Load(pdf));
    }

    [Fact]
    public void Invalid_marks_are_ignored()
    {
        var store = new PdfMarkStore(Tmp.Dir());
        var pdf = PdfMaker.Write(Tmp.Dir(), "m.pdf", "x");
        store.Upsert(pdf, new PdfMark("", 1, "x", "yellow", "", [new PdfRect(1, 0, 0, 1, 1)]));
        store.Upsert(pdf, new PdfMark("a", 1, "x", "yellow", "", []));
        Assert.Empty(store.Load(pdf));
    }
}

public class PdfServerTests : IAsyncLifetime
{
    private LocalServer _server = null!;
    private readonly HttpClient _http = new();
    public async Task InitializeAsync() => _server = await LocalServer.StartAsync();
    public async Task DisposeAsync() { _http.Dispose(); await _server.DisposeAsync(); }

    [Fact]
    public async Task Pdf_url_serves_the_viewer_page_with_a_strict_csp_and_raw_serves_the_file()
    {
        var pdf = PdfMaker.Write(Tmp.Dir(), "s.pdf", "Servertest");
        var res = await _http.GetAsync(_server.DocUrl(pdf, theme: "dark", scrollY: 2500));
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("pdf-viewer.js", html);
        Assert.Contains("data-theme=\"dark\"", html);
        Assert.Contains("data-y=\"2500\"", html);
        Assert.Contains("?raw=1", html);
        var csp = string.Join(' ', res.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("worker-src 'self'", csp);
        Assert.Contains("connect-src 'self'", csp);
        Assert.DoesNotContain("unsafe-eval", csp.Replace("wasm-unsafe-eval", ""));
        Assert.Contains("frame-src 'none'", csp);

        var js = await _http.GetStringAsync(_server.BaseUrl + "a/pdf-viewer.js");
        Assert.Contains("setTool('hand')", js);
        Assert.Contains("setTool('select')", js);

        var raw = await _http.GetAsync(_server.FileUrl(pdf) + "?raw=1");
        Assert.Equal("application/pdf", raw.Content.Headers.ContentType?.MediaType);
        Assert.Equal(await File.ReadAllBytesAsync(pdf), await raw.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Pdf_page_embeds_the_marks_of_that_file_only()
    {
        var d = Tmp.Dir();
        var a = PdfMaker.Write(d, "a.pdf", "x");
        var b = PdfMaker.Write(d, "b.pdf", "y");
        _server.View.PdfMarks.Upsert(a, new PdfMark("m1", 1, "nurA", "yellow", "", [new PdfRect(1, 0, 0, 0.5, 0.1)]));
        try
        {
            Assert.Contains("nurA", await _http.GetStringAsync(_server.DocUrl(a)));
            Assert.DoesNotContain("nurA", await _http.GetStringAsync(_server.DocUrl(b)));
        }
        finally { _server.View.PdfMarks.Remove(a, "m1"); }
    }

    [Theory]
    [InlineData("pdf.min.mjs", "text/javascript")]
    [InlineData("pdf.worker.min.mjs", "text/javascript")]
    [InlineData("pdf_viewer.mjs", "text/javascript")]
    [InlineData("pdf_viewer.css", "text/css")]
    [InlineData("pdf-viewer.js", "text/javascript")]
    [InlineData("cm/78-EUC-H.bcmap", null)]
    [InlineData("sf/LiberationSans-Regular.ttf", null)]
    [InlineData("wasm/openjpeg.wasm", "application/wasm")]
    public async Task Pdf_assets_are_served(string name, string? type)
    {
        var res = await _http.GetAsync(_server.BaseUrl + "a/" + name);
        Assert.Equal(System.Net.HttpStatusCode.OK, res.StatusCode);
        if (type is not null) Assert.Equal(type, res.Content.Headers.ContentType?.MediaType);
        Assert.True((await res.Content.ReadAsByteArrayAsync()).Length > 100);
    }

    [Theory]
    [InlineData("cm%2F..%2Fapp.js")]
    [InlineData("xx/78-EUC-H.bcmap")]
    [InlineData("cm/a/b")]
    public async Task Pdf_asset_paths_cannot_escape(string name)
    {
        var res = await _http.GetAsync(_server.BaseUrl + "a/" + name);
        Assert.NotEqual(System.Net.HttpStatusCode.OK, res.StatusCode);
    }
}
