using System.Globalization;
using System.Net;

namespace MarkDownViewer.Core;

public sealed record PdfOptions(string Theme, double ScrollY, string AssetBase, string Nonce, Func<string, string> FileUrl, PdfMarkStore Marks);

/// <summary>Die Seite, die eine PDF mit pdf.js darstellt. Die PDF selbst kommt als <c>?raw=1</c> vom lokalen Server.</summary>
public static class PdfViewerPage
{
    public static string Render(string path, PdfOptions o)
    {
        var fi = new FileInfo(path);
        var title = PdfText.Title(path);
        var theme = o.Theme is "dark" or "sepia" ? o.Theme : "light";
        string E(string s) => WebUtility.HtmlEncode(s);
        return $$"""
            <!doctype html>
            <html lang="de" data-theme="{{theme}}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{E(title)}}</title>
            <link rel="stylesheet" href="{{o.AssetBase}}pdf_viewer.css">
            <link rel="stylesheet" href="{{o.AssetBase}}pdf-viewer.css">
            </head>
            <body id="pdfapp" data-src="{{E(o.FileUrl(path))}}?raw=1" data-base="{{E(o.AssetBase)}}" data-name="{{E(Path.GetFileName(path))}}" data-size="{{fi.Length}}" data-y="{{o.ScrollY.ToString("0", CultureInfo.InvariantCulture)}}" data-marks="{{E(o.Marks.LoadJson(path))}}">
            <noscript>JavaScript ist nötig.</noscript>
            <script type="module" nonce="{{o.Nonce}}" src="{{o.AssetBase}}pdf-viewer.js"></script>
            </body>
            </html>
            """;
    }

    public static string ContentSecurityPolicy(string nonce) =>
        $"default-src 'none'; script-src 'self' 'nonce-{nonce}' 'wasm-unsafe-eval'; worker-src 'self' blob:; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob:; font-src 'self' data: blob:; connect-src 'self' data: blob:; " +
        "frame-src 'none'; object-src 'none'; form-action 'none'; base-uri 'none'";
}
