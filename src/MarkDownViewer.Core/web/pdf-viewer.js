// PDF-Ansicht des MarkDown Viewers (pdf.js). Läuft als Modul auf der vom lokalen Server gelieferten Seite.
// Die App spricht die Seite über window.__* an (Suche, Position, Zoom, Gliederung, Markierungen, Drucken) und
// bekommt Aktionen über Navigation zu …/act/<name> (siehe sendAction) – genau wie bei Markdown-Seiten.
import * as pdfjsLib from './pdf.min.mjs';
globalThis.pdfjsLib = pdfjsLib;
const V = await import('./pdf_viewer.mjs');

const body = document.body;
const BASE = body.dataset.base;
const SRC = body.dataset.src;
const NAME = body.dataset.name || 'dokument.pdf';
const FILESIZE = Number(body.dataset.size || 0);
const START_Y = Number(body.dataset.y || 0);
let marks = [];
try { marks = JSON.parse(body.dataset.marks || '[]'); } catch { marks = []; }

pdfjsLib.GlobalWorkerOptions.workerSrc = BASE + 'pdf.worker.min.mjs';

const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const btn = (label, title, onClick, cls) => { const b = el('button', cls || 'tb', label); b.type = 'button'; b.title = title; b.addEventListener('click', onClick); return b; };
const sendAction = name => { location.href = location.origin + '/' + location.pathname.split('/')[1] + '/act/' + name; };
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

// ---------- Aufbau ----------
body.innerHTML = '';
const bar = el('div'); bar.id = 'bar';
const main = el('div'); main.id = 'main';
const side = el('aside'); side.id = 'side'; side.hidden = true;
const stage = el('div'); stage.id = 'stage';
const container = el('div'); container.id = 'viewerContainer'; container.tabIndex = 0;
const viewerEl = el('div', 'pdfViewer'); viewerEl.id = 'viewer';
container.append(viewerEl); stage.append(container); main.append(side, stage);
const toast = el('div'); toast.id = 'toast'; toast.hidden = true;
body.append(bar, main, toast);

let toastTimer = 0;
function say(msg, ms = 2500) {
  toast.textContent = msg; toast.hidden = false;
  clearTimeout(toastTimer);
  if (ms > 0) toastTimer = setTimeout(() => { toast.hidden = true; }, ms);
}

// ---------- pdf.js ----------
const eventBus = new V.EventBus();
const linkService = new V.PDFLinkService({ eventBus, externalLinkTarget: V.LinkTarget.NONE });
const findController = new V.PDFFindController({ eventBus, linkService });
const viewer = new V.PDFViewer({
  container, viewer: viewerEl, eventBus, linkService, findController,
  textLayerMode: 1, annotationMode: 2, annotationEditorMode: -1, enableHWA: false
});
linkService.setViewer(viewer);

let pdfDoc = null;
window.__ready = false;
let pageLabels = null;
let outlineItems = [];
let findCount = { current: 0, total: 0 };

const params = {
  url: SRC, cMapUrl: BASE + 'cm/', cMapPacked: true, standardFontDataUrl: BASE + 'sf/', wasmUrl: BASE + 'wasm/', iccUrl: BASE + 'icc/',
  isEvalSupported: false, withCredentials: false
};

// ---------- Werkzeugleiste ----------
const pageInput = el('input', 'pageno'); pageInput.type = 'text'; pageInput.size = 4; pageInput.title = 'Seite (g)'; pageInput.setAttribute('aria-label', 'Seite');
const pageCount = el('span', 'pagecount', '/ –');
const zoomSel = el('select', 'zoomsel'); zoomSel.title = 'Zoom';
[['page-width', 'Seitenbreite'], ['page-fit', 'Ganze Seite'], ['page-actual', 'Originalgröße'], ['auto', 'Automatisch'],
 ['0.5', '50 %'], ['0.75', '75 %'], ['1', '100 %'], ['1.25', '125 %'], ['1.5', '150 %'], ['2', '200 %'], ['3', '300 %'], ['4', '400 %']]
  .forEach(([v, t]) => { const o = el('option', '', t); o.value = v; zoomSel.append(o); });
const layoutSel = el('select', 'layoutsel'); layoutSel.title = 'Seitenanordnung';
[['v0', 'Untereinander'], ['v1', 'Doppelseiten (ungerade links)'], ['v2', 'Doppelseiten (gerade links)'], ['h0', 'Nebeneinander'], ['w0', 'Umbruch']]
  .forEach(([v, t]) => { const o = el('option', '', t); o.value = v; layoutSel.append(o); });
const selBtn = btn('↖', 'Auswahl-Werkzeug: Text markieren und kopieren (v)', () => setTool('select'), 'tb tool');
const handBtn = btn('✋', 'Hand-Werkzeug: Sichtbereich mit der Maus in alle Richtungen verschieben (h)', () => setTool('hand'), 'tb tool');
const thumbsBtn = btn('☰', 'Miniaturen und Markierungen (t)', () => toggleSide('thumbs'));

const sep = () => el('span', 'sep');
const exportMenu = el('div', 'menu'); exportMenu.hidden = true;
const exportBtn = btn('⤓ Export ▾', 'Text, Seitenbild oder Kopie speichern', e => { e.stopPropagation(); exportMenu.hidden = !exportMenu.hidden; });
[['Text als .txt speichern', () => exportText('txt')], ['Text als Markdown (.md) speichern', () => exportText('md')],
 ['Aktuelle Seite als PNG speichern', exportPng], ['Kopie der PDF speichern (mit Formularwerten)', exportCopy]]
  .forEach(([t, f]) => { const b = el('button', 'mi', t); b.type = 'button'; b.addEventListener('click', () => { exportMenu.hidden = true; f(); }); exportMenu.append(b); });
document.addEventListener('click', () => { exportMenu.hidden = true; });

bar.append(
  thumbsBtn, sep(),
  btn('‹', 'Vorherige Seite (←)', () => viewer.previousPage(), 'tb nav'),
  pageInput, pageCount,
  btn('›', 'Nächste Seite (→)', () => viewer.nextPage(), 'tb nav'),
  sep(),
  btn('−', 'Verkleinern', () => zoomStep(-1)), zoomSel, btn('+', 'Vergrößern', () => zoomStep(1)),
  sep(),
  btn('⟲', 'Nach links drehen (Umschalt+r)', () => rotate(-90)), btn('⟳', 'Nach rechts drehen (r)', () => rotate(90)),
  layoutSel, sep(), selBtn, handBtn,
  sep(),
  btn('ⓘ', 'Eigenschaften der PDF (i)', showProperties),
  el('span', 'grow'),
  exportBtn
);
bar.append(exportMenu);

zoomSel.addEventListener('change', () => { viewer.currentScaleValue = zoomSel.value; container.focus(); });
layoutSel.addEventListener('change', () => {
  const [m, s] = [layoutSel.value[0], Number(layoutSel.value[1])];
  viewer.scrollMode = m === 'h' ? V.ScrollMode.HORIZONTAL : m === 'w' ? V.ScrollMode.WRAPPED : V.ScrollMode.VERTICAL;
  viewer.spreadMode = s === 1 ? V.SpreadMode.ODD : s === 2 ? V.SpreadMode.EVEN : V.SpreadMode.NONE;
  container.focus();
});

function zoomStep(dir) { dir > 0 ? viewer.increaseScale({ steps: 1 }) : viewer.decreaseScale({ steps: 1 }); }
function rotate(d) { viewer.pagesRotation = (viewer.pagesRotation + d + 360) % 360; }
function setTool(t) {
  const hand = t === 'hand';
  container.classList.toggle('hand', hand);
  handBtn.classList.toggle('on', hand); selBtn.classList.toggle('on', !hand);
  handBtn.setAttribute('aria-pressed', hand); selBtn.setAttribute('aria-pressed', !hand);
  window.__tool = t;
  if (hand) getSelection()?.removeAllRanges();
}
setTool('select');

pageInput.addEventListener('keydown', e => {
  if (e.key === 'Enter') { gotoPageText(pageInput.value); container.focus(); }
  else if (e.key === 'Escape') { updatePageBox(); container.focus(); }
  e.stopPropagation();
});
pageInput.addEventListener('focus', () => pageInput.select());
pageInput.addEventListener('blur', updatePageBox);
function gotoPageText(t) {
  t = (t || '').trim();
  if (!t) return;
  if (pageLabels && pageLabels.includes(t)) { viewer.currentPageLabel = t; return; }
  const n = parseInt(t, 10);
  if (n >= 1 && n <= (pdfDoc?.numPages || 0)) viewer.currentPageNumber = n;
}
function updatePageBox() {
  if (!pdfDoc) return;
  pageInput.value = pageLabels ? (viewer.currentPageLabel || String(viewer.currentPageNumber)) : String(viewer.currentPageNumber);
  pageCount.textContent = '/ ' + pdfDoc.numPages + (pageLabels && viewer.currentPageLabel && viewer.currentPageLabel !== String(viewer.currentPageNumber) ? ' (S. ' + viewer.currentPageNumber + ')' : '');
}

// ---------- Seitenleiste (Miniaturen, Markierungen) ----------
let sideTab = 'thumbs';
const sideTabs = el('div', 'sidetabs');
const tabThumbs = btn('Seiten', 'Miniaturen', () => showSideTab('thumbs'), 'tab');
const tabMarks = btn('Markierungen', 'Markierungen und Notizen', () => showSideTab('marks'), 'tab');
sideTabs.append(tabThumbs, tabMarks);
const thumbsBox = el('div'); thumbsBox.id = 'thumbs';
const marksBox = el('div'); marksBox.id = 'markslist';
side.append(sideTabs, thumbsBox, marksBox);

function toggleSide(which) {
  if (!side.hidden && sideTab === which) side.hidden = true;
  else { side.hidden = false; showSideTab(which); }
  thumbsBtn.classList.toggle('on', !side.hidden);
  setTimeout(() => viewer.update(), 50);
}
function showSideTab(which) {
  sideTab = which;
  thumbsBox.hidden = which !== 'thumbs'; marksBox.hidden = which !== 'marks';
  tabThumbs.classList.toggle('on', which === 'thumbs'); tabMarks.classList.toggle('on', which === 'marks');
  if (which === 'thumbs') buildThumbs(); else renderMarksList();
}

let thumbsBuilt = false;
let thumbObserver = null;
function buildThumbs() {
  if (thumbsBuilt || !pdfDoc) return;
  thumbsBuilt = true;
  thumbObserver = new IntersectionObserver(entries => {
    for (const en of entries) if (en.isIntersecting) { thumbObserver.unobserve(en.target); drawThumb(en.target); }
  }, { root: thumbsBox, rootMargin: '300px' });
  for (let n = 1; n <= pdfDoc.numPages; n++) {
    const t = el('div', 'thumb'); t.dataset.page = String(n);
    const c = el('canvas'); const l = el('div', 'tl', pageLabels?.[n - 1] || String(n));
    t.append(c, l);
    t.addEventListener('click', () => { viewer.currentPageNumber = n; container.focus(); });
    thumbsBox.append(t); thumbObserver.observe(t);
  }
  markCurrentThumb();
}
async function drawThumb(t) {
  try {
    const page = await pdfDoc.getPage(Number(t.dataset.page));
    const vp0 = page.getViewport({ scale: 1 });
    const scale = 140 / vp0.width;
    const vp = page.getViewport({ scale });
    const c = t.querySelector('canvas');
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    c.width = Math.floor(vp.width * dpr); c.height = Math.floor(vp.height * dpr);
    c.style.width = Math.floor(vp.width) + 'px'; c.style.height = Math.floor(vp.height) + 'px';
    await page.render({ canvasContext: c.getContext('2d'), viewport: page.getViewport({ scale: scale * dpr }) }).promise;
  } catch { /* Miniatur ist nur Zugabe */ }
}
function markCurrentThumb() {
  const cur = viewer.currentPageNumber;
  thumbsBox.querySelectorAll('.thumb.cur').forEach(x => x.classList.remove('cur'));
  const t = thumbsBox.querySelector(`.thumb[data-page="${cur}"]`);
  if (t) { t.classList.add('cur'); if (!side.hidden && sideTab === 'thumbs') t.scrollIntoView({ block: 'nearest' }); }
}

// ---------- Ereignisse ----------
eventBus.on('pagesinit', () => {
  viewer.currentScaleValue = 'auto';
  zoomSel.value = 'auto';
  updatePageBox();
});
eventBus.on('pagechanging', () => { updatePageBox(); markCurrentThumb(); });
eventBus.on('scalechanging', e => {
  const v = String(viewer.currentScaleValue);
  if ([...zoomSel.options].some(o => o.value === v)) zoomSel.value = v;
  else {
    let o = zoomSel.querySelector('option[data-custom]');
    if (!o) { o = el('option'); o.dataset.custom = '1'; zoomSel.prepend(o); }
    o.value = String(e.scale); o.textContent = Math.round(e.scale * 100) + ' %'; zoomSel.value = o.value;
  }
});
eventBus.on('findfromurlhash', e => eventBus.dispatch('find', {
  source: e.source, type: '', query: e.query, caseSensitive: !!e.caseSensitive, entireWord: !!e.entireWord, highlightAll: true, findPrevious: false, matchDiacritics: !!e.matchDiacritics
}));
eventBus.on('updatefindmatchescount', e => { findCount = e.matchesCount; });
eventBus.on('updatefindcontrolstate', e => { findCount = e.matchesCount; });
eventBus.on('pagerendered', e => { const d = viewer.getPageView(e.pageNumber - 1)?.div; if (d) drawMarks(d, e.pageNumber); });
eventBus.on('pagesloaded', () => { for (let i = 0; i < viewer.pagesCount; i++) { const d = viewer.getPageView(i)?.div; if (d) drawMarks(d, i + 1); } });

// ---------- Laden ----------
function showError(title, detail) {
  stage.innerHTML = '';
  const box = el('div', 'error');
  box.append(el('h2', '', title), el('p', '', detail || ''));
  stage.append(box);
  window.__ready = true;
}

function askPassword(wrong) {
  return new Promise(resolve => {
    const d = dialog('Passwort erforderlich');
    d.body.append(el('p', '', wrong ? 'Das Passwort war falsch. Bitte erneut versuchen.' : 'Diese PDF ist verschlüsselt. Das Passwort wird nicht gespeichert.'));
    const inp = el('input', 'pw'); inp.type = 'password'; inp.autocomplete = 'off';
    d.body.append(inp);
    const ok = btn('Öffnen', '', () => { d.onClose = null; d.close(); resolve(inp.value); }, 'tb primary');
    d.actions.prepend(ok);
    d.onClose = () => resolve('');
    inp.addEventListener('keydown', e => { if (e.key === 'Enter') ok.click(); e.stopPropagation(); });
    setTimeout(() => inp.focus(), 30);
  });
}

async function load() {
  say('PDF wird geladen …', 0);
  const task = pdfjsLib.getDocument(params);
  task.onPassword = async (update, reason) => {
    const pw = await askPassword(reason === pdfjsLib.PasswordResponses.INCORRECT_PASSWORD);
    update(pw);
  };
  task.onProgress = p => { if (p.total) say('PDF wird geladen … ' + Math.round(p.loaded / p.total * 100) + ' %', 0); };
  try { pdfDoc = await task.promise; }
  catch (e) {
    const msg = String(e && e.message || e);
    if (e && e.name === 'InvalidPDFException') showError('Keine gültige PDF-Datei', 'Die Datei ist beschädigt oder keine PDF.');
    else if (e && e.name === 'PasswordException') showError('Passwort nicht eingegeben', 'Ohne Passwort kann die PDF nicht angezeigt werden. Zum erneuten Versuch die Datei neu öffnen.');
    else showError('PDF konnte nicht geladen werden', msg);
    return;
  }
  toast.hidden = true;
  viewer.setDocument(pdfDoc);
  linkService.setDocument(pdfDoc, null);
  pageCount.textContent = '/ ' + pdfDoc.numPages;
  try { const l = await pdfDoc.getPageLabels(); if (l && l.some((x, i) => x !== String(i + 1))) { pageLabels = l; viewer.setPageLabels(l); } } catch { }
  updatePageBox();
  loadOutline();
  const meta = await pdfDoc.getMetadata().catch(() => null);
  const t = meta?.info?.Title;
  if (t && String(t).trim()) document.title = String(t).trim();
  await new Promise(r => { if (viewer.pagesCount) r(); else eventBus.on('pagesinit', () => r(), { once: true }); });
  applyStart();
  renderMarksList();
}

function applyStart() {
  if (pendingZoom !== null) { const z = pendingZoom; pendingZoom = null; window.__pdfZoom(z); }
  const frag = decodeFragment();
  if (frag) { try { linkService.setHash(frag); } catch { } }
  else if (START_Y > 0) gotoPos(START_Y);
  setTimeout(() => { window.__ready = true; }, 400);
  container.focus();
}
function decodeFragment() {
  const h = location.hash.replace(/^#/, '');
  if (!h) return '';
  try { return decodeURIComponent(h); } catch { return h; }
}
window.addEventListener('hashchange', () => { const f = decodeFragment(); if (f && pdfDoc) { try { linkService.setHash(f); } catch { } } });

// ---------- Position: (Seite-1)*1000 + Anteil*1000 – unabhängig von Zoom und Fenstergröße ----------
function posY() {
  if (!pdfDoc || !viewer.pagesCount) return 0;
  const n = viewer.currentPageNumber;
  const pv = viewer.getPageView(n - 1);
  if (!pv?.div) return 0;
  const cr = container.getBoundingClientRect(), pr = pv.div.getBoundingClientRect();
  const frac = clamp((cr.top - pr.top) / Math.max(1, pr.height), 0, 0.999);
  return Math.round((n - 1) * 1000 + frac * 1000);
}
function gotoPos(y) {
  const n = clamp(Math.floor(y / 1000) + 1, 1, viewer.pagesCount || 1);
  const frac = (y % 1000) / 1000;
  viewer.currentPageNumber = n;
  requestAnimationFrame(() => {
    const pv = viewer.getPageView(n - 1);
    if (!pv?.div) return;
    const cr = container.getBoundingClientRect(), pr = pv.div.getBoundingClientRect();
    container.scrollTop += pr.top - cr.top + frac * pr.height;
  });
}
Object.defineProperty(window, 'scrollY', { get: posY, configurable: true });

// ---------- Schnittstelle für die App ----------
window.__find = function (q, step) {
  if (!pdfDoc) return '0/0';
  eventBus.dispatch('find', {
    source: window, type: step === 0 ? '' : 'again', query: q, caseSensitive: false, entireWord: false,
    highlightAll: true, findPrevious: step < 0, matchDiacritics: false
  });
  return findCount.current + '/' + findCount.total;
};
window.__findCount = () => findCount.current + '/' + findCount.total;
window.__findClear = function () {
  eventBus.dispatch('findbarclose', { source: window });
  eventBus.dispatch('find', { source: window, type: '', query: '', caseSensitive: false, entireWord: false, highlightAll: false, findPrevious: false });
  findCount = { current: 0, total: 0 };
  return '';
};
let pendingZoom = null;
window.__pdfZoom = function (z) {
  if (!pdfDoc || !viewer.pagesCount) { pendingZoom = z; return; }
  viewer.currentScaleValue = 'auto';
  if (Math.abs(z - 1) >= 0.05) viewer.currentScale = viewer.currentScale * z;
};
window.__nearestHeading = function () {
  const n = viewer.currentPageNumber;
  let best = '';
  for (const it of outlineItems) { if (it.page && it.page <= n) best = it.title; }
  const label = pageLabels?.[n - 1] || String(n);
  return best ? best + ' (S. ' + label + ')' : 'Seite ' + label;
};

async function loadOutline() {
  let out = null;
  try { out = await pdfDoc.getOutline(); } catch { }
  outlineItems = [];
  const walk = async (items, level) => {
    for (const it of items || []) {
      const rec = { id: outlineItems.length, level, title: (it.title || '').replace(/\s+/g, ' ').trim() || '(ohne Titel)', dest: it.dest, url: it.url, page: 0 };
      outlineItems.push(rec);
      try {
        let d = it.dest;
        if (typeof d === 'string') d = await pdfDoc.getDestination(d);
        if (Array.isArray(d) && d[0] && typeof d[0] === 'object') rec.page = (await pdfDoc.getPageIndex(d[0])) + 1;
        else if (Array.isArray(d) && Number.isInteger(d[0])) rec.page = d[0] + 1;
      } catch { }
      if (it.items?.length) await walk(it.items, level + 1);
    }
  };
  await walk(out, 1);
  window.__outlineReady = true;
}
window.__pdfInfo = function () {
  return JSON.stringify({
    pages: pdfDoc?.numPages || 0, ready: !!window.__outlineReady,
    outline: outlineItems.map(o => ({ id: o.id, level: o.level, text: o.title, page: o.page }))
  });
};
window.__pdfGoOutline = function (id) {
  const it = outlineItems[id];
  if (!it) return false;
  if (it.url) { location.href = it.url; return true; }
  if (it.dest) linkService.goToDestination(it.dest);
  return true;
};
window.__pdfGoPage = function (n) { viewer.currentPageNumber = clamp(n, 1, viewer.pagesCount || 1); return true; };

// ---------- Dialoge ----------
function dialog(title) {
  const back = el('div', 'backdrop'); const box = el('div', 'dlg');
  const h = el('h3', '', title); const bodyEl = el('div', 'dlgbody'); const actions = el('div', 'dlgactions');
  const api = { body: bodyEl, actions, onClose: null, close() { back.remove(); document.removeEventListener('keydown', onKey, true); api.onClose?.(); } };
  const onKey = e => { if (e.key === 'Escape') { e.stopPropagation(); api.close(); } };
  actions.append(btn('Schließen', '', () => api.close(), 'tb'));
  back.addEventListener('mousedown', e => { if (e.target === back) api.close(); });
  box.append(h, bodyEl, actions); back.append(box); body.append(back);
  document.addEventListener('keydown', onKey, true);
  return api;
}
const fmtSize = n => n > 1048576 ? (n / 1048576).toFixed(1).replace('.', ',') + ' MB' : Math.max(1, Math.round(n / 1024)) + ' KB';
async function showProperties() {
  if (!pdfDoc) return;
  const meta = await pdfDoc.getMetadata().catch(() => ({ info: {} }));
  const i = meta.info || {};
  const page = await pdfDoc.getPage(viewer.currentPageNumber);
  const vp = page.getViewport({ scale: 1 });
  const mm = v => Math.round(v / 72 * 25.4);
  const fmtDate = s => { const m = /D:(\d{4})(\d\d)?(\d\d)?(\d\d)?(\d\d)?/.exec(s || ''); return m ? `${m[3] || '01'}.${m[2] || '01'}.${m[1]}${m[4] ? ' ' + m[4] + ':' + (m[5] || '00') : ''}` : (s || ''); };
  const rows = [
    ['Dateiname', NAME], ['Dateigröße', fmtSize(FILESIZE)], ['Titel', i.Title], ['Autor', i.Author], ['Thema', i.Subject], ['Stichwörter', i.Keywords],
    ['Erstellt', fmtDate(i.CreationDate)], ['Geändert', fmtDate(i.ModDate)], ['Erstellt mit', i.Creator], ['PDF-Erzeuger', i.Producer],
    ['PDF-Version', i.PDFFormatVersion], ['Seiten', String(pdfDoc.numPages)],
    ['Seitengröße', `${mm(vp.width)} × ${mm(vp.height)} mm (${Math.round(vp.width)} × ${Math.round(vp.height)} pt)`],
    ['Formular', i.IsAcroFormPresent ? 'ja' : ''], ['Fingerabdruck', pdfDoc.fingerprints?.[0] || '']
  ].filter(r => r[1] && String(r[1]).trim());
  const d = dialog('Eigenschaften');
  const t = el('table', 'props');
  for (const [k, v] of rows) { const tr = el('tr'); tr.append(el('th', '', k), el('td', '', String(v))); t.append(tr); }
  d.body.append(t);
}

// ---------- Markierungen und Notizen ----------
const COLORS = [['yellow', 'Gelb'], ['green', 'Grün'], ['blue', 'Blau'], ['pink', 'Rosa']];
let selbar = null;
function newId() { return (crypto.randomUUID ? crypto.randomUUID() : String(Date.now()) + Math.random().toString(16).slice(2)).replace(/-/g, '').slice(0, 16); }

function overlayFor(pageDiv) {
  let ov = pageDiv.querySelector(':scope > .marks');
  if (!ov) {
    ov = el('div', 'marks');
    const tl = pageDiv.querySelector(':scope > .textLayer');
    if (tl) pageDiv.insertBefore(ov, tl); else pageDiv.append(ov);
  }
  return ov;
}
function drawMarks(pageDiv, pageNo) {
  const ov = overlayFor(pageDiv);
  ov.textContent = '';
  for (const m of marks) {
    let first = true;
    for (const r of m.rects) {
      if (r.p !== pageNo) continue;
      const d = el('div', 'm c-' + m.color + (m.note && first ? ' has-note' : ''));
      d.style.cssText = `left:${r.x * 100}%;top:${r.y * 100}%;width:${r.w * 100}%;height:${r.h * 100}%`;
      d.dataset.id = m.id; ov.append(d); first = false;
    }
  }
}
function redrawAllMarks() { for (let i = 0; i < viewer.pagesCount; i++) { const d = viewer.getPageView(i)?.div; if (d) drawMarks(d, i + 1); } }

function selectionToRects() {
  const sel = getSelection();
  if (!sel || sel.isCollapsed || !sel.rangeCount) return null;
  const range = sel.getRangeAt(0);
  const out = [];
  const pageDivs = [...viewerEl.querySelectorAll('.page')].filter(p => p.dataset.pageNumber);
  for (const r of range.getClientRects()) {
    if (r.width < 1 || r.height < 1) continue;
    const cx = r.left + r.width / 2, cy = r.top + r.height / 2;
    const pd = pageDivs.find(p => { const b = p.getBoundingClientRect(); return cx >= b.left && cx <= b.right && cy >= b.top && cy <= b.bottom; });
    if (!pd) continue;
    const ref = overlayFor(pd).getBoundingClientRect();
    if (!ref.width || !ref.height) continue;
    out.push({ p: Number(pd.dataset.pageNumber), x: (r.left - ref.left) / ref.width, y: (r.top - ref.top) / ref.height, w: r.width / ref.width, h: r.height / ref.height });
  }
  // Zeilen zusammenfassen
  out.sort((a, b) => a.p - b.p || a.y - b.y || a.x - b.x);
  const merged = [];
  for (const r of out) {
    const l = merged[merged.length - 1];
    if (l && l.p === r.p && Math.abs(l.y - r.y) < l.h * 0.5 && r.x <= l.x + l.w + l.h * 0.6) {
      const right = Math.max(l.x + l.w, r.x + r.w), bottom = Math.max(l.y + l.h, r.y + r.h);
      l.x = Math.min(l.x, r.x); l.y = Math.min(l.y, r.y); l.w = right - l.x; l.h = bottom - l.y;
    } else merged.push({ ...r });
  }
  return { rects: merged.filter(r => r.w > 0.002 && r.h > 0.002), text: sel.toString().replace(/\s+/g, ' ').trim() };
}

function persist(op, payload) {
  window.__export = { op, pdf: true, ...payload };
  sendAction('hl');
}
function addMark(color) {
  const s = selectionToRects();
  if (!s || !s.rects.length) return null;
  const m = { id: newId(), page: s.rects[0].p, quote: s.text.slice(0, 4000), color, note: '', rects: s.rects };
  marks.push(m);
  persist('add', { mark: m });
  getSelection().removeAllRanges();
  hideSelbar(); redrawAllMarks(); renderMarksList();
  return m;
}
function hideSelbar() { if (selbar) { selbar.remove(); selbar = null; } }
function showSelbar() {
  hideSelbar();
  const s = getSelection();
  if (!s || s.isCollapsed || !container.contains(s.anchorNode)) return;
  const r = s.getRangeAt(0).getBoundingClientRect();
  selbar = el('div', 'selbar');
  for (const [c, t] of COLORS) selbar.append(btn('', t + ' markieren', () => addMark(c), 'dot c-' + c));
  selbar.append(btn('📝', 'Markieren und Notiz schreiben', () => { const m = addMark('yellow'); if (m) editMark(m); }, 'tb'));
  selbar.append(btn('⧉', 'Kopieren', () => { navigator.clipboard?.writeText(s.toString()); hideSelbar(); say('Kopiert'); }, 'tb'));
  body.append(selbar);
  const w = selbar.offsetWidth;
  selbar.style.left = clamp(r.left + r.width / 2 - w / 2, 8, innerWidth - w - 8) + 'px';
  selbar.style.top = clamp(r.top - 44, 44, innerHeight - 50) + 'px';
}
container.addEventListener('mouseup', () => setTimeout(showSelbar, 10));
document.addEventListener('mousedown', e => { if (selbar && !selbar.contains(e.target)) hideSelbar(); });

function markAt(clientX, clientY) {
  for (const pd of viewerEl.querySelectorAll('.page')) {
    const b = pd.getBoundingClientRect();
    if (clientX < b.left || clientX > b.right || clientY < b.top || clientY > b.bottom) continue;
    const ref = overlayFor(pd).getBoundingClientRect();
    const x = (clientX - ref.left) / ref.width, y = (clientY - ref.top) / ref.height, pn = Number(pd.dataset.pageNumber);
    for (const m of marks) for (const r of m.rects) if (r.p === pn && x >= r.x && x <= r.x + r.w && y >= r.y && y <= r.y + r.h) return m;
  }
  return null;
}
container.addEventListener('click', e => {
  if (container.classList.contains('hand') || e.target.closest('a, .annotationLayer section')) return;
  const s = getSelection();
  if (s && !s.isCollapsed) return;
  const m = markAt(e.clientX, e.clientY);
  if (m) editMark(m);
});

function editMark(m) {
  const d = dialog('Markierung');
  d.body.append(el('blockquote', 'quote', m.quote));
  const ta = el('textarea', 'note'); ta.placeholder = 'Notiz …'; ta.value = m.note || ''; ta.rows = 5;
  ta.addEventListener('keydown', e => e.stopPropagation());
  d.body.append(ta);
  const colors = el('div', 'colors');
  for (const [c, t] of COLORS) { const b = btn('', t, () => { m.color = c; colors.querySelectorAll('.dot').forEach(x => x.classList.remove('sel')); b.classList.add('sel'); }, 'dot c-' + c + (m.color === c ? ' sel' : '')); colors.append(b); }
  d.body.append(colors);
  d.actions.prepend(
    btn('Speichern', '', () => { m.note = ta.value; persist('add', { mark: m }); redrawAllMarks(); renderMarksList(); d.close(); }, 'tb primary'),
    btn('Löschen', 'Markierung entfernen', () => { marks = marks.filter(x => x.id !== m.id); persist('del', { id: m.id }); redrawAllMarks(); renderMarksList(); d.close(); }, 'tb danger')
  );
  setTimeout(() => ta.focus(), 30);
}

function renderMarksList() {
  marksBox.textContent = '';
  if (!marks.length) { marksBox.append(el('p', 'empty', 'Noch keine Markierungen. Text markieren und eine Farbe wählen.')); return; }
  const sorted = [...marks].sort((a, b) => a.page - b.page || a.rects[0].y - b.rects[0].y);
  for (const m of sorted) {
    const row = el('div', 'markrow c-' + m.color);
    row.append(el('div', 'mpage', 'S. ' + (pageLabels?.[m.page - 1] || m.page)), el('div', 'mquote', m.quote));
    if (m.note) row.append(el('div', 'mnote', '📝 ' + m.note));
    row.addEventListener('click', () => gotoMark(m.id));
    row.addEventListener('dblclick', () => editMark(m));
    marksBox.append(row);
  }
}
function gotoMark(id) {
  const m = marks.find(x => x.id === id);
  if (!m) return;
  const r = m.rects[0];
  viewer.currentPageNumber = r.p;
  requestAnimationFrame(() => {
    const pv = viewer.getPageView(r.p - 1);
    if (!pv?.div) return;
    const cr = container.getBoundingClientRect(), pr = pv.div.getBoundingClientRect();
    container.scrollTop += pr.top - cr.top + r.y * pr.height - cr.height / 3;
    const ov = overlayFor(pv.div);
    ov.querySelectorAll(`[data-id="${id}"]`).forEach(x => { x.classList.add('flash'); setTimeout(() => x.classList.remove('flash'), 1500); });
  });
}
window.__hlList = () => JSON.stringify(marks.map(m => ({ id: m.id, quote: 'S. ' + (pageLabels?.[m.page - 1] || m.page) + ': ' + m.quote })));
window.__gotoHl = gotoMark;

// ---------- Export ----------
function toBase64(u8) {
  let s = '';
  for (let i = 0; i < u8.length; i += 0x8000) s += String.fromCharCode.apply(null, u8.subarray(i, i + 0x8000));
  return btoa(s);
}
function sendExport(name, encoding, data) {
  window.__export = { name, encoding, data };
  sendAction('export');
}
const baseName = () => NAME.replace(/\.pdf$/i, '');

async function pageText(n) {
  const page = await pdfDoc.getPage(n);
  const tc = await page.getTextContent();
  let out = '';
  for (const it of tc.items) { if (typeof it.str !== 'string') continue; out += it.str; if (it.hasEOL) out += '\n'; }
  return out.replace(/\n{3,}/g, '\n\n').trim();
}
async function exportText(kind) {
  if (!pdfDoc) return;
  const parts = [];
  for (let n = 1; n <= pdfDoc.numPages; n++) {
    say('Text wird gelesen … ' + n + ' / ' + pdfDoc.numPages, 0);
    const t = await pageText(n);
    parts.push(kind === 'md' ? `## Seite ${pageLabels?.[n - 1] || n}\n\n${t}` : `--- Seite ${pageLabels?.[n - 1] || n} ---\n${t}`);
  }
  const title = document.title && document.title !== NAME ? document.title : baseName();
  const text = (kind === 'md' ? `# ${title}\n\n` : '') + parts.join('\n\n') + '\n';
  say('Text bereit', 1200);
  sendExport(baseName() + '.' + kind, 'utf8', text);
}
async function exportPng() {
  if (!pdfDoc) return;
  const n = viewer.currentPageNumber;
  const page = await pdfDoc.getPage(n);
  const vp = page.getViewport({ scale: 2 });
  const c = el('canvas'); c.width = Math.floor(vp.width); c.height = Math.floor(vp.height);
  const ctx = c.getContext('2d'); ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, c.width, c.height);
  await page.render({ canvasContext: ctx, viewport: vp }).promise;
  sendExport(`${baseName()}-Seite-${n}.png`, 'base64', c.toDataURL('image/png').split(',')[1]);
}
async function exportCopy() {
  if (!pdfDoc) return;
  say('Kopie wird erstellt …', 0);
  try {
    const data = await pdfDoc.saveDocument();
    say('Kopie bereit', 1200);
    sendExport(baseName() + ' (Kopie).pdf', 'base64', toBase64(data));
  } catch (e) { say('Kopie nicht möglich: ' + (e.message || e), 4000); }
}
window.__exportText = exportText; window.__exportPng = exportPng; window.__exportCopy = exportCopy;

// ---------- Drucken ----------
window.__printReady = false;
window.__preparePrint = async function () {
  window.__printReady = false;
  if (!pdfDoc) { window.__printReady = true; return; }
  let root = document.getElementById('printRoot');
  if (root) root.remove();
  root = el('div'); root.id = 'printRoot'; body.append(root);
  const first = await pdfDoc.getPage(1);
  const v0 = first.getViewport({ scale: 1 });
  let st = document.getElementById('printPage');
  if (!st) { st = el('style'); st.id = 'printPage'; document.head.append(st); }
  st.textContent = `@page { size: ${v0.width}pt ${v0.height}pt; margin: 0 }`;
  for (let n = 1; n <= pdfDoc.numPages; n++) {
    say('Druck wird vorbereitet … ' + n + ' / ' + pdfDoc.numPages, 0);
    const page = await pdfDoc.getPage(n);
    const base = page.getViewport({ scale: 1 });
    const scale = Math.min(150 / 72, Math.sqrt(14e6 / (base.width * base.height)));
    const vp = page.getViewport({ scale });
    const c = el('canvas'); c.width = Math.floor(vp.width); c.height = Math.floor(vp.height);
    const ctx = c.getContext('2d'); ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, c.width, c.height);
    await page.render({ canvasContext: ctx, viewport: vp, annotationMode: pdfjsLib.AnnotationMode.ENABLE_STORAGE, intent: 'print' }).promise;
    const img = new Image(); img.src = c.toDataURL('image/jpeg', 0.92);
    img.style.width = '100%'; img.style.height = '100vh'; img.style.objectFit = 'contain';
    root.append(img);
    c.width = c.height = 0;
  }
  toast.hidden = true;
  window.__printReady = true;
};
window.addEventListener('afterprint', () => { document.getElementById('printRoot')?.remove(); window.__printReady = false; });

// ---------- Hand, Rad, Tastatur ----------
let drag = null, dragMoved = false;
container.addEventListener('pointerdown', e => {
  if (!container.classList.contains('hand') || e.button !== 0) return;
  drag = { x: e.clientX, y: e.clientY, l: container.scrollLeft, t: container.scrollTop, id: e.pointerId }; dragMoved = false;
});
container.addEventListener('pointermove', e => {
  if (!drag) return;
  const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
  // erst ab ein paar Pixeln ziehen: ein einfacher Klick (z. B. auf einen Link) bleibt ein Klick
  if (!dragMoved && Math.abs(dx) + Math.abs(dy) < 4) return;
  if (!dragMoved) { dragMoved = true; container.setPointerCapture(drag.id); container.classList.add('dragging'); }
  container.scrollLeft = drag.l - dx; container.scrollTop = drag.t - dy;
});
const endDrag = () => { drag = null; container.classList.remove('dragging'); };
container.addEventListener('pointerup', endDrag); container.addEventListener('pointercancel', endDrag);
container.addEventListener('click', e => { if (dragMoved) { e.preventDefault(); e.stopPropagation(); dragMoved = false; } }, true);
container.addEventListener('dragstart', e => { if (container.classList.contains('hand')) e.preventDefault(); });
container.addEventListener('wheel', e => {
  if (!e.ctrlKey) return;
  e.preventDefault();
  viewer.currentScale = clamp(viewer.currentScale * (e.deltaY < 0 ? 1.1 : 1 / 1.1), 0.1, 8);
}, { passive: false });

const CTRL_ACTIONS = { f: 'find', k: 'quick', p: 'print', w: 'close', n: 'newwindow', b: 'sidebar', d: 'bookmark', t: 'newtab', o: 'open' };
document.addEventListener('keydown', e => {
  if (e.defaultPrevented) return;
  if (document.querySelector('.backdrop')) return;
  const t = e.target;
  if (t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName))) return;
  const k = e.key;
  if (e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey) {
    const kl = k.toLowerCase();
    if (CTRL_ACTIONS[kl]) { e.preventDefault(); sendAction(CTRL_ACTIONS[kl]); return; }
    if (kl === 'g') { e.preventDefault(); pageInput.focus(); return; }
  }
  if (e.ctrlKey && !e.altKey && !e.metaKey) {
    if (e.shiftKey && k.toLowerCase() === 't') { e.preventDefault(); sendAction('reopen'); return; }
    if (k === 'Tab') { e.preventDefault(); sendAction(e.shiftKey ? 'prevtab' : 'nexttab'); return; }
  }
  if (k === 'F1') { e.preventDefault(); sendAction('help'); return; }
  if (k === 'F11') { e.preventDefault(); sendAction('fullscreen'); return; }
  if (k === 'Escape') {
    if (selbar) { hideSelbar(); return; }
    if (document.documentElement.dataset.focus) { e.preventDefault(); sendAction('fullscreen'); }
    return;
  }
  if (e.ctrlKey || e.metaKey || e.altKey) return;
  const hscroll = container.scrollWidth > container.clientWidth + 2;
  if (k === 'Backspace') { e.preventDefault(); sendAction('back'); }
  else if (k === 'ArrowLeft' && !hscroll) { e.preventDefault(); viewer.previousPage(); }
  else if (k === 'ArrowRight' && !hscroll) { e.preventDefault(); viewer.nextPage(); }
  else if (k === 'j') { e.preventDefault(); container.scrollBy({ top: 90 }); }
  else if (k === 'k') { e.preventDefault(); container.scrollBy({ top: -90 }); }
  else if (k === 'g') { e.preventDefault(); pageInput.focus(); }
  else if (k === 'G') { e.preventDefault(); viewer.currentPageNumber = viewer.pagesCount; }
  else if (k === 'Home') { e.preventDefault(); viewer.currentPageNumber = 1; container.scrollTop = 0; }
  else if (k === 'End') { e.preventDefault(); viewer.currentPageNumber = viewer.pagesCount; container.scrollTop = container.scrollHeight; }
  else if (k === '/') { e.preventDefault(); sendAction('find'); }
  else if (k === 'r') { e.preventDefault(); rotate(90); }
  else if (k === 'R') { e.preventDefault(); rotate(-90); }
  else if (k === 't') { e.preventDefault(); toggleSide('thumbs'); }
  else if (k === 'm') { e.preventDefault(); toggleSide('marks'); }
  else if (k === 'h') { e.preventDefault(); setTool('hand'); }
  else if (k === 'v') { e.preventDefault(); setTool('select'); }
  else if (k === 'i') { e.preventDefault(); showProperties(); }
  else if (k === 'F3') { e.preventDefault(); window.__find(findController.state?.query || '', e.shiftKey ? -1 : 1); }
});

load();
