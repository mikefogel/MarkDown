using System.Text;
using MarkDownViewer.Core;

namespace MarkDownViewer.Tests;

internal static class Tmp
{
    public static string Dir()
    {
        var d = Path.Combine(Path.GetTempPath(), "mdv-test-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(d);
        return d;
    }
    public static string File(string dir, string name, string content)
    {
        var p = Path.Combine(dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        System.IO.File.WriteAllText(p, content, new UTF8Encoding(false));
        return p;
    }
}

public class TaskItemTests
{
    [Fact]
    public void Scan_finds_tasks_and_ignores_code_blocks()
    {
        var f = Tmp.File(Tmp.Dir(), "a.md", "# T\n- [ ] eins\n- [x] zwei\n```\n- [ ] kein Kästchen\n```\n1. [X] drei\n");
        var items = TaskItems.Scan(f);
        Assert.Equal([2, 3, 7], items.Select(i => i.Line));
        Assert.Equal([false, true, true], items.Select(i => i.Checked));
    }

    [Fact]
    public void Toggle_changes_only_the_bracket_char_and_keeps_crlf_and_bom()
    {
        var d = Tmp.Dir();
        var f = Path.Combine(d, "a.md");
        var original = "﻿# Titel äöü\r\n- [ ] eins\r\n- [x] zwei\r\nEnde";
        File.WriteAllBytes(f, new UTF8Encoding(false).GetBytes(original));
        Assert.Equal(ToggleResult.Changed, TaskItems.Toggle(f, 2, true));
        Assert.Equal(ToggleResult.Changed, TaskItems.Toggle(f, 3, false));
        Assert.Equal("﻿# Titel äöü\r\n- [x] eins\r\n- [ ] zwei\r\nEnde", new UTF8Encoding(false).GetString(File.ReadAllBytes(f)));
        Assert.Equal(ToggleResult.Unchanged, TaskItems.Toggle(f, 2, true));
        Assert.Empty(Directory.GetFiles(d, ".mdv-*"));
    }

    [Fact]
    public void Toggle_refuses_stale_line_changed_file_and_readonly()
    {
        var f = Tmp.File(Tmp.Dir(), "a.md", "text\n- [ ] eins\n");
        Assert.Equal(ToggleResult.Stale, TaskItems.Toggle(f, 1, true));
        Assert.Equal(ToggleResult.Stale, TaskItems.Toggle(f, 9, true));
        Assert.Equal(ToggleResult.Stale, TaskItems.Toggle(f, 2, true, expectedWriteTicks: 12345));
        File.SetAttributes(f, FileAttributes.ReadOnly);
        try { Assert.Equal(ToggleResult.ReadOnly, TaskItems.Toggle(f, 2, true)); }
        finally { File.SetAttributes(f, FileAttributes.Normal); }
        Assert.Equal(ToggleResult.Changed, TaskItems.Toggle(f, 2, true, File.GetLastWriteTimeUtc(f).Ticks));
    }

    [Fact]
    public void Rendered_checkboxes_know_their_source_line_and_are_editable()
    {
        var f = Tmp.File(Tmp.Dir(), "a.md", "# T\n\ntext\n\n- [ ] eins\n- [x] zwei\n");
        var view = new ViewSettings { Highlights = new HighlightStore(Tmp.Dir()) };
        var html = new MarkdownEngine().RenderPage(f, new RenderOptions(ViewMode.Normal, "light", 0, "/t/a/", "N", p => p, View: view));
        Assert.Contains("data-line=\"5\"", html);
        Assert.Contains("data-line=\"6\"", html);
        Assert.Contains("data-edit=\"1\"", html);
        view.EditCheckboxes = false;
        html = new MarkdownEngine().RenderPage(f, new RenderOptions(ViewMode.Normal, "light", 0, "/t/a/", "N", p => p, View: view));
        Assert.DoesNotContain("data-edit", html);
    }
}

public class HighlightStoreTests
{
    [Fact]
    public void Add_load_remove_roundtrip_per_document()
    {
        var store = new HighlightStore(Tmp.Dir());
        var doc = Path.Combine(Path.GetTempPath(), "x", "a.md");
        var other = Path.Combine(Path.GetTempPath(), "x", "b.md");
        store.Add(doc, new Highlight("1", "Zitat", "vor ", " nach", "yellow"));
        store.Add(doc, new Highlight("2", "Zwei", "", "", "green"));
        Assert.Equal(2, store.Load(doc).Count);
        Assert.Empty(store.Load(other));
        store.Remove(doc, "1");
        Assert.Equal(["2"], store.Load(doc).Select(h => h.Id));
        Assert.Contains("Zwei", store.LoadJson(doc));
        store.Remove(doc, "2");
        Assert.Empty(store.Load(doc));
    }
}

public class HistorySnapshotTests
{
    [Fact]
    public void Snapshot_and_jump_keep_back_and_forward_consistent()
    {
        var h = new NavigationHistory();
        foreach (var n in new[] { "a", "b", "c", "d" }) h.Navigate(new HistoryEntry(n));
        h.Back(); // aktuell c
        var (all, idx) = h.Snapshot();
        Assert.Equal(["a", "b", "c", "d"], all.Select(e => e.Path));
        Assert.Equal(2, idx);
        Assert.Equal("a", h.JumpTo(0)!.Path);
        Assert.False(h.CanGoBack);
        Assert.True(h.CanGoForward);
        Assert.Equal("b", h.Forward()!.Path);
        h.JumpTo(3);
        Assert.False(h.CanGoForward);
        Assert.Equal("c", h.Back()!.Path);
    }
}

public class ViewFeatureTests
{
    private static string Render(string file, ViewMode mode = ViewMode.Normal, string theme = "light", ViewSettings? view = null) =>
        new MarkdownEngine().RenderPage(file, new RenderOptions(mode, theme, 0, "/t/a/", "N", p => "http://h/" + Path.GetFileName(p), View: view));

    [Fact]
    public void Link_to_document_carries_a_preview()
    {
        var d = Tmp.Dir();
        Tmp.File(d, "ziel.md", "# Das Ziel\n\nErster Absatz des Ziels.\n");
        var f = Tmp.File(d, "a.md", "[weiter](ziel.md)\n");
        var html = Render(f);
        Assert.Contains("data-preview=\"Das Ziel", html);
        Assert.Contains("Erster Absatz des Ziels.", html);
    }

    [Fact]
    public void Graph_mode_lists_documents_and_links()
    {
        var d = Tmp.Dir();
        Tmp.File(d, "b.md", "# B\n[zurück](a.md)\n");
        var f = Tmp.File(d, "a.md", "# A\n[b](b.md)\n");
        var html = Render(f, ViewMode.Graph, "dark");
        Assert.Contains("id=\"graph-root\"", html);
        Assert.Contains("data-theme=\"dark\"", html);
        Assert.Contains("2 Dokumente, 2 Links", html);
    }

    [Fact]
    public void Sepia_theme_uses_light_code_style_and_font_options_are_sanitized()
    {
        var d = Tmp.Dir();
        var f = Tmp.File(d, "a.md", "# A\n");
        var html = Render(f, theme: "sepia", view: new ViewSettings { FontSize = 20, FontFamily = "Georgia, serif", Highlights = new HighlightStore(d) });
        Assert.Contains("data-theme=\"sepia\"", html);
        Assert.Contains("hljs-light.css", html);
        Assert.Contains("--font-size:20px", html);
        Assert.Contains("--font-body:Georgia, serif", html);
        html = Render(f, view: new ViewSettings { FontFamily = "x;}</style><script>", Highlights = new HighlightStore(d) });
        Assert.DoesNotContain("--font-body", html);
    }

    [Fact]
    public void Viewer_css_in_document_folder_is_linked_in_normal_view_only()
    {
        var d = Tmp.Dir();
        Tmp.File(d, "viewer.css", "body{}");
        var f = Tmp.File(d, "a.md", "# A\n");
        Assert.Contains("viewer.css", Render(f, view: new ViewSettings { Highlights = new HighlightStore(d) }));
        Assert.DoesNotContain("viewer.css", Render(f, ViewMode.PrintSingle));
    }

    [Fact]
    public void Orphans_are_documents_nobody_links_to()
    {
        var d = Tmp.Dir();
        Directory.CreateDirectory(Path.Combine(d, ".git"));
        Tmp.File(d, "index.md", "# I\n[a](a.md)\n");
        Tmp.File(d, "a.md", "# A\n");
        var lone = Tmp.File(d, "lone.md", "# Allein\n");
        BackLinks.ClearCache();
        var (_, orphans, _) = BackLinks.FindOrphans(Path.Combine(d, "a.md"), new MarkdownEngine());
        Assert.Equal([Path.GetFullPath(lone)], orphans.Select(o => o.Path));
    }
}
