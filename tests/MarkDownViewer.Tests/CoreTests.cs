using MarkDownViewer.Core;

namespace MarkDownViewer.Tests;

public class FileUrlTests
{
    [Fact]
    public void Roundtrip_with_spaces_umlauts_and_hash()
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Mein Ordner", "Käse #1 & mehr.md"));
        var url = FileUrls.ToUrlPath(path);
        Assert.DoesNotContain(' ', url);
        Assert.DoesNotContain('#', url);
        Assert.True(FileUrls.TryFromUrlPath(url, out var back));
        Assert.Equal(path, back);
    }

    [Fact]
    public void Rejects_traversal_segments() =>
        Assert.False(FileUrls.TryFromUrlPath("f/a/../b", out _));
}

public class LinkResolverTests
{
    private static readonly string Dir = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "docs"));

    [Theory]
    [InlineData("#abschnitt", LinkKind.Anchor)]
    [InlineData("kapitel/a.md", LinkKind.Markdown)]
    [InlineData("kapitel/a.md#x", LinkKind.Markdown)]
    [InlineData("bild.png", LinkKind.LocalFile)]
    [InlineData("handbuch.pdf", LinkKind.LocalFile)]
    [InlineData("https://example.org/a.md", LinkKind.External)]
    [InlineData("mailto:a@b.de", LinkKind.External)]
    public void Classifies(string href, LinkKind kind) =>
        Assert.Equal(kind, LinkResolver.Resolve(href, Dir).Kind);

    [Fact]
    public void Resolves_relative_parent_and_decodes()
    {
        var r = LinkResolver.Resolve("../x/Mein%20Kapitel.md#teil-2", Path.Combine(Dir, "sub"));
        Assert.Equal(Path.GetFullPath(Path.Combine(Dir, "x", "Mein Kapitel.md")), r.Path);
        Assert.Equal("teil-2", r.Fragment);
    }
}

public class NavigationHistoryTests
{
    [Fact]
    public void Back_and_forward_restore_scroll_positions()
    {
        var h = new NavigationHistory();
        h.Navigate(new HistoryEntry("/a.md"));
        h.UpdateScroll(120);
        h.Navigate(new HistoryEntry("/b.md"));
        h.UpdateScroll(300);

        var back = h.Back();
        Assert.Equal("/a.md", back!.Path);
        Assert.Equal(120, back.ScrollY);
        Assert.True(h.CanGoForward);

        var fwd = h.Forward();
        Assert.Equal("/b.md", fwd!.Path);
        Assert.Equal(300, fwd.ScrollY);
    }

    [Fact]
    public void New_navigation_clears_forward_stack()
    {
        var h = new NavigationHistory();
        h.Navigate(new HistoryEntry("/a.md"));
        h.Navigate(new HistoryEntry("/b.md"));
        h.Back();
        h.Navigate(new HistoryEntry("/c.md"));
        Assert.False(h.CanGoForward);
        Assert.Equal("/a.md", h.Back()!.Path);
        Assert.Null(h.Back());
    }
}

public class DocumentTreeTests
{
    [Fact]
    public void Builds_tree_from_current_file_and_survives_cycles()
    {
        using var d = new TestDir();
        var index = d.Write("index.md", "# Index\n[A](a.md)\n[B](sub/b.md)\n[Kaputt](nix.md)\n[Web](https://x.org)");
        d.Write("a.md", "# Alpha\n[zurück](index.md)\n[B](sub/b.md)");
        d.Write("sub/b.md", "# Beta\n[A](../a.md)");

        var engine = new MarkdownEngine();
        var root = DocumentTree.Build(index, engine);
        Assert.Equal("Index", root.Title);
        Assert.Equal(["Alpha", "Beta"], root.Children.Select(c => c.Title));

        var flat = DocumentTree.Flatten(root);
        Assert.Equal(["Index", "Alpha", "Beta"], flat.Select(n => n.Title));

        // Wurzel mitten im Baum: Baum entsteht ab der aktuellen Datei
        var mid = DocumentTree.Build(Path.Combine(d.Root, "a.md"), engine);
        Assert.Equal("Alpha", mid.Title);
        Assert.Equal(["Alpha", "Index", "Beta"], DocumentTree.Flatten(mid).Select(n => n.Title));
    }
}

public class TreeSearchTests
{
    [Fact]
    public void Finds_case_insensitive_with_line_numbers()
    {
        using var d = new TestDir();
        var f = d.Write("x.md", "eins\nZwei Äpfel\ndrei");
        var hits = TreeSearch.Search([f], "äpfel");
        var hit = Assert.Single(hits);
        Assert.Equal(2, hit.Line);
    }
}

public class EngineTests
{
    [Fact]
    public void Renders_mermaid_math_and_marks_broken_links()
    {
        using var d = new TestDir();
        var f = d.Write("a.md", "# T\n\n```mermaid\ngraph TD; A-->B\n```\n\n$x^2$\n\n[weg](fehlt.md) [da](a.md#t)");
        var html = new MarkdownEngine().RenderPage(f, new RenderOptions(ViewMode.Normal, "light", 0, "/t/a/", "N", p => "u" + p));
        Assert.Contains("class=\"mermaid\"", html);
        Assert.Contains("class=\"math\"", html);
        Assert.Contains("broken-link", html);
        Assert.Contains("<h1 id=\"t\"", html);
        Assert.Contains("nonce=\"N\"", html);
    }

    [Fact]
    public void Tree_print_includes_every_doc_once_and_rewrites_links()
    {
        using var d = new TestDir();
        var f = d.Write("index.md", "# Index\n[A](a.md)\n\n![](img/x.png)");
        d.Write("a.md", "# Alpha\n[zurück](index.md#index)");
        var html = new MarkdownEngine().RenderPage(f, new RenderOptions(ViewMode.PrintTree, "light", 0, "/t/a/", "N", p => "http://h/" + Path.GetFileName(p)));
        Assert.Contains("id=\"d0\"", html);
        Assert.Contains("id=\"d1\"", html);
        Assert.DoesNotContain("id=\"d2\"", html);
        Assert.Contains("href=\"#d1\"", html);
        Assert.Contains("href=\"#d0-index\"", html);
        Assert.Contains("id=\"d0-index\"", html);
        Assert.Contains("src=\"http://h/x.png\"", html);
    }
}

public class PrintStyleTests
{
    [Theory]
    [InlineData(ViewMode.PrintSingle)]
    [InlineData(ViewMode.PrintTree)]
    public void Print_views_are_always_light_even_if_dark_requested(ViewMode mode)
    {
        using var d = new TestDir();
        var f = d.Write("a.md", "# T\n\n```csharp\nint x;\n```");
        var html = new MarkdownEngine().RenderPage(f, new RenderOptions(mode, "dark", 0, "/t/a/", "N", p => p));
        Assert.Contains("data-theme=\"light\"", html);
        Assert.Contains("hljs-light.css", html);
        Assert.DoesNotContain("hljs-dark.css", html);
    }

    [Fact]
    public void Normal_view_keeps_requested_dark_theme()
    {
        using var d = new TestDir();
        var f = d.Write("a.md", "# T");
        var html = new MarkdownEngine().RenderPage(f, new RenderOptions(ViewMode.Normal, "dark", 0, "/t/a/", "N", p => p));
        Assert.Contains("data-theme=\"dark\"", html);
    }
}

public class RootRelativeTests
{
    [Fact]
    public void Absolute_paths_in_links_and_images_become_file_urls()
    {
        using var d = new TestDir();
        var target = d.Write("ziel.md", "# Ziel");
        var img = d.Write("b/bild.png", "x");
        // Wurzel-relativ ("/pfad/datei.md"); unter Windows ohne Laufwerksbuchstaben (gleiches Laufwerk)
        static string RootRel(string path)
        {
            var p = path.Replace('\\', '/');
            return p.Length > 1 && p[1] == ':' ? p[2..] : p;
        }
        var f = d.Write("a.md", $"[abs]({RootRel(target)})\n\n![]({RootRel(img)})\n\n![rel](b/bild.png)");
        var html = new MarkdownEngine().RenderPage(f, new RenderOptions(ViewMode.Normal, "light", 0, "/t/a/", "N", p => "http://h/" + Path.GetFileName(p)));
        Assert.Contains("href=\"http://h/ziel.md\"", html);
        Assert.Contains("src=\"http://h/bild.png\"", html);
        Assert.Contains("src=\"b/bild.png\"", html);
    }
}

public class FeatureTests
{
    private static string Render(string file) =>
        new MarkdownEngine().RenderPage(file, new RenderOptions(ViewMode.Normal, "light", 0, "/t/a/", "N", p => p));

    [Fact]
    public void Github_alerts_render_as_alert_blocks()
    {
        using var d = new TestDir();
        var html = Render(d.Write("a.md", "# T\n\n> [!WARNING]\n> Vorsicht\n"));
        Assert.Contains("markdown-alert-warning", html);
    }

    [Fact]
    public void Front_matter_becomes_collapsible_metadata_table()
    {
        using var d = new TestDir();
        var html = Render(d.Write("a.md", "---\ntitle: \"Hallo <b>\"\nautor: Mike\n---\n# T\n"));
        Assert.Contains("class=\"frontmatter\"", html);
        Assert.Contains("<th>autor</th><td>Mike</td>", html);
        Assert.Contains("Hallo &lt;b&gt;", html);
    }

    [Fact]
    public void Folder_link_resolves_to_its_index_or_readme()
    {
        using var d = new TestDir();
        var idx = d.Write("sub/README.md", "# Sub");
        var r = LinkResolver.Resolve("sub/", d.Root);
        Assert.Equal(LinkKind.Markdown, r.Kind);
        Assert.Equal(Path.GetFullPath(idx), r.Path);
        Directory.CreateDirectory(Path.Combine(d.Root, "leer"));
        Assert.Equal(LinkKind.LocalFile, LinkResolver.Resolve("leer", d.Root).Kind);
    }
}

public class WikiLinkTests
{
    [Fact]
    public void Rewrites_wiki_links_embeds_and_leaves_code_alone()
    {
        using var d = new TestDir();
        d.Write("Seite.md", "# Seite");
        d.Write("sub/Tief.md", "# Tief");
        d.Write("bilder/Foto.png", "x");
        var md = "[[Seite]] [[Seite|Text]] [[Seite#Mein Abschnitt]] [[Tief]] [[#Lokal]] ![[Foto.png]] [[Fehlt]]\n`[[Seite]]`\n```\n[[Seite]]\n```\n";
        var r = WikiLinks.Rewrite(md, d.Root);
        Assert.Contains("[Seite](Seite.md)", r);
        Assert.Contains("[Text](Seite.md)", r);
        Assert.Contains("[Seite › Mein Abschnitt](Seite.md#mein-abschnitt)", r);
        Assert.Contains("[Tief](sub/Tief.md)", r);
        Assert.Contains("[Lokal](#lokal)", r);
        Assert.Contains("![Foto.png](bilder/Foto.png)", r);
        Assert.Contains("[Fehlt](Fehlt.md)", r);
        Assert.Contains("`[[Seite]]`", r);
        Assert.Contains("```\n[[Seite]]\n```", r);
    }

    [Fact]
    public void Wiki_links_are_followed_in_the_document_tree()
    {
        using var d = new TestDir();
        var f = d.Write("index.md", "# I\n[[Kapitel]]");
        d.Write("Kapitel.md", "# K");
        var linked = new MarkdownEngine().GetLinkedMarkdownFiles(f);
        Assert.Single(linked);
    }
}

public class ChapterNavTests
{
    private static string Render(string file, string? from) =>
        new MarkdownEngine().RenderPage(file, new RenderOptions(ViewMode.Normal, "light", 0, "/t/a/", "N", p => "http://h/" + Path.GetFileName(p), from));

    [Fact]
    public void Chapter_nav_links_previous_up_and_next_sibling()
    {
        using var d = new TestDir();
        var idx = d.Write("index.md", "# Handbuch\n[A](a.md) [B](b.md) [C](c.md)");
        d.Write("a.md", "# Alpha"); var b = d.Write("b.md", "# Beta"); d.Write("c.md", "# Gamma");
        var html = Render(b, idx);
        Assert.Contains("class=\"chapter-nav\"", html);
        Assert.Contains("href=\"http://h/a.md\"", html);
        Assert.Contains("href=\"http://h/c.md\"", html);
        Assert.Contains("href=\"http://h/index.md\"", html);
        Assert.Contains("Alpha", html);
        Assert.Contains("Gamma", html);
    }

    [Fact]
    public void No_chapter_nav_without_or_with_unrelated_parent()
    {
        using var d = new TestDir();
        var idx = d.Write("index.md", "# I\n[A](a.md)");
        var a = d.Write("a.md", "# A"); var x = d.Write("x.md", "# X");
        Assert.DoesNotContain("chapter-nav\">", Render(a, null));
        Assert.DoesNotContain("chapter-nav\">", Render(x, idx));
    }

    [Fact]
    public void Page_carries_print_header_variables_with_escaped_title()
    {
        using var d = new TestDir();
        var html = Render(d.Write("a.md", "# Titel \"mit\" <b>\n"), null);
        Assert.Contains("--doc-title:&quot;", html);
        Assert.DoesNotContain("<b>\"", html);
    }

    [Fact]
    public void History_entry_keeps_parent()
    {
        var h = new NavigationHistory();
        h.Navigate(new HistoryEntry("/x/a.md", From: "/x/index.md"));
        h.Navigate(new HistoryEntry("/x/b.md"));
        Assert.Equal("/x/index.md", h.Back()!.From);
    }
}

public class LinkCheckTests
{
    [Fact]
    public void Finds_missing_files_images_and_anchors_but_not_valid_or_external_ones()
    {
        using var d = new TestDir();
        var idx = d.Write("index.md",
            "# Index\n\n## Gut\n\n[ok](a.md) [ok-anker](a.md#abschnitt-eins) [lokal](#gut) [web](https://example.org/x) [mail](mailto:a@b.c)\n" +
            "[weg](fehlt.md)\n[anker-weg](a.md#gibtsnicht)\n[lokal-weg](#nope)\n![bild](bilder/fehlt.png)\n" +
            "<a name=\"eigen\"></a>\n[eigen](#eigen)\n[fn](#fn:1)\n");
        d.Write("a.md", "# A\n\n## Abschnitt eins\n");
        var result = LinkChecker.Check([idx], new MarkdownEngine());
        Assert.Collection(result.OrderBy(r => r.Line),
            r => { Assert.Equal("fehlt.md", r.Url); Assert.Equal("Datei nicht gefunden", r.Reason); Assert.Equal(6, r.Line); },
            r => { Assert.Equal("a.md#gibtsnicht", r.Url); Assert.Equal("Anker nicht gefunden", r.Reason); },
            r => { Assert.Equal("#nope", r.Url); Assert.Equal("Anker nicht gefunden", r.Reason); },
            r => { Assert.Equal("bilder/fehlt.png", r.Url); Assert.Equal("Bild nicht gefunden", r.Reason); });
    }

    [Fact]
    public void Backlinks_list_documents_that_link_to_the_target()
    {
        using var d = new TestDir();
        Directory.CreateDirectory(Path.Combine(d.Root, ".git"));
        d.Write("index.md", "# Index\n[A](kapitel/a.md)");
        d.Write("andere.md", "# Andere\n[auch A](kapitel/a.md#x)");
        var a = d.Write("kapitel/a.md", "# A\n[zurück](../index.md)");
        d.Write("kapitel/b.md", "# B\nkeine Links");
        BackLinks.ClearCache();
        var r = BackLinks.Find(a, new MarkdownEngine());
        Assert.True(r.Complete);
        Assert.Equal(["andere.md", "index.md"], r.Links.Select(l => Path.GetFileName(l.Path)).ToArray());
        BackLinks.ClearCache();
        Assert.Equal(["a.md"], BackLinks.Find(Path.Combine(d.Root, "index.md"), new MarkdownEngine()).Links.Select(l => Path.GetFileName(l.Path)).Where(n => n == "a.md").ToArray());
    }
}

public class WideViewTests
{
    [Fact]
    public async Task Wide_flag_reaches_the_rendered_page_via_the_server_url()
    {
        using var d = new TestDir();
        var f = d.Write("a.md", "# T\ntext");
        await using var server = await LocalServer.StartAsync();
        using var http = new HttpClient();
        var narrow = await http.GetStringAsync(server.DocUrl(f));
        var wide = await http.GetStringAsync(server.DocUrl(f, wide: true));
        Assert.DoesNotContain("data-wide", narrow);
        Assert.Contains("data-wide=\"1\"", wide);
    }
}

public class QuickIndexTests
{
    [Fact]
    public void Builds_documents_and_headings_and_ranks_matches()
    {
        using var d = new TestDir();
        var idx = d.Write("index.md", "# Handbuch\n## Installation\n## Betrieb\n");
        var a = d.Write("kapitel/netzwerk.md", "# Netzwerk\n## Installation der Treiber\n");
        var items = QuickIndex.Build([idx, a], new MarkdownEngine());
        Assert.Equal(2, items.Count(i => i.Kind == QuickKind.Document));
        Assert.Contains(items, i => i.Kind == QuickKind.Heading && i.Title == "Betrieb" && i.Fragment == "betrieb");

        var r = QuickIndex.Filter(items, "install");
        Assert.Equal("Installation", r[0].Title);              // Wortanfang/Anfang vor Treffer mitten im Text
        Assert.Contains(r, i => i.Title == "Installation der Treiber");
        Assert.Empty(QuickIndex.Filter(items, "install xyz"));  // alle Suchwörter müssen passen
        Assert.Equal("Netzwerk", QuickIndex.Filter(items, "netz")[0].Title);
        Assert.All(QuickIndex.Filter(items, ""), i => Assert.Equal(QuickKind.Document, i.Kind));
    }
}

public class UpdateCheckTests
{
    [Theory]
    [InlineData("v1.7.0", "1.6.0.0", true)]
    [InlineData("v1.6.1", "1.6.0.0", true)]
    [InlineData("v2.0.0", "1.9.9.0", true)]
    [InlineData("v1.6.0", "1.6.0.0", false)]
    [InlineData("v1.5.9", "1.6.0.0", false)]
    [InlineData("v1.10.0", "1.9.0.0", true)]
    [InlineData("1.7", "1.6.0.0", true)]
    [InlineData("v1.7.0-beta", "1.6.0.0", true)]
    [InlineData("kaputt", "1.6.0.0", false)]
    [InlineData("", "1.6.0.0", false)]
    public void Compares_release_tags_with_the_running_version(string tag, string current, bool newer) =>
        Assert.Equal(newer, UpdateCheck.IsNewer(tag, Version.Parse(current)));

    [Fact]
    public async Task Reads_tag_and_page_from_the_release_json()
    {
        var path = Path.Combine(Path.GetTempPath(), "mdv-rel-" + Guid.NewGuid().ToString("N") + ".json");
        await File.WriteAllTextAsync(path, "{\"tag_name\":\"v9.9.9\",\"html_url\":\"https://example.org/r\"}");
        try
        {
            // Ein kleiner lokaler Server liefert die JSON-Antwort (kein Internetzugriff im Test).
            using var listener = new System.Net.HttpListener();
            var prefix = $"http://127.0.0.1:{Random.Shared.Next(20000, 60000)}/";
            listener.Prefixes.Add(prefix);
            listener.Start();
            var serve = Task.Run(async () =>
            {
                var ctx = await listener.GetContextAsync();
                var bytes = await File.ReadAllBytesAsync(path);
                ctx.Response.ContentType = "application/json";
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.Close();
            });
            var r = await UpdateCheck.FetchLatestAsync(prefix);
            await serve;
            Assert.Equal("v9.9.9", r!.Tag);
            Assert.Equal("https://example.org/r", r.Url);
        }
        finally { File.Delete(path); }
    }
}

public class FolderIndexTests
{
    [Fact]
    public void Lists_all_markdown_files_in_reading_order_and_links_resolve()
    {
        using var d = new TestDir();
        var readme = d.Write("README.md", "# Projekt\ntext");
        var b = d.Write("b-datei.md", "# Zweite [Datei] (mit) Zeichen");
        var sub = d.Write("Kapitel Eins/ärger & mehr.md", "# Ärger");
        d.Write("Kapitel Eins/tief/x.markdown", "# X");
        d.Write(".versteckt/nope.md", "# nein");
        d.Write("node_modules/lib/readme.md", "# nein");
        d.Write("bild.png", "x");
        var engine = new MarkdownEngine();

        var md = FolderIndex.BuildMarkdown(d.Root, engine);
        Assert.StartsWith("# Ordner: ", md);
        Assert.Contains("4 Markdown-Dateien", md);
        Assert.DoesNotContain("nope.md", md);
        Assert.DoesNotContain("node_modules", md);
        Assert.True(md.IndexOf("README.md") < md.IndexOf("b-datei.md"));   // index/README zuerst

        // Die erzeugte Seite verlinkt jede Datei genau einmal – auch mit Leerzeichen, Klammern und Umlauten im Pfad
        var file = FolderIndex.Write(d.Root, engine);
        Assert.True(FolderIndex.IsIndexFile(file));
        var linked = engine.GetLinkedMarkdownFiles(file);
        Assert.Equivalent(new[] { readme, b, sub, Path.Combine(d.Root, "Kapitel Eins", "tief", "x.markdown") }.Select(Path.GetFullPath).ToArray(), linked.ToArray());
        var tree = DocumentTree.Flatten(DocumentTree.Build(file, engine));
        Assert.Equal(5, tree.Count);   // Übersicht + 4 Dateien
    }

    [Fact]
    public void Empty_folder_says_so()
    {
        using var d = new TestDir();
        var md = FolderIndex.BuildMarkdown(d.Root, new MarkdownEngine());
        Assert.Contains("Keine Markdown-Dateien gefunden", md);
    }
}
