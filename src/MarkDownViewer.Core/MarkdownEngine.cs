using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.Yaml;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace MarkDownViewer.Core;

public sealed record RenderOptions(
    ViewMode Mode,
    string Theme,
    double ScrollY,
    string AssetBase,
    string Nonce,
    Func<string, string> FileUrl,
    string? From = null,
    bool Wide = false,
    ViewSettings? View = null);

/// <summary>Anzeigeoptionen, die die App dem Server mitgibt (Kästchen abhaken, Rand-Gliederung, Schrift, eigenes Stylesheet, Textmarker).</summary>
public sealed class ViewSettings
{
    public bool EditCheckboxes { get; set; } = true;
    public bool Rail { get; set; }
    public string? FontFamily { get; set; }
    /// <summary>0 = Standard (16 px)</summary>
    public int FontSize { get; set; }
    public string? UserCssPath { get; set; }
    public HighlightStore Highlights { get; set; } = new();
    public PdfMarkStore PdfMarks { get; set; } = new();
}

public sealed record LinkRef(int Line, string Text, string Url, bool IsImage);

public sealed record OutlineItem(int Level, string Text, string Id);

public sealed record DocumentInfo(string Title, IReadOnlyList<OutlineItem> Outline);

public sealed partial class MarkdownEngine
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UseAdvancedExtensions()
        .UseYamlFrontMatter()
        .UseAlertBlocks()
        .UseEmojiAndSmiley()
        .Build();

    // ---------- Analyse ----------

    /// <summary>Option „Bilder im Baum und in Ordner-Übersichten“ (Standard aus).</summary>
    public bool ImagesInTree { get; set; }

    /// <summary>Alle existierenden Bilddateien, auf die das Markdown-Dokument per Link (nicht eingebettet) verweist.</summary>
    public IReadOnlyList<string> GetLinkedImageFiles(string path)
    {
        var result = new List<string>();
        if (LinkResolver.IsPdf(path) || LinkResolver.IsImage(path)) return result;
        var seen = new HashSet<string>(LinkResolver.PathComparer);
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            foreach (var link in Parse(path).Descendants<LinkInline>().Where(l => !l.IsImage))
            {
                var r = LinkResolver.Resolve(link.Url, dir);
                if (r.Kind == LinkKind.LocalFile && r.Path is not null && LinkResolver.IsImage(r.Path) && File.Exists(r.Path) && seen.Add(r.Path))
                    result.Add(r.Path);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    public DocumentInfo Analyze(string path)
    {
        if (LinkResolver.IsImage(path)) return new DocumentInfo(Path.GetFileName(path), []);
        if (LinkResolver.IsPdf(path)) return new DocumentInfo(PdfText.Title(path), []);
        var doc = Parse(path);
        var outline = new List<OutlineItem>();
        foreach (var h in doc.Descendants<HeadingBlock>())
            outline.Add(new OutlineItem(h.Level, PlainText(h.Inline), h.GetAttributes().Id ?? ""));
        var title = outline.FirstOrDefault(o => o.Level == 1)?.Text;
        return new DocumentInfo(string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(path) : title, outline);
    }

    /// <summary>Alle Links und Bilder eines Dokuments mit Zeilennummer (1-basiert), Linktext und Ziel.</summary>
    public IReadOnlyList<LinkRef> GetLinkRefs(string path)
    {
        var list = new List<LinkRef>();
        foreach (var l in Parse(path).Descendants<LinkInline>())
            if (!string.IsNullOrWhiteSpace(l.Url))
                list.Add(new LinkRef(Math.Max(0, l.Line) + 1, PlainText(l), l.Url!, l.IsImage));
        return list;
    }

    public string GetTitle(string path)
    {
        if (LinkResolver.IsImage(path)) return Path.GetFileName(path);
        if (LinkResolver.IsPdf(path)) return PdfText.Title(path);
        try { return Analyze(path).Title; }
        catch { return Path.GetFileNameWithoutExtension(path); }
    }

    /// <summary>Alle existierenden PDF-Dateien, auf die das Markdown-Dokument verlinkt (Reihenfolge, ohne Duplikate).</summary>
    public IReadOnlyList<string> GetLinkedPdfFiles(string path)
    {
        var result = new List<string>();
        if (LinkResolver.IsPdf(path) || LinkResolver.IsImage(path)) return result;
        var seen = new HashSet<string>(LinkResolver.PathComparer);
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            foreach (var link in Parse(path).Descendants<LinkInline>().Where(l => !l.IsImage))
            {
                var r = LinkResolver.Resolve(link.Url, dir);
                if (r.Kind == LinkKind.LocalFile && r.Path is not null && LinkResolver.IsPdf(r.Path) && File.Exists(r.Path) && seen.Add(r.Path))
                    result.Add(r.Path);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    /// <summary>Alle existierenden Markdown-Dateien, auf die das Dokument verlinkt (Reihenfolge, ohne Duplikate).</summary>
    public IReadOnlyList<string> GetLinkedMarkdownFiles(string path)
    {
        var result = new List<string>();
        if (LinkResolver.IsPdf(path) || LinkResolver.IsImage(path)) return result;
        var seen = new HashSet<string>(LinkResolver.PathComparer) { Path.GetFullPath(path) };
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            foreach (var link in Parse(path).Descendants<LinkInline>().Where(l => !l.IsImage))
            {
                var r = LinkResolver.Resolve(link.Url, dir);
                if (r.Kind == LinkKind.Markdown && r.Path is not null && File.Exists(r.Path) && seen.Add(r.Path))
                    result.Add(r.Path);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    // ---------- Rendering ----------

    public string RenderPage(string path, RenderOptions o)
    {
        path = Path.GetFullPath(path);
        // Druckansichten sind immer hell (weißer Grund, keine schwarzen Seiten), unabhängig vom gewählten Theme
        if (o.Mode is ViewMode.PrintSingle or ViewMode.PrintTree) o = o with { Theme = "light" };
        string body, title;
        if (o.Mode == ViewMode.PrintTree)
        {
            var root = DocumentTree.Build(path, this);
            var docs = DocumentTree.Flatten(root);
            body = RenderTree(docs, o);
            title = root.Title;
        }
        else if (o.Mode == ViewMode.Graph)
        {
            body = RenderGraph(path, o);
            title = "Dokumentgraph – " + GetTitle(path);
        }
        else
        {
            body = RenderBody(path, o, prefix: "", included: null);
            if (o.Mode == ViewMode.Normal) body += ChapterNav(path, o);
            title = GetTitle(path);
        }
        return Template(body, title, o, path);
    }

    /// <summary>Dokumentgraph: alle Dokumente des Baums ab dieser Datei als Knoten, ihre Links als Kanten (gezeichnet von app.js).</summary>
    private string RenderGraph(string path, RenderOptions o)
    {
        var docs = DocumentTree.Flatten(DocumentTree.Build(path, this));
        var index = new Dictionary<string, int>(LinkResolver.PathComparer);
        for (var i = 0; i < docs.Count; i++) index[docs[i].Path] = i;
        var edges = new List<int[]>();
        for (var i = 0; i < docs.Count; i++)
            foreach (var l in GetLinkedMarkdownFiles(docs[i].Path))
                if (index.TryGetValue(l, out var j)) edges.Add([i, j]);
        var data = System.Text.Json.JsonSerializer.Serialize(new
        {
            nodes = docs.Select((d, i) => new { id = i, title = d.Title, depth = d.Depth, url = o.FileUrl(d.Path), current = i == 0 }),
            edges
        });
        return $"<h1>Dokumentgraph</h1><p class=\"print-meta\">{docs.Count} Dokumente, {edges.Count} Links. Ein Klick auf einen Knoten öffnet das Dokument, mit dem Mausrad lässt sich zoomen, mit gedrückter Maustaste verschieben.</p>"
             + $"<div id=\"graph-root\" data-graph=\"{Enc(data)}\"></div>";
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long Ticks, string Text)> PreviewCache = new();

    /// <summary>Kurzvorschau eines Dokuments: Titel und erster Absatz (für die Karte beim Überfahren eines Links).</summary>
    public string GetPreview(string path)
    {
        try
        {
            var ticks = File.GetLastWriteTimeUtc(path).Ticks;
            if (PreviewCache.TryGetValue(path, out var c) && c.Ticks == ticks) return c.Text;
            var doc = Parse(path);
            var title = GetTitle(path);
            var para = doc.Descendants<ParagraphBlock>().Select(p => PlainText(p.Inline).Trim()).FirstOrDefault(t => t.Length > 0) ?? "";
            if (para.Length > 220) para = para[..220].TrimEnd() + " …";
            var text = para.Length > 0 ? title + "\n" + para : title;
            if (PreviewCache.Count > 2000) PreviewCache.Clear();
            PreviewCache[path] = (ticks, text);
            return text;
        }
        catch { return ""; }
    }

    /// <summary>Fußleiste „Vorheriges / Übergeordnet / Nächstes Kapitel“ anhand der Link-Reihenfolge im Dokument, von dem aus geöffnet wurde.</summary>
    private string ChapterNav(string path, RenderOptions o)
    {
        if (string.IsNullOrEmpty(o.From) || !File.Exists(o.From)) return "";
        var sibs = GetLinkedMarkdownFiles(o.From);
        var idx = -1;
        for (var i = 0; i < sibs.Count; i++)
            if (LinkResolver.PathComparer.Equals(sibs[i], path)) { idx = i; break; }
        if (idx < 0) return "";
        string Link(string cls, string label, string target) =>
            $"<a class=\"{cls}\" href=\"{Enc(o.FileUrl(target))}\"><small>{label}</small><span>{Enc(GetTitle(target))}</span></a>";
        var sb = new StringBuilder("<nav class=\"chapter-nav\">");
        sb.Append(idx > 0 ? Link("prev", "← Vorheriges Kapitel", sibs[idx - 1]) : "<span></span>");
        sb.Append(Link("up", "↑ Übergeordnet", Path.GetFullPath(o.From)));
        sb.Append(idx < sibs.Count - 1 ? Link("next", "Nächstes Kapitel →", sibs[idx + 1]) : "<span></span>");
        return sb.Append("</nav>").ToString();
    }

    private string RenderTree(IReadOnlyList<DocNode> docs, RenderOptions o)
    {
        var index = new Dictionary<string, int>(LinkResolver.PathComparer);
        for (var i = 0; i < docs.Count; i++) index[docs[i].Path] = i;
        var rootDir = Path.GetDirectoryName(docs[0].Path)!;

        var sb = new StringBuilder();
        sb.Append("<header class=\"print-cover\"><h1>").Append(Enc(docs[0].Title)).Append("</h1>")
          .Append("<p class=\"print-meta\">").Append(docs.Count).Append(docs.Count == 1 ? " Dokument" : " Dokumente")
          .Append(" · ").Append(DateTime.Now.ToString("d", CultureInfo.GetCultureInfo("de-DE"))).Append("</p><nav class=\"print-toc\"><ol>");
        for (var i = 0; i < docs.Count; i++)
            sb.Append("<li style=\"margin-left:").Append(docs[i].Depth * 1.2).Append("em\"><a href=\"#d").Append(i).Append("\">")
              .Append(Enc(docs[i].Title)).Append("</a></li>");
        sb.Append("</ol></nav></header>");

        for (var i = 0; i < docs.Count; i++)
        {
            string rel;
            try { rel = Path.GetRelativePath(rootDir, docs[i].Path).Replace('\\', '/'); } catch { rel = docs[i].Path; }
            sb.Append("<section class=\"doc-section\" id=\"d").Append(i).Append("\"><div class=\"doc-path\">")
              .Append(Enc(rel)).Append("</div>")
              .Append(RenderBody(docs[i].Path, o, $"d{i}-", index))
              .Append("</section>");
        }
        return sb.ToString();
    }

    private string RenderBody(string path, RenderOptions o, string prefix, Dictionary<string, int>? included)
    {
        var doc = Parse(path);
        var dir = Path.GetDirectoryName(path)!;

        if (prefix.Length > 0)
            foreach (var h in doc.Descendants<HeadingBlock>())
            {
                var attrs = h.GetAttributes();
                if (!string.IsNullOrEmpty(attrs.Id)) attrs.Id = prefix + attrs.Id;
            }

        // Bilder mit file:-Adresse (z. B. die Vorschaubilder der Ordner-Übersicht) laufen über den lokalen Server
        foreach (var img in doc.Descendants<LinkInline>().Where(l => l.IsImage && (l.Url ?? "").StartsWith("file:", StringComparison.OrdinalIgnoreCase)))
        {
            var r = LinkResolver.Resolve(img.Url, dir);
            if (r.Kind == LinkKind.LocalFile && r.Path is not null && File.Exists(r.Path)) img.Url = o.FileUrl(r.Path);
        }

        var previews = 0;
        foreach (var link in doc.Descendants<LinkInline>().Where(l => !l.IsImage))
        {
            var r = LinkResolver.Resolve(link.Url, dir);
            var attrs = link.GetAttributes();
            switch (r.Kind)
            {
                case LinkKind.Anchor:
                    if (prefix.Length > 0 && r.Fragment is not null) link.Url = "#" + prefix + Uri.EscapeDataString(r.Fragment);
                    break;
                case LinkKind.External:
                    attrs.AddProperty("data-target", link.Url ?? "");
                    break;
                default:
                    if (r.Path is null) break;
                    if (!File.Exists(r.Path) && !Directory.Exists(r.Path))
                    {
                        attrs.AddClass("broken-link");
                        attrs.AddProperty("title", "Datei nicht gefunden");
                        attrs.AddProperty("data-target", "nicht gefunden: " + link.Url);
                    }
                    else if (included is not null && r.Kind == LinkKind.Markdown && included.TryGetValue(r.Path, out var idx))
                    {
                        link.Url = $"#d{idx}" + (r.Fragment is null ? "" : "-" + Uri.EscapeDataString(r.Fragment));
                        attrs.AddProperty("data-target", $"→ Abschnitt {idx + 1}");
                    }
                    else
                    {
                        var rel = Path.GetRelativePath(dir, r.Path).Replace('\\', '/');
                        attrs.AddProperty("data-target", rel);
                        if (r.Kind == LinkKind.Markdown && included is null && previews++ < 40 && GetPreview(r.Path) is { Length: > 0 } pv)
                            attrs.AddProperty("data-preview", pv);
                        // Ordner-Link → konkrete README/index-Datei, damit die Navigation sie als Markdown erkennt
                        if (r.Kind == LinkKind.Markdown && !LinkResolver.IsMarkdown((link.Url ?? "").Split('#', '?')[0]))
                            link.Url = string.Join('/', rel.Split('/').Select(Uri.EscapeDataString)) + (r.Fragment is null ? "" : "#" + Uri.EscapeDataString(r.Fragment));
                        if (included is not null || IsRootRelative(link.Url) || (link.Url ?? "").StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                            link.Url = o.FileUrl(r.Path) + (r.Fragment is null ? "" : "#" + Uri.EscapeDataString(r.Fragment));
                    }
                    break;
            }
        }

        using var sw = new StringWriter();
        var renderer = new HtmlRenderer(sw);
        Pipeline.Setup(renderer);
        renderer.Render(doc);
        var html = FrontMatterHtml(doc) + sw.ToString();

        // Kästchen kennen ihre Quellzeile, damit sie abgehakt und in die Datei zurückgeschrieben werden können
        if (included is null)
        {
            var tasks = doc.Descendants<Markdig.Extensions.TaskLists.TaskList>().ToList();
            if (tasks.Count > 0 && TaskInputRegex().Matches(html).Count == tasks.Count)
            {
                var n = 0;
                html = TaskInputRegex().Replace(html, _ => $"<input data-line=\"{tasks[n++].Line + 1}\" disabled=\"disabled\" type=\"checkbox\"");
            }
        }

        html = SrcRegex().Replace(html, m =>
        {
            var src = WebUtility.HtmlDecode(m.Groups[1].Value);
            if (included is null && !IsRootRelative(src)) return m.Value; // relative Pfade löst der Browser selbst auf
            var r = LinkResolver.Resolve(src, dir);
            return r.Path is not null && r.Kind != LinkKind.External ? $"src=\"{o.FileUrl(r.Path)}\"" : m.Value;
        });
        return html;
    }

    /// <summary>YAML-Kopfblock als aufklappbare Metadaten-Tabelle (wie auf GitHub, nur eingeklappt).</summary>
    private static string FrontMatterHtml(MarkdownDocument doc)
    {
        if (doc.FirstOrDefault() is not YamlFrontMatterBlock fm) return "";
        var rows = new List<(string Key, string Value)>();
        foreach (var line in fm.Lines.Lines.Take(fm.Lines.Count).Select(l => l.Slice.ToString()))
        {
            var m = FrontMatterLineRegex().Match(line);
            if (m.Success) rows.Add((m.Groups[1].Value, m.Groups[2].Value.Trim().Trim('"', '\'')));
            else if (rows.Count > 0 && line.Trim().Length > 0)
                rows[^1] = (rows[^1].Key, (rows[^1].Value + " " + line.Trim().TrimStart('-', ' ')).Trim());
        }
        if (rows.Count == 0) return "";
        var sb = new StringBuilder("<details class=\"frontmatter\"><summary>Metadaten</summary><table>");
        foreach (var (k, v) in rows) sb.Append("<tr><th>").Append(Enc(k)).Append("</th><td>").Append(Enc(v)).Append("</td></tr>");
        return sb.Append("</table></details>").ToString();
    }

    [GeneratedRegex(@"<input disabled=""disabled"" type=""checkbox""")]
    private static partial Regex TaskInputRegex();

    [GeneratedRegex(@"^([A-Za-z0-9_\- ]+):\s*(.*)$")]
    private static partial Regex FrontMatterLineRegex();

    private static MarkdownDocument Parse(string path) => Markdown.Parse(WikiLinks.Rewrite(File.ReadAllText(path), Path.GetDirectoryName(Path.GetFullPath(path))!), Pipeline);

    private static string Template(string body, string title, RenderOptions o, string? path = null)
    {
        var mode = o.Mode switch { ViewMode.PrintSingle => "print-single", ViewMode.PrintTree => "print-tree", _ => "normal" };
        var normal = o.Mode == ViewMode.Normal;
        var v = normal ? o.View : null;
        var htmlStyle = new StringBuilder();
        if (v is { FontSize: > 0 }) htmlStyle.Append("--font-size:").Append(Math.Clamp(v.FontSize, 10, 32)).Append("px;");
        if (v?.FontFamily is { Length: > 0 } ff && FontFamilyRegex().IsMatch(ff)) htmlStyle.Append("--font-body:").Append(ff).Append(';');
        var userCss = new StringBuilder();
        if (v?.UserCssPath is { } uc && File.Exists(uc)) userCss.Append($"<link rel=\"stylesheet\" href=\"{Enc(o.FileUrl(uc))}\">");
        if (normal && path is not null && Path.Combine(Path.GetDirectoryName(path)!, "viewer.css") is var fc && File.Exists(fc))
            userCss.Append($"<link rel=\"stylesheet\" href=\"{Enc(o.FileUrl(fc))}\">");
        var bodyAttrs = new StringBuilder();
        if (normal && v is not null && path is not null)
        {
            if (v.EditCheckboxes && !new FileInfo(path).IsReadOnly) bodyAttrs.Append(" data-edit=\"1\"");
            bodyAttrs.Append(" data-mtime=\"").Append(File.GetLastWriteTimeUtc(path).Ticks).Append('"');
            if (v.Rail) bodyAttrs.Append(" data-rail=\"1\"");
            bodyAttrs.Append(" data-hl=\"").Append(Enc(v.Highlights.LoadJson(path))).Append('"');
        }
        var hljs = o.Theme == "dark" ? "dark" : "light";
        string Script(string f) => $"<script nonce=\"{o.Nonce}\" src=\"{o.AssetBase}{f}\"></script>";
        return $$"""
            <!doctype html>
            <html lang="de" data-theme="{{o.Theme}}" style="{{htmlStyle}}--doc-title:{{CssString(title)}};--print-date:{{CssString(DateTime.Now.ToString("d", CultureInfo.GetCultureInfo("de-DE")))}}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{Enc(title)}}</title>
            <link rel="stylesheet" href="{{o.AssetBase}}app.css">
            <link rel="stylesheet" href="{{o.AssetBase}}katex.min.css">
            <link rel="stylesheet" href="{{o.AssetBase}}hljs-{{hljs}}.css">
            {{userCss}}
            </head>
            <body data-mode="{{mode}}"{{(o.Wide ? " data-wide=\"1\"" : "")}}{{bodyAttrs}} data-y="{{o.ScrollY.ToString("0", CultureInfo.InvariantCulture)}}">
            <main class="markdown-body">
            {{body}}
            </main>
            {{Script("highlight.min.js")}}
            {{Script("katex.min.js")}}
            {{Script("auto-render.min.js")}}
            {{Script("mermaid.min.js")}}
            {{Script("app.js")}}
            {{Script("extras.js")}}
            </body>
            </html>
            """;
    }

    public static string ContentSecurityPolicy(string nonce) =>
        $"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: http: https:; font-src 'self'; media-src 'self' http: https:; " +
        "connect-src 'none'; frame-src 'none'; object-src 'none'; form-action 'none'; base-uri 'none'";

    private static bool IsRootRelative(string? url) =>
        url is { Length: > 0 } && (url[0] == '/' || url[0] == '\\') && !url.StartsWith("//");

    private static string CssString(string s) =>
        "&quot;" + WebUtility.HtmlEncode(s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " "))+ "&quot;";

    private static string Enc(string s) => WebUtility.HtmlEncode(s);

    private static string PlainText(ContainerInline? inline)
    {
        if (inline is null) return "";
        var sb = new StringBuilder();
        foreach (var i in inline.Descendants())
        {
            if (i is LiteralInline l) sb.Append(l.Content.ToString());
            else if (i is CodeInline c) sb.Append(c.Content);
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"^[A-Za-z0-9 ,'\-]{1,120}$")]
    private static partial Regex FontFamilyRegex();

    [GeneratedRegex(@"src=""((?![A-Za-z][A-Za-z0-9+.\-]+:|//|#)[^""]*)""")]
    private static partial Regex SrcRegex();
}
