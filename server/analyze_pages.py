"""v3.29 analyze speed: every image step after the page renders in ONE Python process (Pillow loads once, ~0.6 s per
process before): grow each view region to its strokes (view_grow), crop each view, enhance pages without views or scanned
(image_enhance) and build the contact sheets (contact_sheet). Each job fails on its own and says why; prints JSON."""
import json, math, os, sys, uuid
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # -P leaves the script folder out; these are its siblings
from PIL import Image
import view_grow, image_enhance, contact_sheet


def crop_view(img, box, width, out):
    t = img.crop(tuple(box))
    height = max(1, round(width * t.height / t.width))
    if height > 12000:
        raise ValueError('Recorte demasiado alto')
    t = t.resize((width, height), Image.Resampling.LANCZOS)
    path = os.path.join(out, f'{uuid.uuid4()}.png')
    t.save(path, 'PNG', compress_level=1)
    return path


def job(j, out):
    res = dict(page=j['page'])
    img = Image.open(j['image']).convert('RGB')
    target = int(j.get('target_width') or 0)
    if target and img.width != target:
        # WinRT scales DestinationWidth by the display DPI (3750 px at 125 %); scans are read at 2000 px like before v3.29
        img = img.resize((target, max(1, round(target * img.height / img.width))), Image.Resampling.LANCZOS)
        img.save(j['image'], 'PNG', compress_level=1)
    k = img.width / float(j['page_mm'][0])
    res.update(px_per_mm=k, width_px=img.width, height_px=img.height)
    if j.get('regions_mm'):
        regs = [[max(0, math.floor(r[0] * k)), max(0, math.floor(r[1] * k)), min(img.width, math.ceil(r[2] * k)), min(img.height, math.ceil(r[3] * k))]
                for r in j['regions_mm']]
        try:
            regs = view_grow.grow(img, regs)['regions_px']
        except Exception as e:
            res['grow_error'] = str(e) or type(e).__name__
        res['regions_px'] = regs
        res['crops'] = [crop_view(img, r, int(j['width']), out) for r in regs]
    if j.get('enhance'):
        try:
            res['enhance'] = image_enhance.main(dict(path=j['image'], out=out, width=j['width'], tiles=j.get('tiles') or 0, crop=j.get('crop', True)))
        except Exception as e:
            res['enhance_error'] = str(e) or type(e).__name__
    return res


def safe_job(j, out):
    try:
        return job(j, out)
    except Exception as e:
        return dict(page=j.get('page'), error=str(e) or type(e).__name__)


def main(a):
    out = a['out']
    todo = a.get('jobs', [])
    # pages and the contact sheets in threads: resize, filters and PNG coding run in Pillow's C code without the GIL
    with ThreadPoolExecutor(max_workers=max(1, min(4, len(todo) + 1))) as pool:
        futures = [pool.submit(safe_job, j, out) for j in todo]
        sheet_f = pool.submit(contact_sheet.main, dict(a['contact'], out=out)) if a.get('contact') else None
        jobs = [f.result() for f in futures]
        sheets, sheet_error = [], None
        if sheet_f:
            try:
                sheets = sheet_f.result()['sheets']
            except Exception as e:
                sheet_error = str(e) or type(e).__name__
    return dict(jobs=jobs, contact_sheets=sheets, contact_error=sheet_error)


if __name__ == '__main__':
    try:
        print(json.dumps(main(json.loads(sys.argv[1])), ensure_ascii=True))
    except Exception as e:
        print(str(e), file=sys.stderr)
        sys.exit(1)
