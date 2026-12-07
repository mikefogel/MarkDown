(async function () {
  const theme = document.documentElement.dataset.theme;
  try {
    if (window.hljs)
      document.querySelectorAll('pre code').forEach(el => hljs.highlightElement(el));
    if (window.renderMathInElement)
      renderMathInElement(document.body, {
        delimiters: [
          { left: '\\[', right: '\\]', display: true },
          { left: '\\(', right: '\\)', display: false }
        ],
        throwOnError: false
      });
    if (window.mermaid && document.querySelector('.mermaid')) {
      mermaid.initialize({ startOnLoad: false, theme: theme === 'dark' ? 'dark' : 'default', securityLevel: 'strict', layout: 'dagre', flowchart: { curve: 'basis' } });
      await renderMermaid();
    }
  } catch (e) { console.error(e); }

  try { enhance(); } catch (e) { console.error(e); }

  const y = parseFloat(document.body.dataset.y || '0');
  const restore = () => {
    if (y > 0) window.scrollTo(0, y);
    else if (location.hash.length > 1) {
      let id = location.hash.slice(1);
      try { id = decodeURIComponent(id); } catch (_) {}
      const el = document.getElementById(id);
      if (el) el.scrollIntoView();
    }
  };
  restore();
  const done = () => { restore(); window.__ready = true; };
  if (document.readyState === 'complete') done(); else window.addEventListener('load', done);
})();

function enhance() {
  const printing = (document.body.dataset.mode || '').startsWith('print');
  if (printing) return;

  // Kopieren-Button an Codeblöcken (ohne Mermaid)
  document.querySelectorAll('pre').forEach(pre => {
    const code = pre.querySelector('code');
    if (!code) return;
    const b = document.createElement('button');
    b.className = 'copy-btn'; b.type = 'button'; b.textContent = 'Kopieren';
    b.addEventListener('click', async () => {
      const text = code.innerText;
      let ok = false;
      try { await navigator.clipboard.writeText(text); ok = true; } catch (_) {}
      if (!ok) {
        const ta = document.createElement('textarea');
        ta.value = text; ta.style.position = 'fixed'; ta.style.opacity = '0';
        document.body.appendChild(ta); ta.select();
        try { ok = document.execCommand('copy'); } catch (_) {}
        ta.remove();
      }
      b.textContent = ok ? 'Kopiert ✓' : 'Fehlgeschlagen';
      setTimeout(() => (b.textContent = 'Kopieren'), 1500);
    });
    pre.appendChild(b);
  });

  // Anker-Symbol an Überschriften
  document.querySelectorAll('h1[id],h2[id],h3[id],h4[id],h5[id],h6[id]').forEach(h => {
    const a = document.createElement('a');
    a.className = 'anchor'; a.href = '#' + encodeURIComponent(h.id); a.textContent = '#'; a.title = 'Link zu diesem Abschnitt';
    h.appendChild(a);
  });

  // Bilder per Klick vergrößern (nicht, wenn das Bild selbst ein Link ist)
  document.querySelectorAll('.markdown-body img').forEach(img => {
    if (img.closest('a')) return;
    img.addEventListener('click', () => {
      const box = document.createElement('div');
      box.id = 'lightbox';
      const big = document.createElement('img');
      big.src = img.currentSrc || img.src; big.alt = img.alt;
      box.appendChild(big);
      const close = () => { box.remove(); document.removeEventListener('keydown', onKey); };
      const onKey = e => { if (e.key === 'Escape') close(); };
      box.addEventListener('click', close);
      document.addEventListener('keydown', onKey);
      document.body.appendChild(box);
    });
  });

  // Mermaid-Diagramme per Klick im Vollbild öffnen (Zoom, Verschieben)
  document.querySelectorAll('.mermaid').forEach(el => {
    const svg = el.querySelector('svg');
    if (!svg) return;
    el.classList.add('zoomable');
    el.title = 'Klicken zum Vergrößern';
    el.addEventListener('click', () => openDiagram(svg));
  });

  // Lesefortschritt
  const bar = document.createElement('div');
  bar.id = 'progress';
  document.body.appendChild(bar);
  const upd = () => {
    const max = document.documentElement.scrollHeight - window.innerHeight;
    bar.style.width = (max > 0 ? Math.min(100, window.scrollY / max * 100) : 0) + '%';
  };
  window.addEventListener('scroll', upd, { passive: true });
  window.addEventListener('resize', upd);
  upd();
}

// Jedes Mermaid-Diagramm einzeln rendern: ein fehlerhaftes Diagramm darf die übrigen nicht verhindern.
async function renderMermaid() {
  const blocks = Array.from(document.querySelectorAll('.mermaid'));
  let n = 0;
  for (const el of blocks) {
    const code = el.textContent;
    let svg = null, err = null;
    for (const attempt of [code, protectNumberedLabels(code)]) {
      if (attempt === null) continue;
      try {
        const r = await mermaid.render('mmd-' + (n++), attempt);
        if (/Unsupported markdown/.test(r.svg)) { err = 'Unsupported markdown'; continue; }
        svg = r.svg; err = null; break;
      } catch (e) {
        err = String((e && e.message) || e).split('\n')[0];
      }
    }
    // von Mermaid bei Fehlern am Seitenende eingefügte Reste entfernen
    document.querySelectorAll('body > [id^="dmmd-"], body > svg[id^="mmd-"]').forEach(x => x.remove());
    if (svg) { el.innerHTML = svg; el.dataset.processed = 'true'; }
    else showMermaidError(el, code, err);
  }
}

// Mermaid 11 deutet Beschriftungen wie "1. Schritt" als Markdown-Liste ("Unsupported markdown: list").
// Das Leerzeichen nach der Nummer wird durch ein geschütztes Leerzeichen ersetzt – optisch identisch, aber keine Liste mehr.
function protectNumberedLabels(code) {
  const fixed = code.replace(/(["\[\(\{>|]|<br\s*\/?>|^)([ \t]*\d+[.)])[ \t]+(?=\S)/gim, '$1$2\u00a0');
  return fixed === code ? null : fixed;
}

function showMermaidError(el, code, message) {
  el.textContent = '';
  const box = document.createElement('div');
  box.className = 'mermaid-error';
  const h = document.createElement('strong');
  h.textContent = 'Mermaid-Diagramm konnte nicht dargestellt werden';
  const m = document.createElement('div');
  m.textContent = message || 'Unbekannter Fehler';
  const d = document.createElement('details');
  const sm = document.createElement('summary');
  sm.textContent = 'Quelltext anzeigen';
  const pre = document.createElement('pre');
  pre.textContent = code;
  d.append(sm, pre);
  box.append(h, m, d);
  el.appendChild(box);
}

// Vollbild-Ansicht für ein Diagramm: Zoom per Knöpfen/Strg+Mausrad, Verschieben per Ziehen, Esc schließt.
function openDiagram(src) {
  const vb = (src.getAttribute('viewBox') || '').split(/[\s,]+/).map(Number);
  let nw = vb.length === 4 && vb[2] > 0 ? vb[2] : src.getBoundingClientRect().width;
  let nh = vb.length === 4 && vb[3] > 0 ? vb[3] : src.getBoundingClientRect().height;

  const box = document.createElement('div');
  box.id = 'diagram-viewer';
  const bar = document.createElement('div');
  bar.className = 'dv-bar';
  const view = document.createElement('div');
  view.className = 'dv-view';
  const svg = src.cloneNode(true);
  svg.removeAttribute('width'); svg.removeAttribute('height');
  svg.style.maxWidth = 'none';
  view.appendChild(svg);

  const label = document.createElement('span');
  label.className = 'dv-zoom';
  const mk = (text, title, fn) => {
    const b = document.createElement('button');
    b.type = 'button'; b.textContent = text; b.title = title;
    b.addEventListener('click', e => { e.stopPropagation(); fn(); });
    return b;
  };

  let z = 1;
  const apply = (nz, cx, cy) => {
    nz = Math.min(8, Math.max(0.1, nz));
    const ratio = nz / z;
    const px = view.scrollLeft + cx, py = view.scrollTop + cy;
    z = nz;
    svg.style.width = (nw * z) + 'px';
    svg.style.height = (nh * z) + 'px';
    view.scrollLeft = px * ratio - cx;
    view.scrollTop = py * ratio - cy;
    label.textContent = Math.round(z * 100) + ' %';
  };
  const fit = () => {
    const r = view.getBoundingClientRect();
    const f = Math.min((r.width - 32) / nw, (r.height - 32) / nh);
    z = 1; apply(Math.min(f, 1.5) > 0 ? Math.min(f, 1.5) : 1, 0, 0);
    view.scrollLeft = 0; view.scrollTop = 0;
  };
  const fitWidth = () => {
    const r = view.getBoundingClientRect();
    z = 1; apply(Math.min((r.width - 32) / nw, 3), 0, 0);
    view.scrollLeft = 0; view.scrollTop = 0;
  };
  const center = () => { const r = view.getBoundingClientRect(); return [r.width / 2, r.height / 2]; };

  const close = () => { box.remove(); document.removeEventListener('keydown', onKey); document.body.style.overflow = ''; };
  const onKey = e => {
    if (e.key === 'Escape') close();
    else if (e.key === '+' || e.key === '=') apply(z * 1.25, ...center());
    else if (e.key === '-') apply(z / 1.25, ...center());
    else if (e.key === '0') fitWidth();
  };

  bar.append(
    mk('−', 'Verkleinern (-)', () => apply(z / 1.25, ...center())),
    label,
    mk('+', 'Vergrößern (+)', () => apply(z * 1.25, ...center())),
    mk('100 %', 'Originalgröße', () => apply(1, ...center())),
    mk('Breite', 'An die Breite anpassen (0)', fitWidth),
    mk('Einpassen', 'Ganz sichtbar', fit),
    mk('SVG speichern', 'Diagramm als SVG-Datei speichern', () => exportDiagram(src, 'svg')),
    mk('PNG speichern', 'Diagramm als PNG-Bild (2-fach) speichern', () => exportDiagram(src, 'png')),
    mk('✕ Schließen', 'Esc', close)
  );
  box.append(bar, view);
  document.body.appendChild(box);
  document.body.style.overflow = 'hidden';
  document.addEventListener('keydown', onKey);

  view.addEventListener('wheel', e => {
    if (!e.ctrlKey) return;
    e.preventDefault();
    const r = view.getBoundingClientRect();
    apply(z * (e.deltaY < 0 ? 1.15 : 1 / 1.15), e.clientX - r.left, e.clientY - r.top);
  }, { passive: false });

  let drag = null;
  view.addEventListener('pointerdown', e => {
    if (e.button !== 0) return;
    drag = { x: e.clientX, y: e.clientY, l: view.scrollLeft, t: view.scrollTop };
    view.setPointerCapture(e.pointerId); view.classList.add('dragging');
  });
  view.addEventListener('pointermove', e => {
    if (!drag) return;
    view.scrollLeft = drag.l - (e.clientX - drag.x);
    view.scrollTop = drag.t - (e.clientY - drag.y);
  });
  const end = () => { drag = null; view.classList.remove('dragging'); };
  view.addEventListener('pointerup', end);
  view.addEventListener('pointercancel', end);

  // erst nach dem Einfügen in die Seite, damit die Größe bekannt ist
  requestAnimationFrame(() => { const r = view.getBoundingClientRect(); nw = nw || r.width; nh = nh || r.height; apply(1, 0, 0); });
}

// ---------- Diagramm-Export (SVG / PNG) ----------
// Die Seite legt das Ergebnis in window.__export ab und löst über eine Aktions-Adresse die App aus, die es abholt und speichert.
function diagramSvgText(svgEl) {
  const clone = svgEl.cloneNode(true);
  const vb = (svgEl.getAttribute('viewBox') || '').split(/[\s,]+/).map(Number);
  const r = svgEl.getBoundingClientRect();
  const w = vb.length === 4 && vb[2] > 0 ? vb[2] : Math.ceil(r.width);
  const h = vb.length === 4 && vb[3] > 0 ? vb[3] : Math.ceil(r.height);
  clone.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
  clone.setAttribute('width', w); clone.setAttribute('height', h);
  clone.removeAttribute('style');
  clone.style.maxWidth = 'none';
  // Hintergrund einsetzen, sonst sind helle Linien/Schrift (dunkles Theme) auf weißem Grund unsichtbar
  const bg = getComputedStyle(document.body).backgroundColor || '#fff';
  const rect = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
  rect.setAttribute('x', vb[0] || 0); rect.setAttribute('y', vb[1] || 0);
  rect.setAttribute('width', w); rect.setAttribute('height', h); rect.setAttribute('fill', bg);
  clone.insertBefore(rect, clone.firstChild);
  return { text: '<?xml version="1.0" encoding="UTF-8"?>\n' + new XMLSerializer().serializeToString(clone), w, h };
}

function exportName(ext) {
  const base = (document.title || 'diagramm').toLowerCase().replace(/[^a-z0-9äöüß]+/g, '-').replace(/^-+|-+$/g, '') || 'diagramm';
  return base + '-diagramm.' + ext;
}

function sendExport(obj) {
  window.__export = obj;
  const token = location.pathname.split('/')[1];
  location.href = location.origin + '/' + token + '/act/export';
}

function exportDiagram(svgEl, fmt) {
  let d;
  try { d = diagramSvgText(svgEl); } catch (e) { sendExport({ error: 'SVG konnte nicht erzeugt werden: ' + e }); return; }
  if (fmt === 'svg') { sendExport({ name: exportName('svg'), mime: 'image/svg+xml', encoding: 'text', data: d.text }); return; }
  const scale = 2;
  const img = new Image();
  img.onload = () => {
    try {
      const c = document.createElement('canvas');
      c.width = Math.round(d.w * scale); c.height = Math.round(d.h * scale);
      c.getContext('2d').drawImage(img, 0, 0, c.width, c.height);
      const url = c.toDataURL('image/png');
      sendExport({ name: exportName('png'), mime: 'image/png', encoding: 'base64', data: url.slice(url.indexOf(',') + 1) });
    } catch (e) {
      sendExport({ error: 'PNG-Export ist in dieser WebView nicht möglich (' + (e && e.name || e) + '). Bitte SVG speichern.' });
    }
  };
  img.onerror = () => sendExport({ error: 'PNG-Export fehlgeschlagen: Bild konnte nicht erzeugt werden. Bitte SVG speichern.' });
  img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(d.text);
}

// ---------- Suche im Dokument: alle Treffer hervorheben, Zähler, Weiterspringen ----------
(function () {
  let hits = [], cur = -1;
  const SKIP = 'script,style,svg,.mermaid,.mermaid-error,.copy-btn,a.anchor,#diagram-viewer,#lightbox,#progress,.chapter-nav';

  function clear() {
    const parents = new Set();
    document.querySelectorAll('mark.find-hit').forEach(m => {
      const p = m.parentNode;
      if (!p) return;
      p.replaceChild(document.createTextNode(m.textContent), m);
      parents.add(p);
    });
    parents.forEach(p => p.normalize());
    hits = []; cur = -1;
  }

  function build(q) {
    const root = document.querySelector('.markdown-body');
    if (!root || !q) return;
    const needle = q.toLowerCase();
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, {
      acceptNode: n => n.nodeValue && n.nodeValue.trim() && !n.parentElement.closest(SKIP) ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT
    });
    const nodes = [];
    while (walker.nextNode()) nodes.push(walker.currentNode);
    for (const node of nodes) {
      const text = node.nodeValue, low = text.toLowerCase();
      if (low.length !== text.length || low.indexOf(needle) < 0) continue;
      const frag = document.createDocumentFragment();
      let pos = 0, i;
      while ((i = low.indexOf(needle, pos)) >= 0) {
        if (i > pos) frag.appendChild(document.createTextNode(text.slice(pos, i)));
        const m = document.createElement('mark');
        m.className = 'find-hit';
        m.textContent = text.slice(i, i + needle.length);
        frag.appendChild(m); hits.push(m);
        pos = i + needle.length;
      }
      if (pos < text.length) frag.appendChild(document.createTextNode(text.slice(pos)));
      node.parentNode.replaceChild(frag, node);
    }
  }

  function show(i) {
    if (!hits.length) return;
    if (cur >= 0 && hits[cur]) hits[cur].classList.remove('current');
    cur = (i + hits.length) % hits.length;
    hits[cur].classList.add('current');
    hits[cur].scrollIntoView({ block: 'center', inline: 'nearest' });
  }

  // step 0: neue Suche (erster Treffer ab dem sichtbaren Bereich), +1 / -1: nächster / vorheriger Treffer
  window.__find = function (q, step) {
    if (step === 0 || !hits.length) {
      clear(); build(q);
      if (!hits.length) return q ? '0/0' : '';
      let first = hits.findIndex(m => m.getBoundingClientRect().top >= 0);
      show(first < 0 ? 0 : first);
    } else show(cur + step);
    return hits.length ? (cur + 1) + '/' + hits.length : '0/0';
  };
  window.__findClear = function () { clear(); return ''; };
})();

// ---------- Tastatur ----------
// Rücktaste = zurück, ←/→ = Kapitel-Navigation, Pos1/Ende, j/k, g/G, n/p (Überschriften), / = Suche.
// Tastenkürzel mit Strg und F1/F11 gibt die Seite an die App weiter (das WebView behält sonst den Fokus).
function sendAction(name) {
  location.href = location.origin + '/' + location.pathname.split('/')[1] + '/act/' + name;
}

window.__nearestHeading = () => {
  let best = '';
  document.querySelectorAll('.markdown-body h1, .markdown-body h2, .markdown-body h3, .markdown-body h4, .markdown-body h5, .markdown-body h6').forEach((h) => {
    if (h.getBoundingClientRect().top <= 40) {
      const c = h.cloneNode(true);
      c.querySelectorAll('a.anchor').forEach((a) => a.remove());
      best = c.textContent.trim();
    }
  });
  return best;
};

function jumpHeading(dir) {
  const hs = [...document.querySelectorAll('.markdown-body h1, .markdown-body h2, .markdown-body h3, .markdown-body h4, .markdown-body h5, .markdown-body h6')]
    .filter((h) => h.offsetParent !== null);
  let target = null;
  if (dir > 0) target = hs.find((h) => h.getBoundingClientRect().top > 10);
  else for (const h of hs) { if (h.getBoundingClientRect().top < -10) target = h; }
  if (target) window.scrollBy({ top: target.getBoundingClientRect().top - 8 });
  else window.scrollTo({ top: dir > 0 ? document.documentElement.scrollHeight : 0 });
}

const CTRL_ACTIONS = { f: 'find', k: 'quick', p: 'print', w: 'close', n: 'newwindow', b: 'sidebar', d: 'bookmark', t: 'newtab', g: 'goto', o: 'open' };

document.addEventListener('keydown', (e) => {
  if (e.defaultPrevented) return;
  if (document.getElementById('diagram-viewer') || document.getElementById('lightbox')) return;
  const t = e.target;
  if (t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName))) return;
  const k = e.key;
  if (e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey && CTRL_ACTIONS[k.toLowerCase()]) {
    e.preventDefault(); sendAction(CTRL_ACTIONS[k.toLowerCase()]); return;
  }
  if (e.ctrlKey && !e.altKey && !e.metaKey) {
    if (e.shiftKey && k.toLowerCase() === 't') { e.preventDefault(); sendAction('reopen'); return; }
    if (k === 'Tab') { e.preventDefault(); sendAction(e.shiftKey ? 'prevtab' : 'nexttab'); return; }
  }
  if (k === 'F1') { e.preventDefault(); sendAction('help'); return; }
  if (k === 'F11') { e.preventDefault(); sendAction('fullscreen'); return; }
  if (k === 'Escape' && document.documentElement.dataset.focus) { e.preventDefault(); sendAction('fullscreen'); return; }
  if (e.ctrlKey || e.metaKey || e.altKey) return;
  if (k === 'Backspace') { e.preventDefault(); sendAction('back'); }
  else if (k === 'ArrowLeft' || k === 'ArrowRight') {
    const a = document.querySelector('.chapter-nav a.' + (k === 'ArrowLeft' ? 'prev' : 'next'));
    if (a) { e.preventDefault(); a.click(); }
  }
  else if (k === 'Home' || k === 'g') { e.preventDefault(); window.scrollTo({ top: 0 }); }
  else if (k === 'End' || k === 'G') { e.preventDefault(); window.scrollTo({ top: document.documentElement.scrollHeight }); }
  else if (k === 'j') { e.preventDefault(); window.scrollBy({ top: 90 }); }
  else if (k === 'k') { e.preventDefault(); window.scrollBy({ top: -90 }); }
  else if (k === 'n') { e.preventDefault(); jumpHeading(1); }
  else if (k === 'p') { e.preventDefault(); jumpHeading(-1); }
  else if (k === '/') { e.preventDefault(); sendAction('find'); }
  else if (k === 'o') { e.preventDefault(); if (window.__toggleRail) window.__toggleRail(); }
  else if (k === 'r') { e.preventDefault(); if (window.__readAloud) window.__readAloud(); }
});
