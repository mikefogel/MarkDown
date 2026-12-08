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
        var res = await _http.GetAsync(_server.FileUrl(svg));
        res.EnsureSuccessStatusCode();
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("<img id=\"img\"", html);
        Assert.Contains("?raw=1", html);
        var csp = string.Join(' ', res.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("img-src 'self'", csp);
        Assert.Contains("default-src 'none'", csp);

        var raw = await _http.GetAsync(_server.FileUrl(svg) + "?raw=1");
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
}
