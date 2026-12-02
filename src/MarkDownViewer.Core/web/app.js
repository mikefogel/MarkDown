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
      mermaid.initialize({ startOnLoad: false, theme: theme === 'dark' ? 'dark' : 'default', securityLevel: 'strict' });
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
