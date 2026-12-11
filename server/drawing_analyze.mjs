// v3.6 sw_drawing_read action analyze: the whole drawing in ONE call, so reading a plan takes one look instead of ten.
// PDF: every page's text, ONE high-resolution render per page, the views found by their big uppercase labels (TUBO,
// TAPA SUPERIOR...) cropped from that render (grown to the strokes around them) with their own dimension candidates, and the
// key lines (mass, center of mass, interference, material, scale, notes). Photo/image: EXIF orientation, gray, auto-contrast,
// sharpening, plus overlapping zoomed tiles so small numbers are legible. Cached by file content AND analyzer code version;
// degraded results (a page whose text failed, a crop that could not be grown) are never cached.
// v3.6 review (Codex, high): code-versioned cache, current path on cache hits, multi-word labels, bounded concurrency,
// cancellation passed to every child process, output folders checked against junctions.
// v3.29 speed: a PDF takes four processes that start together plus one at the end, instead of 3 per page step and 2 per
// view, one after another (each Python start loads pypdf and Pillow, ~0.6 s; each WinRT start ~1 s). This module only
// imports what drawing_read.mjs already exported, so a running server that loaded the older one can still load it.
import { stat, mkdir, readFile, writeFile, realpath } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { createHash } from 'node:crypto';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { drawingRead, drawingPython, groupDrawingLines, parseDimensionTokens } from './drawing_read.mjs';

const root = path.dirname(fileURLToPath(import.meta.url));
const outDir = path.join(root, 'generated', 'drawing_read');
const cacheDir = path.join(outDir, 'cache');
const exec = promisify(execFile);
const KEY_LINE = /masa|mass|centro|center|interferenc|material|escala|scale|nota|note|unidad|units|origen|sistema de coordenadas|tolerancia|cantidad|^\s*[XYZ]\s*=\s*-?\d/i;
const center = b => [(b[0] + b[2]) / 2, (b[1] + b[3]) / 2];
const LABEL_WORD = /^[A-ZÁÉÍÓÚÑÜ0-9-]+$/;
const AUTO_MAX = 6;   // a PDF with at most this many pages is detailed whole; a longer one gets contact sheets first

let codeVersion = null;
async function analyzerVersion() {
  if (codeVersion) return codeVersion;
  const h = createHash('sha1');
  for (const f of ['drawing_analyze.mjs', 'view_grow.py', 'image_enhance.py', 'drawing_read.mjs', 'drawing_read.py', 'render-pdf.ps1', 'render-pdf-many.ps1', 'contact_sheet.py', 'analyze_pages.py', 'render_pages.py']) { try { h.update(await readFile(path.join(root, f))); } catch { h.update(f); } }
  return codeVersion = h.digest('hex').slice(0, 12);
}
async function safeDir(dir) {
  await mkdir(dir, { recursive: true });
  if ((await realpath(dir)).toLowerCase() !== dir.toLowerCase()) throw new Error('Directorio de salida redirigido (junction): rechazado');
}
// v3.29: the Poppler pdftotext Git for Windows ships (the rule of drawing_read.mjs, repeated here: see the header)
const GIT_PDFTOTEXT = 'C:\\Program Files\\Git\\mingw64\\bin\\pdftotext.exe';
const pdftotextExe = () => process.env.SW_MCP_PDFTOTEXT || (existsSync(GIT_PDFTOTEXT) ? GIT_PDFTOTEXT : 'pdftotext');
// v3.29 speed: the word count of every page from ONE pdftotext run (it ends each page with a form feed); null if it does not fit
export function splitPdftotextPages(text, n) {
  const parts = String(text).split('\f');
  if (parts.length < n) return null;
  return parts.slice(0, n).map(s => s.trim().split(/\s+/).filter(Boolean).length);
}
// page kind as drawing_read info gives it: vector, mixed (text and images) or raster (images only: a scan)
export const pageKind = (hasImages, words) => hasImages ? (words > 0 ? 'mixed' : 'raster') : 'vector';
const PAGES_SPEC = /^\s*\d+(?:-\d+)?(?:\s*,\s*\d+(?:-\d+)?)*\s*$/;

// Labels of views: a line of uppercase words (TUBO, TAPA SUPERIOR) much taller than the median text. Each other word goes to the
// nearest label BELOW it (a view sits above its label): vertical gap + 0.8 x horizontal offset from the label centre.
export function detectViews(words, pageSize) {
  if (!words.length) return [];
  const h = words.map(w => w.bbox_mm[3] - w.bbox_mm[1]).sort((a, b) => a - b), med = h[Math.floor(h.length / 2)] || 2.5;
  const titleLines = groupDrawingLines(words).filter(l => l.words.length <= 4 && l.words.every(w => LABEL_WORD.test(w.text)) && l.words.some(w => /[A-ZÁÉÍÓÚÑÜ]{3,}/.test(w.text))
    && l.words.every(w => (w.bbox_mm[3] - w.bbox_mm[1]) >= 2.2 * med));
  if (!titleLines.length) return [];
  const titleWords = new Set(titleLines.flatMap(l => l.words));
  const groups = titleLines.map(l => ({ name: l.text, title_bbox: l.bbox_mm, words: [] }));
  for (const w of words) {
    if (titleWords.has(w)) continue;
    const [x, y] = center(w.bbox_mm); let best = null, bd = Infinity;
    for (const g of groups) {
      const b = g.title_bbox; if (b[1] < y) continue;
      const d = (b[1] - y) + 0.8 * Math.abs(x - (b[0] + b[2]) / 2); if (d < bd) { bd = d; best = g; }
    }
    if (best && bd <= 160) best.words.push(w);
  }
  return groups.map(g => {
    const all = [...g.words.map(w => w.bbox_mm), g.title_bbox];
    const r = [Math.min(...all.map(b => b[0])) - 12, Math.min(...all.map(b => b[1])) - 12, Math.max(...all.map(b => b[2])) + 12, Math.max(...all.map(b => b[3])) + 4];
    const region_mm = [Math.max(0, r[0]), Math.max(0, r[1]), Math.min(pageSize[0], r[2]), Math.min(pageSize[1], r[3])].map(v => +v.toFixed(1));
    return { name: g.name, region_mm, words: g.words };
  });
}

async function cached(input, extra, fn) {
  await safeDir(cacheDir);
  const key = createHash('sha1').update(await readFile(input)).update(JSON.stringify(extra)).update(await analyzerVersion()).digest('hex');
  const file = path.join(cacheDir, key + '.json');
  try {
    const hit = JSON.parse(await readFile(file, 'utf8'));
    if ((await Promise.all((hit._files || []).map(f => stat(f).then(() => 1, () => 0)))).every(Boolean)) return { ...hit, path: input, cached: true };
  } catch { }
  const res = await fn();
  if (!res.degraded) await writeFile(file, JSON.stringify(res));
  return { ...res, cached: false };
}

const runPython = async (python, script, payload, signal, timeout = 300000) => {
  let out;
  try { out = (await exec(python, ['-E', '-P', '-B', path.join(root, script), JSON.stringify(payload)], { windowsHide: true, timeout, maxBuffer: 1 << 26, signal })).stdout; }
  catch (e) { if (signal?.aborted) throw e; throw new Error(`drawing_read (${script}): ${e.killed ? 'tiempo límite' : e.stderr?.trim() || e.message}`); }
  return JSON.parse(out);
};
// v3.7: render many pages in ONE PowerShell call (render-pdf-many.ps1). v3.29: pages "auto" (every page of a short PDF) and,
// in that same call, the thumbnails of the other pages for the contact sheets
async function renderMany(input, pages, width, thumbWidth, signal) {
  const dir = path.join(outDir, 'many_' + createHash('sha1').update(input + pages + width + Date.now() + Math.random()).digest('hex').slice(0, 10));
  const { stdout } = await exec('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(root, 'render-pdf-many.ps1'), '-InputPath', input, '-OutputDir', dir, '-Pages', pages, '-Width', String(width),
    '-ThumbWidth', String(thumbWidth), '-AutoMax', String(AUTO_MAX)], { windowsHide: true, timeout: 600000, maxBuffer: 1 << 24, signal });
  return stdout.split(/\r?\n/).filter(l => l.startsWith('{')).map(l => JSON.parse(l)).filter(r => r.page);
}
// v3.29 speed: pdfium (render_pages.py, pypdfium2) renders a page in ~0.1 s with no WinRT start; without pypdfium2 (exit 3)
// it is not tried again in this process and WinRT does it
let pdfiumMissing = false;
async function renderPdf(python, input, pages, signal) {
  if (!pdfiumMissing && process.env.SW_MCP_PDF_RENDERER !== 'winrt') {
    const dir = path.join(outDir, 'pdfium_' + createHash('sha1').update(input + pages + Date.now() + Math.random()).digest('hex').slice(0, 10));
    try {
      const r = JSON.parse((await exec(python, ['-E', '-P', '-B', path.join(root, 'render_pages.py'), JSON.stringify({ path: input, out_dir: dir, pages, width: 3000, thumb_width: 520, auto_max: AUTO_MAX })],
        { windowsHide: true, timeout: 600000, maxBuffer: 1 << 24, signal })).stdout);
      return { renders: r.renders, renderer: 'pdfium' };
    } catch (e) {
      if (signal?.aborted) throw e;
      if (e.code === 3) pdfiumMissing = true;
      return { renders: await renderMany(input, pages, 3000, 520, signal), renderer: 'winrt', renderer_note: 'pdfium falló: ' + String(e.stderr || e.message).trim().slice(0, 200) };
    }
  }
  return { renders: await renderMany(input, pages, 3000, 520, signal), renderer: 'winrt' };
}

async function analyzePdf(input, args, width, t0, signal) {
  if (args.pages != null && !PAGES_SPEC.test(String(args.pages))) throw new Error('pages: usa "3" o "5-8,12"');
  const python = await drawingPython();
  const spec = args.pages ? String(args.pages).replace(/\s+/g, '') : null;
  // 1. together: pypdf (page list, images, and the words of every page to detail), WinRT (those pages at 3000 px and the
  //    contact-sheet thumbnails) and pdftotext (the word count of every page, which tells a scan from a vector page)
  const [tx, rendered, pdfText] = await Promise.all([
    runPython(python, 'drawing_read.py', { path: input, action: 'analyze_text', pdf: true, pages: spec, auto_max: AUTO_MAX }, signal),
    renderPdf(python, input, spec ?? 'auto', signal),
    exec(pdftotextExe(), ['-enc', 'UTF-8', '-layout', input, '-'], { windowsHide: true, timeout: 120000, maxBuffer: 1 << 26, encoding: 'utf8', signal }).then(r => r.stdout, e => { if (signal?.aborted) throw e; return null; }),
  ]);
  const n = tx.page_count, t1 = Date.now();
  let counts = pdfText == null ? null : splitPdftotextPages(pdfText, n), countSource = 'pdftotext';
  if (!counts) { counts = (await drawingRead({ path: input, action: 'info' }, { signal })).pages.map(p => p.word_count ?? 0); countSource = 'drawing_read info'; }
  const info = tx.pages.map((p, i) => ({ ...p, word_count: counts[i] ?? 0, has_vector_text: (counts[i] ?? 0) > 0, kind: pageKind(p.has_images, counts[i] ?? 0) }));
  const renders = rendered.renders;
  const full = new Map(renders.filter(r => !r.thumb).map(r => [r.page, r])), thumb = new Map(renders.filter(r => r.thumb).map(r => [r.page, r]));
  let degraded = false;
  // Long or scanned PDFs (a slide deck of exercises): contact sheets first, so the right pages can be picked in one look
  const contact = info.length > AUTO_MAX || info.some(p => p.kind === 'raster')
    ? { pages: info.map(p => thumb.get(p.page) || full.get(p.page)).filter(Boolean).map(r => ({ page: r.page, path: r.path })), cols: 4, rows: 3, cell_w: 520 } : null;
  const want = new Set(tx.want), jobs = [], plan = [];
  for (const p of info.filter(q => want.has(q.page))) {
    const r = full.get(p.page);
    if (!r) { degraded = true; plan.push({ p, error: 'no se pudo renderizar' }); continue; }
    const job = { page: p.page, image: r.path, page_mm: p.size_mm, width, tiles: args.tiles || 0, crop: args.crop !== false, target_width: p.kind === 'raster' ? 2000 : 3000 };
    if (p.kind === 'raster') { jobs.push({ ...job, enhance: true }); plan.push({ p, r }); continue; }
    const words = tx.words[String(p.page)] || [];
    const text_error = tx.errors[String(p.page)] || (words.length ? undefined : 'Este PDF no tiene texto vectorial en la página/región: usa render y lectura visual');
    if (text_error && p.has_vector_text !== false) degraded = true;
    const views = detectViews(words, p.size_mm);
    // a page without view labels (slides, mixed scans) also gets the enhanced image and zoomed tiles
    jobs.push({ ...job, regions_mm: views.map(v => v.region_mm), enhance: !views.length });
    plan.push({ p, r, words, views, text_error });
  }
  // 2. ONE Python for every view crop (grown to its strokes), enhancement and contact sheet
  const post = jobs.length || contact ? await runPython(python, 'analyze_pages.py', { jobs, contact, out: outDir }, signal, 600000) : { jobs: [], contact_sheets: [] };
  if (post.contact_error) degraded = true;
  const done = new Map(post.jobs.map(j => [j.page, j]));
  const pages = plan.map(({ p, r, words, views, text_error, error }) => {
    if (error) return { page: p.page, kind: p.kind, error };
    const j = done.get(p.page) || { error: 'sin resultado del procesamiento de imágenes' };
    if (j.error || (p.kind === 'raster' && !j.enhance)) { degraded = true; return { page: p.page, kind: p.kind, full_render: r.path, error: j.error || j.enhance_error }; }
    if (p.kind === 'raster') return { page: p.page, kind: p.kind, size_mm: [r.width_mm, r.height_mm], full_render: r.path, enhanced: j.enhance.enhanced, uncropped: j.enhance.uncropped ?? null, tiles: j.enhance.tiles,
      views: [], key_lines: [], other_text: [], note: 'Página escaneada (sin texto): leer enhanced y tiles a ojo; las cotas no se pueden recalcular del PDF.' };
    if (j.grow_error) degraded = true;
    else views.forEach((v, i) => { v.region_mm = j.regions_px[i].map(x => +(x / j.px_per_mm).toFixed(1)); });
    const used = new Set(views.flatMap(v => v.words)), lines = groupDrawingLines(words);
    return { ...(j.enhance ? { enhanced: j.enhance.enhanced, tiles: j.enhance.tiles } : {}),
      page: p.page, kind: p.kind, size_mm: p.size_mm.map(v => +v.toFixed(1)), full_render: r.path,
      key_lines: lines.filter(l => KEY_LINE.test(l.text)).map(l => ({ text: l.text, bbox_mm: l.bbox_mm })),
      views: views.map((v, i) => ({ name: v.name, region_mm: v.region_mm, image: j.crops[i], dimension_candidates: parseDimensionTokens(v.words).map(({ words, ...c }) => c) })),
      other_text: lines.filter(l => !l.words.some(w => used.has(w)) && !KEY_LINE.test(l.text) && !views.some(v => v.name === l.text)).map(l => l.text).slice(0, 80),
      text_error,
    };
  });
  const contact_sheets = post.contact_sheets || [];
  return { path: input, kind: 'pdf', page_count: n, contact_sheets, pages, degraded, seconds: +((Date.now() - t0) / 1000).toFixed(1),
    timing_s: { text_render_count: +((t1 - t0) / 1000).toFixed(1), images: +((Date.now() - t1) / 1000).toFixed(1) }, word_count_source: countSource,
    renderer: rendered.renderer, ...(rendered.renderer_note ? { renderer_note: rendered.renderer_note } : {}),
    _files: [...contact_sheets.map(s => s.path), ...pages.flatMap(p => [p.full_render, p.enhanced, p.uncropped, ...(p.tiles || []).map(t => t.image), ...(p.views || []).map(v => v.image)]).filter(Boolean)],
    how_to_use: 'Mira primero cada views[].image (una por pieza) y sus dimension_candidates; key_lines trae masa, CM, interferencias y materiales. SolidWorks dibuja Ø y profundidad como líneas: confirma esos símbolos en la imagen. Si una vista no se detectó (etiqueta pequeña o rara), usa full_render o action render con region_mm.' };
}

export async function analyzeDrawing(args, { signal } = {}) {
  // v3.29: one spelling of the path (WinRT refuses C:/x/plano.pdf; the cache answers with this path)
  const input = path.resolve(args.path), width = args.width_px || 1400, t0 = Date.now();
  await safeDir(outDir);
  if (/\.pdf$/i.test(input)) return cached(input, { width, pages: args.pages || null, tiles: args.tiles || 0, crop: args.crop !== false }, () => analyzePdf(input, args, width, t0, signal));
  if (!/\.(png|jpe?g|tiff?|bmp)$/i.test(input)) throw new Error('analyze admite PDF o imagen');
  return cached(input, { width, tiles: args.tiles || 0, crop: args.crop !== false }, async () => {
    const python = await drawingPython();
    const r = await runPython(python, 'image_enhance.py', { path: input, out: outDir, width, tiles: args.tiles || 0, crop: args.crop !== false }, signal, 120000);
    return { ...r, kind: 'image', degraded: false, seconds: +((Date.now() - t0) / 1000).toFixed(1), _files: [r.enhanced, r.uncropped, ...r.tiles.map(t => t.image)].filter(Boolean),
      how_to_use: 'enhanced es la foto enderezada (EXIF), en gris y con contraste; tiles son acercamientos con traslape para leer números chicos. Si la foto está chueca o en perspectiva, pide otra de frente y con buena luz.' };
  });
}
