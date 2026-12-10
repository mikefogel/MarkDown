using MarkDownViewer.Core;
using Xunit;

namespace MarkDownViewer.Tests;

public class ImageTests : IAsyncLifetime
{
    private LocalServer _server = null!;
    private readonly HttpClient _http = new();
    public async Task InitializeAsync() => _server = await LocalServer.StartAsync();
    public async Task DisposeAsync() { _http.Dispose(); await _server.DisposeAsync(); }

    [Theory]
    [InlineData("a.png", true)] [InlineData("a.JPG", true)] [InlineData("a.jpeg", true)] [InlineData("a.bmp", true)]
    [InlineData("a.svg", true)] [InlineData("a.md", false)] [InlineData("a.pdf", false)] [InlineData("a.txt", false)]
    public void IsImage_knows_the_formats(string name, bool expected) => Assert.Equal(expected, LinkResolver.IsImage(name));

    [Fact]
    public async Task Image_url_serves_a_viewer_page_and_raw_serves_the_file()
    {
        var dir = Tmp.Dir();
        var svg = Path.Combine(dir, "bild.svg");
        File.WriteAllText(svg, "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><script>alert(1)</script></svg>");
        var res = await _http.GetAsync(_server.DocUrl(svg));
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("<img id=\"img\"", html);
        Assert.Contains("id=\"tHand\"", html);
        Assert.Contains("id=\"tSel\"", html);
        Assert.DoesNotContain("raw=1", html);
        var csp = string.Join(' ', res.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("img-src 'self'", csp);
        Assert.Contains("default-src 'none'", csp);

        var raw = await _http.GetAsync(_server.FileUrl(svg)); // so lädt ein <img> in einem Dokument das Bild
        Assert.Equal("image/svg+xml", raw.Content.Headers.ContentType?.MediaType);
        Assert.Contains("sandbox", string.Join(' ', raw.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public void Image_is_a_leaf_document_with_file_name_as_title()
    {
        var png = Path.Combine(Tmp.Dir(), "x.png");
        File.WriteAllBytes(png, [0x89, 0x50]);
        var e = new MarkdownEngine();
        Assert.Equal("x.png", e.GetTitle(png));
        Assert.Empty(e.Analyze(png).Outline);
        Assert.Empty(e.GetLinkedMarkdownFiles(png));
    }

    [Fact]
    public void Image_option_adds_leaves_to_the_tree_only_when_on()
    {
        var dir = Tmp.Dir();
        File.WriteAllBytes(Path.Combine(dir, "plan.png"), [1]);
        File.WriteAllText(Path.Combine(dir, "a.md"), "# A\n\n[Plan](plan.png) und ![eingebettet](plan.png)\n");
        var e = new MarkdownEngine();
        var off = DocumentTree.Build(Path.Combine(dir, "a.md"), e);
        Assert.Empty(off.Children);
        e.ImagesInTree = true;
        var on = DocumentTree.Build(Path.Combine(dir, "a.md"), e);
        var leaf = Assert.Single(on.Children);
        Assert.True(leaf.IsImage);
        Assert.Single(DocumentTree.Flatten(on));
    }

    [Fact]
    public void Folder_overview_gets_a_gallery_only_with_the_option()
    {
        var dir = Tmp.Dir();
        File.WriteAllText(Path.Combine(dir, "a.md"), "# A");
        File.WriteAllBytes(Path.Combine(dir, "x.jpg"), [1]);
        var e = new MarkdownEngine();
        Assert.DoesNotContain("## Bilder", FolderIndex.BuildMarkdown(dir, e));
        e.ImagesInTree = true;
        var md = FolderIndex.BuildMarkdown(dir, e);
        Assert.Contains("## Bilder", md);
        Assert.Contains("x.jpg", md);
        Assert.Contains("{.thumb}", md);
    }

    [Fact]
    public async Task Image_page_links_to_neighbours_in_the_same_folder()
    {
        var dir = Tmp.Dir();
        foreach (var n in new[] { "a.png", "b.png", "c.png" }) File.WriteAllBytes(Path.Combine(dir, n), [1]);
        var html = await _http.GetStringAsync(_server.DocUrl(Path.Combine(dir, "b.png")));
        Assert.Contains("data-prev=\"" + _server.FileUrl(Path.Combine(dir, "a.png")) + "?view=1", html);
        Assert.Contains("data-next=\"" + _server.FileUrl(Path.Combine(dir, "c.png")), html);
        Assert.Contains("2 / 3", html);
    }

    [Fact]
    public void File_uri_images_are_served_through_the_local_server()
    {
        var dir = Tmp.Dir();
        var png = Path.Combine(dir, "x.png");
        File.WriteAllBytes(png, [1]);
        var md = Path.Combine(dir, "a.md");
        File.WriteAllText(md, $"![x](<{new Uri(png).AbsoluteUri}>)\n");
        var html = new MarkdownEngine().RenderPage(md, new RenderOptions(ViewMode.Normal, "light", 0, "http://h/a/", "n", _server.FileUrl));
        Assert.Contains("src=\"" + _server.FileUrl(png) + "\"", html);
    }
}
