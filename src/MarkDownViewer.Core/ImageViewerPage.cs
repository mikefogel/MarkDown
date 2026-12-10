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
        var siblings = Siblings(path);
        var idx = siblings.FindIndex(f => LinkResolver.PathComparer.Equals(f, Path.GetFullPath(path)));
        var prev = idx > 0 ? fileUrl(siblings[idx - 1]) + "?view=1" : "";
        var next = idx >= 0 && idx < siblings.Count - 1 ? fileUrl(siblings[idx + 1]) + "?view=1" : "";
        var pos = idx >= 0 && siblings.Count > 1 ? $"{idx + 1} / {siblings.Count}" : "";
        return $$"""
            <!doctype html>
            <html lang="de" data-theme="{{E(theme)}}">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{E(name)}}</title>
            <style>
              :root { --bg:#f3f4f6; --fg:#1f2328; --muted:#6b7280; --c1:#fff; --c2:#e5e7eb; --bar:#e9ebef; }
              :root[data-theme="dark"] { --bg:#181a1f; --fg:#e4e6ea; --muted:#9aa0aa; --c1:#2a2d33; --c2:#23262b; --bar:#22252b; }
              :root[data-theme="sepia"] { --bg:#e4d8bd; --fg:#3b3125; --muted:#7a6a53; --c1:#f6eedb; --c2:#e9dcc0; --bar:#efe5cc; }
              html, body { margin:0; height:100%; overflow:hidden; background:var(--bg); color:var(--fg); font:14px/1.4 system-ui,"Segoe UI",sans-serif; }
              body { display:flex; flex-direction:column; }
              #stage { flex:1; position:relative; overflow:hidden; cursor:grab; touch-action:none; user-select:none; }
              #stage.drag { cursor:grabbing; }
              #img { position:absolute; left:50%; top:50%; transform-origin:center; max-width:none; max-height:none;
                background:conic-gradient(var(--c1) 25%,var(--c2) 0 50%,var(--c1) 0 75%,var(--c2) 0) 0 0/16px 16px; box-shadow:0 1px 8px #0003; -webkit-user-drag:none; }
              #tools { position:absolute; right:10px; top:10px; z-index:2; display:flex; gap:2px; background:var(--bar); border:1px solid #0002; border-radius:7px; padding:2px; }
              #tools button { font:inherit; font-size:15px; line-height:1; min-width:30px; padding:5px 8px; border:1px solid transparent; border-radius:5px; background:transparent; color:var(--fg); cursor:pointer; }
              #tools button.on { background:var(--bg); border-color:#0003; }
              #stage.select { cursor:crosshair; }
              #frame { position:absolute; border:1.5px dashed var(--fg); background:#3b7a9922; pointer-events:none; display:none; }
              #info { flex:0 0 auto; padding:6px 12px; background:var(--bar); color:var(--muted); font-size:12.5px; text-align:center; overflow-wrap:anywhere; border-top:1px solid #0001; }
              #info b { color:var(--fg); }
            </style>
            </head>
            <body data-prev="{{E(prev)}}" data-next="{{E(next)}}">
            <div id="stage"><div id="tools"><button id="tHand" type="button" title="Hand-Werkzeug: Bild verschieben (h)">✋</button><button id="tSel" type="button" title="Auswahl-Werkzeug: Rahmen aufziehen und hineinzoomen (v)">↖</button></div><div id="frame"></div><img id="img" src="{{E(fileUrl(path))}}" alt="{{E(name)}}" draggable="false"></div>
            <div id="info"><b>{{E(name)}}</b> · <span id="dim"></span>{{E(sizeText)}}{{(pos.Length > 0 ? " · " + E(pos) : "")}} · <span id="zoom"></span></div>
            <script nonce="{{nonce}}">
            (() => {
              const stage = document.getElementById('stage'), img = document.getElementById('img');
              let s = 1, tx = 0, ty = 0, rot = 0, fit = true, w = 300, h = 150;
              const isSvg = /\.svg$/i.test(img.alt);
              const dims = () => rot % 180 ? [h, w] : [w, h];
              const fitScale = () => { const [rw, rh] = dims(); const k = Math.min(stage.clientWidth / rw, stage.clientHeight / rh) * 0.98; return isSvg ? k : Math.min(1, k); };
              const apply = () => {
                img.style.transform = `translate(${tx}px,${ty}px) rotate(${rot}deg) scale(${s})`;
                document.getElementById('zoom').textContent = Math.round(s * 100) + ' %' + (rot ? ' · ' + rot + '°' : '') + (fit ? ' (eingepasst)' : '');
              };
              const refit = () => { fit = true; s = fitScale(); tx = ty = 0; apply(); };
              const zoomAt = (f, px, py) => {
                const ns = Math.min(32, Math.max(0.02, s * f));
                const cx = stage.clientWidth / 2, cy = stage.clientHeight / 2;
                tx = px - cx - (px - cx - tx) * (ns / s); ty = py - cy - (py - cy - ty) * (ns / s);
                s = ns; fit = false; apply();
              };
              const toggle = () => { if (fit && Math.abs(s - 1) > 0.001) { fit = false; s = 1; tx = ty = 0; apply(); } else refit(); };
              const go = u => { if (u) location.href = u; };
              const ready = () => {
                w = img.naturalWidth || 300; h = img.naturalHeight || 150;
                img.style.width = w + 'px'; img.style.height = h + 'px'; img.style.marginLeft = (-w / 2) + 'px'; img.style.marginTop = (-h / 2) + 'px';
                if (img.naturalWidth) document.getElementById('dim').textContent = img.naturalWidth + ' × ' + img.naturalHeight + ' px · ';
                refit(); window.__ready = true;
              };
              img.complete && img.naturalWidth ? ready() : (img.onload = ready, img.onerror = () => { document.getElementById('info').textContent = 'Das Bild konnte nicht geladen werden.'; window.__ready = true; });
              window.addEventListener('resize', () => { if (fit) refit(); });
              stage.addEventListener('wheel', e => { e.preventDefault(); const r = stage.getBoundingClientRect(); zoomAt(Math.pow(1.0015, -e.deltaY * (e.deltaMode === 1 ? 33 : 1)), e.clientX - r.left, e.clientY - r.top); }, { passive: false });
              let tool = 'hand', drag = null, frame = null;
              const frameEl = document.getElementById('frame'), tHand = document.getElementById('tHand'), tSel = document.getElementById('tSel');
              const setTool = t => { tool = t; window.__tool = t; stage.classList.toggle('select', t === 'select'); tHand.classList.toggle('on', t === 'hand'); tSel.classList.toggle('on', t === 'select'); };
              tHand.addEventListener('click', () => setTool('hand')); tSel.addEventListener('click', () => setTool('select'));
              tHand.addEventListener('pointerdown', e => e.stopPropagation()); tSel.addEventListener('pointerdown', e => e.stopPropagation());
              setTool('hand');
              const hideFrame = () => { frame = null; frameEl.style.display = 'none'; };
              const rectOf = f => { const x = Math.min(f.x0, f.x1), y = Math.min(f.y0, f.y1); return { x, y, w: Math.abs(f.x1 - f.x0), h: Math.abs(f.y1 - f.y0) }; };
              stage.addEventListener('pointerdown', e => {
                if (e.button !== 0) return;
                stage.setPointerCapture(e.pointerId);
                const r = stage.getBoundingClientRect();
                if (tool === 'select') { frame = { x0: e.clientX - r.left, y0: e.clientY - r.top, x1: e.clientX - r.left, y1: e.clientY - r.top }; return; }
                drag = { x: e.clientX, y: e.clientY, tx, ty }; stage.classList.add('drag');
              });
              stage.addEventListener('pointermove', e => {
                if (frame) {
                  const r = stage.getBoundingClientRect(); frame.x1 = e.clientX - r.left; frame.y1 = e.clientY - r.top;
                  const q = rectOf(frame); Object.assign(frameEl.style, { display: 'block', left: q.x + 'px', top: q.y + 'px', width: q.w + 'px', height: q.h + 'px' });
                  return;
                }
                if (!drag) return; tx = drag.tx + e.clientX - drag.x; ty = drag.ty + e.clientY - drag.y; fit = false; apply();
              });
              const zoomToFrame = () => {
                const q = rectOf(frame); hideFrame();
                if (q.w < 5 || q.h < 5) return;
                const ns = Math.min(32, Math.max(0.02, s * Math.min(stage.clientWidth / q.w, stage.clientHeight / q.h)));
                const cx = stage.clientWidth / 2, cy = stage.clientHeight / 2, k = ns / s;
                // Der Rahmenmittelpunkt soll nach dem Zoomen in der Fenstermitte liegen
                const fx = q.x + q.w / 2, fy = q.y + q.h / 2;
                tx = -(fx - cx - tx) * k; ty = -(fy - cy - ty) * k;
                s = ns; fit = false; apply();
              };
              const end = () => { if (frame) zoomToFrame(); drag = null; stage.classList.remove('drag'); };
              stage.addEventListener('pointerup', end); stage.addEventListener('pointercancel', () => { hideFrame(); end(); });
              stage.addEventListener('dblclick', toggle);
              document.addEventListener('keydown', e => {
                if (e.ctrlKey || e.altKey || e.metaKey) return;
                const c = stage.getBoundingClientRect(), cx = c.width / 2, cy = c.height / 2;
                switch (e.key) {
                  case 'ArrowLeft': case 'PageUp': go(document.body.dataset.prev); break;
                  case 'ArrowRight': case 'PageDown': go(document.body.dataset.next); break;
                  case 'h': setTool('hand'); break;
                  case 'v': setTool('select'); break;
                  case 'Escape': hideFrame(); break;
                  case '0': toggle(); break;
                  case '+': case '=': zoomAt(1.25, cx, cy); break;
                  case '-': zoomAt(0.8, cx, cy); break;
                  case 'r': rot = (rot + 90) % 360; if (fit) refit(); else apply(); break;
                  case 'R': rot = (rot + 270) % 360; if (fit) refit(); else apply(); break;
                  default: return;
                }
                e.preventDefault();
              });
            })();
            </script>
            </body>
            </html>
            """;
    }

    /// <summary>Bilder desselben Ordners, alphabetisch (ohne Groß-/Kleinschreibung).</summary>
    public static List<string> Siblings(string path)
    {
        try
        {
            return Directory.EnumerateFiles(Path.GetDirectoryName(Path.GetFullPath(path))!).Where(LinkResolver.IsImage)
                .Select(Path.GetFullPath).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    public static string ContentSecurityPolicy(string nonce) =>
        $"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'unsafe-inline'; img-src 'self'; " +
        "frame-src 'none'; object-src 'none'; form-action 'none'; base-uri 'none'";
}
