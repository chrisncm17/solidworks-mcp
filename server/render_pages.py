"""v3.29 analyze speed: PDF pages to PNG with pdfium (pypdfium2, the engine of Chrome), ~0.1 s a page and no WinRT start
(~1-2 s per PowerShell call). Same contract as render-pdf-many.ps1 with -Pages/-ThumbWidth/-AutoMax: pages "auto" = every
page of a PDF with at most auto_max pages, none of a longer one; thumb_width > 0 also renders the pages left out, for the
contact sheets, when the PDF is long or a page list was given. The PNG is exactly `width` px wide (WinRT scales it by the
display DPI). Output only inside generated/drawing_read. Without pypdfium2 it exits with code 3 and the caller uses WinRT."""
import json, os, re, sys


def page_list(spec, n, auto_max):
    if spec == 'auto':
        return list(range(1, n + 1)) if n <= auto_max else []
    if spec in ('', 'all', None):
        return list(range(1, n + 1))
    out = []
    for part in str(spec).split(','):
        m = re.match(r'^(\d+)(?:-(\d+))?$', part.strip())
        if not m:
            raise ValueError('Páginas inválidas: ' + part)
        out += range(int(m.group(1)), int(m.group(2) or m.group(1)) + 1)
    return out


def main(a):
    allowed = os.path.realpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'generated', 'drawing_read'))
    out = os.path.realpath(a['out_dir'])
    if os.path.normcase(out) != os.path.normcase(allowed) and not os.path.normcase(out).startswith(os.path.normcase(allowed) + os.sep):
        raise ValueError('Salida permitida solo dentro de generated/drawing_read')
    width, thumb_w, auto_max = int(a.get('width', 3000)), int(a.get('thumb_width', 0)), int(a.get('auto_max', 6))
    if not 50 <= width <= 3000 or (thumb_w and not 50 <= thumb_w <= 3000):
        raise ValueError('width y thumb_width entre 50 y 3000')
    try:
        import pypdfium2 as pdfium
    except ImportError:
        print('pypdfium2 no instalado', file=sys.stderr)
        sys.exit(3)
    from PIL import Image
    os.makedirs(out, exist_ok=True)
    if os.path.realpath(out) != out:
        raise ValueError('Directorio de salida redirigido (junction): rechazado')
    pdf = pdfium.PdfDocument(a['path'])
    try:
        n = len(pdf)
        rows, done = [], set()

        def render(k, w, prefix, thumb):
            page = pdf[k - 1]
            try:
                pw, _ = page.get_size()
                img = page.render(scale=w / pw).to_pil().convert('RGB')
            finally:
                page.close()
            shown_w, shown_h = img.width * pw / w, img.height * pw / w   # the page as shown (rotation applied), in pt
            if img.width != w:
                img = img.resize((w, max(1, round(w * img.height / img.width))), Image.Resampling.LANCZOS)
            path = os.path.join(out, f'{prefix}{k}.png')
            img.save(path, 'PNG', compress_level=1)
            row = dict(page=k, path=path, width=img.width, height=img.height, width_mm=round(shown_w * 25.4 / 72, 2), height_mm=round(shown_h * 25.4 / 72, 2))
            if thumb:
                row['thumb'] = True
            rows.append(row)

        for k in page_list(a.get('pages', 'auto'), n, auto_max):
            if 1 <= k <= n and k not in done:
                done.add(k); render(k, width, 'p', False)
        if thumb_w and (n > auto_max or a.get('pages', 'auto') != 'auto'):
            for k in range(1, n + 1):
                if k not in done:
                    render(k, thumb_w, 't', True)
        return dict(renders=rows, page_count=n, renderer='pdfium')
    finally:
        pdf.close()


if __name__ == '__main__':
    try:
        print(json.dumps(main(json.loads(sys.argv[1])), ensure_ascii=True))
    except SystemExit:
        raise
    except Exception as e:
        print(str(e), file=sys.stderr)
        sys.exit(1)
