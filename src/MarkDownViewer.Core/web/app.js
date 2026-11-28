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
      await mermaid.run({ querySelector: '.mermaid' });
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
