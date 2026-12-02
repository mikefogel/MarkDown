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
