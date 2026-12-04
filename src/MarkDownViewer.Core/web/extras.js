// Zusatzfunktionen der Seite: Kästchen, Vorschau, Rand-Gliederung, Textmarker, Tabellen, Vorlesen, HTML-Export, Graph.
// Läuft nach app.js (dort stehen sendAction, sendExport, exportName).
(function () {
  const body = document.body;
  const mode = body.dataset.mode || '';
  const main = document.querySelector('.markdown-body');
  const $ = (sel, root) => Array.from((root || document).querySelectorAll(sel));
  const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };

  if (document.getElementById('graph-root')) { try { drawGraph(); } catch (e) { console.error(e); } return; }
  if (mode !== 'normal' || !main) return;

  const ready = () => { for (const f of [tasks, previews, rail, dock, highlights, tables, codeTools, gallery, newTabClicks]) { try { f(); } catch (e) { console.error(e); } } };
  let tries = 0;
  const wait = () => { if (window.__ready === true || ++tries > 120) ready(); else setTimeout(wait, 100); };
  wait();

  // ---------- Kästchen abhaken (wird in die Datei geschrieben) ----------
  function tasks() {
    const editable = body.dataset.edit === '1';
    $('input[type=checkbox][data-line]').forEach((cb) => {
      if (!editable) { cb.title = 'Nur lesen'; return; }
      cb.disabled = false;
      cb.style.cursor = 'pointer';
      cb.title = 'Klicken zum Abhaken (wird in der Datei gespeichert)';
      cb.addEventListener('click', () => sendAction('toggle/' + cb.dataset.line + '/' + (cb.checked ? 1 : 0) + '/' + (body.dataset.mtime || '0')));
    });
    // Zähler je Liste
    $('ul.contains-task-list, ol.contains-task-list').forEach((list) => {
      if (list.parentElement && list.parentElement.closest('.contains-task-list')) return;
      const boxes = $('input[type=checkbox]', list);
      if (boxes.length < 2) return;
      const done = boxes.filter((b) => b.checked).length;
      const c = el('div', 'task-count', done + ' von ' + boxes.length + ' erledigt');
      list.parentNode.insertBefore(c, list);
    });
  }

  // ---------- Vorschau-Karte (Links auf Dokumente, Fußnoten) ----------
  function previews() {
    const card = el('div'); card.id = 'preview-card'; card.hidden = true; document.body.appendChild(card);
    let timer = 0;
    const hide = () => { clearTimeout(timer); card.hidden = true; };
    const show = (a, title, text) => {
      card.textContent = '';
      if (title) card.appendChild(el('strong', null, title));
      if (text) card.appendChild(el('div', null, text));
      card.hidden = false;
      const r = a.getBoundingClientRect();
      const w = Math.min(380, window.innerWidth - 24);
      card.style.maxWidth = w + 'px';
      let left = Math.min(Math.max(12, r.left), window.innerWidth - w - 12);
      card.style.left = left + 'px';
      const h = card.offsetHeight;
      card.style.top = (r.bottom + h + 12 < window.innerHeight ? r.bottom + 6 : Math.max(8, r.top - h - 6)) + 'px';
    };
    $('a[data-preview]').forEach((a) => {
      a.addEventListener('mouseenter', () => {
        const [t, ...rest] = (a.dataset.preview || '').split('\n');
        timer = setTimeout(() => show(a, t, rest.join(' ')), 450);
      });
      a.addEventListener('mouseleave', hide);
    });
    $('a.footnote-ref, sup a[href^="#fn"]').forEach((a) => {
      const id = decodeURIComponent((a.getAttribute('href') || '').slice(1));
      a.addEventListener('mouseenter', () => {
        const li = id && document.getElementById(id);
        if (!li) return;
        const c = li.cloneNode(true);
        $('a.footnote-back-ref, a.footnote-backref', c).forEach((x) => x.remove());
        timer = setTimeout(() => show(a, 'Fußnote', c.textContent.trim()), 250);
      });
      a.addEventListener('mouseleave', hide);
    });
    window.addEventListener('scroll', hide, { passive: true });
  }

  // ---------- Gliederung am Rand ----------
  function rail() {
    const hs = $('.markdown-body h1, .markdown-body h2, .markdown-body h3').filter((h) => h.id);
    if (hs.length < 2) return;
    const nav = el('nav'); nav.id = 'rail';
    const items = hs.map((h) => {
      const c = h.cloneNode(true); $('a.anchor', c).forEach((x) => x.remove());
      const a = el('a', 'lv' + h.tagName.slice(1), c.textContent.trim());
      a.href = '#' + encodeURIComponent(h.id);
      nav.appendChild(a);
      return { h, a };
    });
    document.body.appendChild(nav);
    let cur = null;
    const upd = () => {
      let best = items[0];
      for (const it of items) if (it.h.getBoundingClientRect().top <= 60) best = it;
      if (best !== cur) { if (cur) cur.a.classList.remove('on'); best.a.classList.add('on'); cur = best; best.a.scrollIntoView({ block: 'nearest' }); }
    };
    window.addEventListener('scroll', upd, { passive: true });
    upd();
  }
  window.__toggleRail = () => {
    const on = body.dataset.rail === '1';
    if (on) delete body.dataset.rail; else body.dataset.rail = '1';
    sendAction('rail/' + (on ? 0 : 1));
  };

  // ---------- Dock (Vorlesen, Gliederung) und Vorlesen ----------
  let speaking = null;
  function dock() {
    const d = el('div'); d.id = 'dock';
    const rail = el('button', null, '☰'); rail.type = 'button'; rail.title = 'Gliederung am Rand (o)'; rail.onclick = () => window.__toggleRail();
    d.appendChild(rail);
    if ('speechSynthesis' in window && typeof SpeechSynthesisUtterance !== 'undefined') {
      const b = el('button', null, '🔊'); b.type = 'button'; b.title = 'Vorlesen (r): markierten Text oder ab hier'; b.onclick = () => window.__readAloud();
      d.appendChild(b);
    }
    document.body.appendChild(d);
  }
  function chunks(text) {
    const out = [];
    for (const s of text.replace(/\s+/g, ' ').match(/[^.!?;:]+[.!?;:]*\s*/g) || []) {
      let t = s.trim();
      while (t.length > 220) { const i = t.lastIndexOf(' ', 220); const k = i > 80 ? i : 220; out.push(t.slice(0, k)); t = t.slice(k).trim(); }
      if (t) out.push(t);
    }
    return out;
  }
  window.__readAloud = () => {
    if (!('speechSynthesis' in window)) return;
    if (speaking) { stopReading(); return; }
    let text = String(getSelection() || '').trim();
    if (!text) {
      const blocks = $('.markdown-body p, .markdown-body li, .markdown-body h1, .markdown-body h2, .markdown-body h3, .markdown-body h4, .markdown-body blockquote');
      const start = blocks.findIndex((b) => b.getBoundingClientRect().bottom > 10);
      text = blocks.slice(Math.max(0, start)).map((b) => b.textContent.replace(/#\s*$/, '').trim()).filter(Boolean).join('. ').slice(0, 30000);
    }
    if (!text) return;
    speaking = { parts: chunks(text), i: 0, rate: 1, paused: false };
    showReader(); speakFrom(0);
  };
  function speakFrom(i) {
    speechSynthesis.cancel();
    const s = speaking; if (!s) return;
    s.i = i;
    s.parts.slice(i).forEach((p, k) => {
      const u = new SpeechSynthesisUtterance(p);
      u.lang = document.documentElement.lang || 'de'; u.rate = s.rate;
      u.onstart = () => { s.i = i + k; };
      if (i + k === s.parts.length - 1) u.onend = stopReading;
      speechSynthesis.speak(u);
    });
  }
  function stopReading() { speaking = null; try { speechSynthesis.cancel(); } catch (_) {} const r = document.getElementById('reader'); if (r) r.remove(); }
  function showReader() {
    const r = el('div'); r.id = 'reader';
    const mk = (t, title, fn) => { const b = el('button', null, t); b.type = 'button'; b.title = title; b.onclick = fn; r.appendChild(b); return b; };
    const pause = mk('⏸', 'Pause / Weiter', () => { if (!speaking) return; speaking.paused = !speaking.paused; if (speaking.paused) speechSynthesis.pause(); else speechSynthesis.resume(); pause.textContent = speaking.paused ? '▶' : '⏸'; });
    mk('−', 'Langsamer', () => { if (speaking) { speaking.rate = Math.max(0.6, +(speaking.rate - 0.2).toFixed(1)); lab.textContent = speaking.rate + '×'; speakFrom(speaking.i); } });
    const lab = el('span', null, '1×'); r.appendChild(lab);
    mk('+', 'Schneller', () => { if (speaking) { speaking.rate = Math.min(2, +(speaking.rate + 0.2).toFixed(1)); lab.textContent = speaking.rate + '×'; speakFrom(speaking.i); } });
    mk('⏹', 'Beenden', stopReading);
    document.body.appendChild(r);
  }

  // ---------- Textmarker (nur in einer Zusatzdatei, nie in der Markdown-Datei) ----------
  const SKIP = 'script,style,svg,.mermaid,.mermaid-error,.pre-tools,a.anchor,.chapter-nav,.task-count,.table-tools,.gutter,#hl-bar';
  function textNodes() {
    const out = [];
    const w = document.createTreeWalker(main, NodeFilter.SHOW_TEXT, {
      acceptNode: (n) => (n.parentElement && n.parentElement.closest(SKIP)) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT
    });
    let off = 0;
    while (w.nextNode()) { const n = w.currentNode; out.push({ n, start: off }); off += n.nodeValue.length; }
    return { nodes: out, text: out.map((x) => x.n.nodeValue).join('') };
  }
  function wrapRange(flat, s, e, id, color) {
    for (const it of flat.nodes) {
      const len = it.n.nodeValue.length;
      const a = Math.max(s, it.start), b = Math.min(e, it.start + len);
      if (b <= a) continue;
      let node = it.n;
      if (a > it.start) node = node.splitText(a - it.start);
      if (b - a < node.nodeValue.length) node.splitText(b - a);
      const m = el('mark', 'hl hl-' + color); m.dataset.hl = id;
      node.parentNode.insertBefore(m, node); m.appendChild(node);
    }
  }
  function locate(text, h) {
    let from = 0, first = -1;
    for (;;) {
      const i = text.indexOf(h.quote, from);
      if (i < 0) break;
      if (first < 0) first = i;
      const okP = !h.prefix || text.slice(Math.max(0, i - h.prefix.length), i).endsWith(h.prefix.slice(-Math.min(h.prefix.length, i)));
      const okS = !h.suffix || text.slice(i + h.quote.length, i + h.quote.length + h.suffix.length).startsWith(h.suffix);
      if (okP && okS) return i;
      from = i + 1;
    }
    return first;
  }
  function applyHighlight(h) {
    const flat = textNodes();
    const i = locate(flat.text, h);
    if (i >= 0) wrapRange(flat, i, i + h.quote.length, h.id, h.color);
  }
  function highlights() {
    let list = [];
    try { list = JSON.parse(body.dataset.hl || '[]'); } catch (_) {}
    list.forEach(applyHighlight);
    const bar = el('div'); bar.id = 'hl-bar'; bar.hidden = true; document.body.appendChild(bar);
    let pending = null;
    const hideBar = () => { bar.hidden = true; pending = null; };
    const place = (rect) => { bar.hidden = false; bar.style.left = Math.max(8, Math.min(window.innerWidth - bar.offsetWidth - 8, rect.left)) + 'px'; bar.style.top = Math.max(8, rect.top - bar.offsetHeight - 8) + 'px'; };
    const fill = (buttons) => { bar.textContent = ''; buttons.forEach(([label, cls, fn]) => { const b = el('button', cls, label); b.type = 'button'; b.onmousedown = (e) => e.preventDefault(); b.onclick = fn; bar.appendChild(b); }); };
    document.addEventListener('mouseup', (e) => {
      if (bar.contains(e.target)) return;
      const mk = e.target.closest && e.target.closest('mark.hl');
      if (mk && getSelection().isCollapsed) {
        const id = mk.dataset.hl;
        fill([['Markierung entfernen', 'rm', () => { removeHighlight(id); hideBar(); }]]);
        place(mk.getBoundingClientRect()); return;
      }
      setTimeout(() => {
        const sel = getSelection();
        if (!sel || sel.isCollapsed || !sel.rangeCount) { hideBar(); return; }
        const r = sel.getRangeAt(0);
        if (!main.contains(r.commonAncestorContainer) || (r.commonAncestorContainer.parentElement && r.commonAncestorContainer.parentElement.closest(SKIP))) { hideBar(); return; }
        const flat = textNodes();
        const pos = (node, off) => { const it = flat.nodes.find((x) => x.n === node); return it ? it.start + off : -1; };
        let s = -1, en = -1;
        if (r.startContainer.nodeType === 3) s = pos(r.startContainer, r.startOffset);
        if (r.endContainer.nodeType === 3) en = pos(r.endContainer, r.endOffset);
        if (s < 0 || en <= s) { hideBar(); return; }
        pending = { s, en, flat };
        fill([['', 'c yellow', () => commit('yellow')], ['', 'c green', () => commit('green')], ['', 'c pink', () => commit('pink')]]);
        place(r.getBoundingClientRect());
      }, 0);
    });
    function commit(color) {
      if (!pending) return;
      const { s, en, flat } = pending;
      const quote = flat.text.slice(s, en);
      if (!quote.trim()) { hideBar(); return; }
      const h = { id: Math.random().toString(36).slice(2, 10), quote, prefix: flat.text.slice(Math.max(0, s - 30), s), suffix: flat.text.slice(en, en + 30), color };
      wrapRange(flat, s, en, h.id, color);
      getSelection().removeAllRanges(); hideBar();
      window.__export = { op: 'add', hl: h }; sendAction('hl');
    }
  }
  function removeHighlight(id) {
    $('mark.hl[data-hl="' + id + '"]').forEach((m) => { const p = m.parentNode; while (m.firstChild) p.insertBefore(m.firstChild, m); p.removeChild(m); p.normalize(); });
    window.__export = { op: 'del', id }; sendAction('hl');
  }
  window.__hlList = () => JSON.stringify(Array.from(new Set($('mark.hl').map((m) => m.dataset.hl))).map((id) => ({ id, quote: $('mark.hl[data-hl="' + id + '"]').map((m) => m.textContent).join('').slice(0, 80) })));
  window.__gotoHl = (id) => { const m = document.querySelector('mark.hl[data-hl="' + id + '"]'); if (m) m.scrollIntoView({ block: 'center' }); };

  // ---------- Tabellen: sortieren, CSV, fester Kopf ----------
  function tables() {
    $('.markdown-body table').forEach((t) => {
      if (t.closest('details.frontmatter') || !t.tHead || !t.tBodies.length) return;
      t.classList.add('sortable');
      const tools = el('div', 'table-tools');
      const csv = el('button', null, 'CSV kopieren'); csv.type = 'button';
      csv.onclick = async () => {
        const q = (s) => /[";\n]/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s;
        const text = $('tr', t).map((tr) => $('th,td', tr).map((c) => q(c.textContent.trim())).join(';')).join('\n');
        let ok = false;
        try { await navigator.clipboard.writeText(text); ok = true; } catch (_) {}
        if (!ok) { const ta = el('textarea'); ta.value = text; ta.style.cssText = 'position:fixed;opacity:0'; document.body.appendChild(ta); ta.select(); try { ok = document.execCommand('copy'); } catch (_) {} ta.remove(); }
        csv.textContent = ok ? 'Kopiert ✓' : 'Fehlgeschlagen'; setTimeout(() => (csv.textContent = 'CSV kopieren'), 1500);
      };
      tools.appendChild(csv);
      t.parentNode.insertBefore(tools, t);
      $('th', t.tHead).forEach((th, col) => {
        th.classList.add('sortable-th'); th.title = 'Klicken zum Sortieren';
        let dir = 0;
        th.addEventListener('click', () => {
          dir = dir === 1 ? -1 : 1;
          $('th', t.tHead).forEach((x) => x.removeAttribute('data-sort'));
          th.dataset.sort = dir === 1 ? 'asc' : 'desc';
          const body = t.tBodies[0];
          const rows = Array.from(body.rows);
          const val = (r) => (r.cells[col] ? r.cells[col].textContent.trim() : '');
          const num = (s) => Number(s.replace(/\./g, '').replace(',', '.').replace(/[%\s€$]/g, ''));
          const numeric = rows.every((r) => val(r) === '' || !isNaN(num(val(r))));
          rows.sort((a, b) => (numeric ? num(val(a)) - num(val(b)) : val(a).localeCompare(val(b), 'de', { numeric: true })) * dir);
          rows.forEach((r) => body.appendChild(r));
        });
      });
    });
  }

  // ---------- Code: Zeilennummern und Speichern ----------
  const EXT = { javascript: 'js', js: 'js', typescript: 'ts', ts: 'ts', python: 'py', py: 'py', csharp: 'cs', cs: 'cs', java: 'java', bash: 'sh', sh: 'sh', shell: 'sh', json: 'json', yaml: 'yml', yml: 'yml', xml: 'xml', html: 'html', css: 'css', sql: 'sql', go: 'go', rust: 'rs', c: 'c', cpp: 'cpp', ruby: 'rb', php: 'php', powershell: 'ps1', ini: 'ini', markdown: 'md', md: 'md' };
  function codeTools() {
    $('pre').forEach((pre) => {
      const code = pre.querySelector('code');
      if (!code) return;
      let tools = pre.querySelector('.pre-tools');
      if (!tools) {
        tools = el('div', 'pre-tools'); pre.appendChild(tools);
        const old = pre.querySelector(':scope > .copy-btn'); if (old) tools.appendChild(old);
      }
      const nr = el('button', 'pre-btn', 'Nr.'); nr.type = 'button'; nr.title = 'Zeilennummern ein-/ausblenden';
      nr.onclick = () => {
        const g = pre.querySelector('.gutter');
        if (g) { g.remove(); pre.classList.remove('numbered'); return; }
        const lines = code.innerText.replace(/\n$/, '').split('\n').length;
        const gutter = el('span', 'gutter'); gutter.setAttribute('aria-hidden', 'true');
        gutter.textContent = Array.from({ length: lines }, (_, i) => i + 1).join('\n');
        pre.classList.add('numbered'); pre.insertBefore(gutter, pre.firstChild);
      };
      const save = el('button', 'pre-btn', 'Speichern'); save.type = 'button'; save.title = 'Code in eine Datei speichern';
      save.onclick = () => {
        const lang = ((code.className.match(/language-([\w+-]+)/) || [])[1] || '').toLowerCase();
        sendExport({ name: 'code.' + (EXT[lang] || 'txt'), mime: 'text/plain', encoding: 'text', data: code.innerText.replace(/\n$/, '') + '\n' });
      };
      tools.appendChild(nr); tools.appendChild(save);
    });
  }

  // ---------- Bildergalerie: Pfeiltasten in der Großansicht ----------
  function gallery() {
    const imgs = $('.markdown-body img').filter((i) => !i.closest('a'));
    if (imgs.length < 2) return;
    document.addEventListener('keydown', (e) => {
      const box = document.getElementById('lightbox');
      if (!box || (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight')) return;
      const big = box.querySelector('img');
      let i = imgs.findIndex((x) => (x.currentSrc || x.src) === big.src);
      if (i < 0) return;
      i = (i + (e.key === 'ArrowRight' ? 1 : imgs.length - 1)) % imgs.length;
      big.src = imgs[i].currentSrc || imgs[i].src; big.alt = imgs[i].alt;
      e.preventDefault();
    });
  }

  // ---------- Strg+Klick / mittlere Taste: Link in neuem Tab ----------
  function newTabClicks() {
    const open = (e) => {
      const a = e.target.closest && e.target.closest('a[href]');
      if (!a || a.getAttribute('href').startsWith('#')) return;
      let u; try { u = new URL(a.href, location.href); } catch (_) { return; }
      if (u.origin !== location.origin) return;
      e.preventDefault();
      u.searchParams.set('newtab', '1');
      location.href = u.href;
    };
    document.addEventListener('click', (e) => { if (e.ctrlKey || e.metaKey) open(e); }, true);
    document.addEventListener('auxclick', (e) => { if (e.button === 1) open(e); }, true);
  }

  // ---------- Als HTML exportieren (eine eigenständige Datei) ----------
  window.__exportHtml = async () => {
    try {
      const clone = document.documentElement.cloneNode(true);
      const drop = 'script,#progress,#rail,#dock,#reader,#hl-bar,#preview-card,.pre-tools,a.anchor,.chapter-nav,.table-tools,#lightbox,#diagram-viewer,link[rel=stylesheet],.gutter';
      $(drop, clone).forEach((n) => n.remove());
      let css = '';
      for (const ss of Array.from(document.styleSheets)) {
        try { for (const r of Array.from(ss.cssRules)) { if (r.type === CSSRule.FONT_FACE_RULE) continue; css += r.cssText + '\n'; } } catch (_) {}
      }
      const origImgs = $('img'), cloneImgs = $('img', clone);
      origImgs.forEach((img, i) => {
        try {
          if (!img.naturalWidth || img.src.startsWith('data:')) return;
          const c = document.createElement('canvas'); c.width = img.naturalWidth; c.height = img.naturalHeight;
          c.getContext('2d').drawImage(img, 0, 0);
          cloneImgs[i].src = c.toDataURL(/\.jpe?g/i.test(img.src) ? 'image/jpeg' : 'image/png', 0.92);
          cloneImgs[i].removeAttribute('srcset');
        } catch (_) {}
      });
      $('a[href]', clone).forEach((a) => { const h = a.getAttribute('href'); if (!h.startsWith('#') && !/^(https?:|mailto:)/i.test(h)) a.removeAttribute('href'); });
      $('[data-hl],[data-edit],[data-mtime]', clone).forEach((n) => { n.removeAttribute('data-hl'); n.removeAttribute('data-edit'); n.removeAttribute('data-mtime'); });
      $('input[type=checkbox]', clone).forEach((c) => c.setAttribute('disabled', 'disabled'));
      const head = clone.querySelector('head');
      const st = document.createElement('style'); st.textContent = css; head.appendChild(st);
      const base = (document.title || 'dokument').toLowerCase().replace(/[^a-z0-9äöüß]+/g, '-').replace(/^-+|-+$/g, '') || 'dokument';
      sendExport({ name: base + '.html', mime: 'text/html', encoding: 'text', data: '<!doctype html>\n' + clone.outerHTML });
    } catch (e) { sendExport({ error: 'HTML-Export fehlgeschlagen: ' + e }); }
  };

  // ---------- Dokumentgraph ----------
  function drawGraph() {
    const root = document.getElementById('graph-root');
    const g = JSON.parse(root.dataset.graph);
    const N = g.nodes.length, W = 1000, H = 640;
    const pos = g.nodes.map((_, i) => ({ x: W / 2 + Math.cos(i * 2.4) * (60 + i * 6), y: H / 2 + Math.sin(i * 2.4) * (60 + i * 6), vx: 0, vy: 0 }));
    const k = Math.sqrt((W * H) / Math.max(N, 1)) * 0.7;
    for (let it = 0; it < 320; it++) {
      const t = 1 - it / 320;
      for (let i = 0; i < N; i++) for (let j = i + 1; j < N; j++) {
        let dx = pos[i].x - pos[j].x, dy = pos[i].y - pos[j].y; let d = Math.hypot(dx, dy) || 0.01;
        const f = (k * k) / d; dx /= d; dy /= d;
        pos[i].vx += dx * f; pos[i].vy += dy * f; pos[j].vx -= dx * f; pos[j].vy -= dy * f;
      }
      for (const [a, b] of g.edges) {
        let dx = pos[a].x - pos[b].x, dy = pos[a].y - pos[b].y; const d = Math.hypot(dx, dy) || 0.01;
        const f = (d * d) / k * 0.6; dx /= d; dy /= d;
        pos[a].vx -= dx * f; pos[a].vy -= dy * f; pos[b].vx += dx * f; pos[b].vy += dy * f;
      }
      for (const p of pos) {
        p.vx += (W / 2 - p.x) * 0.05; p.vy += (H / 2 - p.y) * 0.05;
        const sp = Math.hypot(p.vx, p.vy) || 1, lim = 40 * t + 1;
        p.x += (p.vx / sp) * Math.min(sp, lim); p.y += (p.vy / sp) * Math.min(sp, lim); p.vx = p.vy = 0;
      }
    }
    const minX = Math.min(...pos.map((p) => p.x)), maxX = Math.max(...pos.map((p) => p.x)), minY = Math.min(...pos.map((p) => p.y)), maxY = Math.max(...pos.map((p) => p.y));
    const sx = (W - 160) / Math.max(maxX - minX, 1), sy = (H - 100) / Math.max(maxY - minY, 1), s = Math.min(sx, sy, 2.2);
    pos.forEach((p) => { p.x = W / 2 + (p.x - (minX + maxX) / 2) * s; p.y = H / 2 + (p.y - (minY + maxY) / 2) * s; });
    const NS = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(NS, 'svg'); svg.setAttribute('viewBox', `0 0 ${W} ${H}`); svg.id = 'graph-svg';
    const mk = (tag, attrs, parent) => { const e = document.createElementNS(NS, tag); for (const a in attrs) e.setAttribute(a, attrs[a]); (parent || svg).appendChild(e); return e; };
    const gE = mk('g', {}), gN = mk('g', {});
    for (const [a, b] of g.edges) mk('line', { x1: pos[a].x, y1: pos[a].y, x2: pos[b].x, y2: pos[b].y, class: 'g-edge' }, gE);
    g.nodes.forEach((n, i) => {
      const grp = mk('g', { class: 'g-node' + (n.current ? ' current' : ''), transform: `translate(${pos[i].x},${pos[i].y})` }, gN);
      mk('circle', { r: n.current ? 15 : 10, fill: `hsl(${(200 + n.depth * 40) % 360} 60% 50%)` }, grp);
      const label = n.title.length > 30 ? n.title.slice(0, 29) + '…' : n.title;
      const tx = mk('text', { y: -18, 'text-anchor': 'middle' }, grp); tx.textContent = label;
      const ti = document.createElementNS(NS, 'title'); ti.textContent = n.title; grp.appendChild(ti);
      grp.addEventListener('click', () => { location.href = n.url; });
    });
    root.appendChild(svg);
    let vb = { x: 0, y: 0, w: W, h: H };
    const apply = () => svg.setAttribute('viewBox', `${vb.x} ${vb.y} ${vb.w} ${vb.h}`);
    svg.addEventListener('wheel', (e) => {
      e.preventDefault();
      const r = svg.getBoundingClientRect(); const f = e.deltaY < 0 ? 0.85 : 1 / 0.85;
      const mx = vb.x + (e.clientX - r.left) / r.width * vb.w, my = vb.y + (e.clientY - r.top) / r.height * vb.h;
      vb = { x: mx - (mx - vb.x) * f, y: my - (my - vb.y) * f, w: vb.w * f, h: vb.h * f }; apply();
    }, { passive: false });
    let drag = null;
    svg.addEventListener('pointerdown', (e) => { if (e.target.closest('.g-node')) return; drag = { x: e.clientX, y: e.clientY, vb: { ...vb } }; svg.setPointerCapture(e.pointerId); });
    svg.addEventListener('pointermove', (e) => { if (!drag) return; const r = svg.getBoundingClientRect(); vb.x = drag.vb.x - (e.clientX - drag.x) / r.width * vb.w; vb.y = drag.vb.y - (e.clientY - drag.y) / r.height * vb.h; apply(); });
    svg.addEventListener('pointerup', () => { drag = null; });
  }
})();
