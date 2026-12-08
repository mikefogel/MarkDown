using System.Net;

namespace MarkDownViewer.Core;

/// <summary>Die Seite, die eine verlinkte Bilddatei darstellt. Das Bild kommt als <c>?raw=1</c> und wird nur per &lt;img&gt; geladen (SVG läuft so ohne Skripte).</summary>
public static class ImageViewerPage
{
    public static string Render(string path, string theme, string nonce, Func<string, string> fileUrl)
    {
        string E(string s) => WebUtility.HtmlEncode(s);
        var name = Path.GetFileName(path);
        var size = new FileInfo(path).Length;
        var sizeText = size < 1024 ? size + " Bytes" : size < 1024 * 1024 ? (size / 1024.0).ToString("0.#") + " KB" : (size / 1048576.0).ToString("0.##") + " MB";
        return $$"""
            <!doctype html>
            <html lang="de" data-theme="{{E(theme)}}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{E(name)}}</title>
            <style>
              :root { --bg:#f3f4f6; --fg:#1f2328; --muted:#6b7280; --c1:#fff; --c2:#e5e7eb; }
              :root[data-theme="dark"] { --bg:#181a1f; --fg:#e4e6ea; --muted:#9aa0aa; --c1:#2a2d33; --c2:#23262b; }
              :root[data-theme="sepia"] { --bg:#e4d8bd; --fg:#3b3125; --muted:#7a6a53; --c1:#f6eedb; --c2:#e9dcc0; }
              html, body { margin:0; min-height:100%; background:var(--bg); color:var(--fg); font:14px/1.4 system-ui,"Segoe UI",sans-serif; }
              body { display:flex; flex-direction:column; align-items:center; padding:16px; box-sizing:border-box; min-height:100vh; }
              #wrap { flex:1; display:flex; align-items:center; justify-content:center; width:100%; min-height:0; }
              img { background:conic-gradient(var(--c1) 25%,var(--c2) 0 50%,var(--c1) 0 75%,var(--c2) 0) 0 0/16px 16px; box-shadow:0 1px 8px #0003; cursor:zoom-in; max-width:100%; max-height:calc(100vh - 70px); object-fit:contain; }
              body.full #wrap { display:block; overflow:auto; }
              body.full img { max-width:none; max-height:none; cursor:zoom-out; }
              #info { margin-top:10px; color:var(--muted); font-size:12.5px; text-align:center; overflow-wrap:anywhere; }
            </style>
            </head>
            <body>
            <div id="wrap"><img id="img" src="{{E(fileUrl(path))}}?raw=1" alt="{{E(name)}}"></div>
            <div id="info"><b>{{E(name)}}</b> · <span id="dim"></span>{{E(sizeText)}} · Klick: Originalgröße / eingepasst</div>
            <script nonce="{{nonce}}">
              const img = document.getElementById('img');
              const show = () => { if (img.naturalWidth) document.getElementById('dim').textContent = img.naturalWidth + ' × ' + img.naturalHeight + ' px · '; window.__ready = true; };
              img.complete ? show() : (img.onload = show, img.onerror = () => { document.getElementById('info').textContent = 'Das Bild konnte nicht geladen werden.'; window.__ready = true; });
              img.addEventListener('click', () => document.body.classList.toggle('full'));
            </script>
            </body>
            </html>
            """;
    }

    public static string ContentSecurityPolicy(string nonce) =>
        $"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'unsafe-inline'; img-src 'self'; " +
        "frame-src 'none'; object-src 'none'; form-action 'none'; base-uri 'none'";
}
