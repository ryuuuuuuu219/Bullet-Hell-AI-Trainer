"""Read-only CSV gravity preview. Coordinates and speeds are battle U and U/s."""
import argparse
import csv
import html
import json
import math
from pathlib import Path


def gravity_at(planets, position):
    gx = gy = 0.0
    for p in planets:
        dx, dy = p['center']['x'] - position[0], p['center']['y'] - position[1]
        r = math.hypot(dx, dy)
        if r == 0 or p['gravitySpeed'] == 0:
            continue
        strength = p['gravitySpeed'] * p['radius'] / max(r, p['radius'])
        gx += dx / r * strength
        gy += dy / r * strength
    return gx, gy


def sample(planets, position):
    g = gravity_at(planets, position)
    strength = math.hypot(*g)
    return dict(position=list(position), vector=list(g), strength=strength, warning=strength >= 100)


def read_planets(path, stage_id):
    result = []
    with open(path, encoding='utf-8-sig', newline='') as f:
        for row in csv.DictReader(f):
            if row['stageId'] != stage_id:
                continue
            p = dict(center=json.loads(row['center']), radius=float(row['radius']), gravitySpeed=float(row['gravitySpeed']))
            values = [p['center']['x'], p['center']['y'], p['radius'], p['gravitySpeed']]
            if not all(math.isfinite(v) for v in values) or p['radius'] <= 0 or p['gravitySpeed'] < 0:
                raise ValueError('Invalid planet fields')
            result.append(p)
    return result


def preview(planets, cores, half_extent, count):
    if not math.isfinite(half_extent) or half_extent <= 0 or count < 2:
        raise ValueError('Positive half extent and at least two grid points required')
    grid = [sample(planets, (-half_extent + 2 * half_extent * x / (count - 1),
                             -half_extent + 2 * half_extent * y / (count - 1)))
            for y in range(count) for x in range(count)]
    initial = [dict(id=c['id'], **sample(planets, (c['x'], c['y']))) for c in cores]
    contacts = [dict(core=c['id'], planet=i, inside=math.hypot(c['x']-p['center']['x'], c['y']-p['center']['y']) < p['radius'])
                for c in cores for i, p in enumerate(planets)
                if math.hypot(c['x']-p['center']['x'], c['y']-p['center']['y']) <= p['radius']]
    collisions = [[i, j] for i, p in enumerate(planets) for j, q in enumerate(planets) if i < j
                  and math.hypot(p['center']['x']-q['center']['x'], p['center']['y']-q['center']['y']) <= p['radius']+q['radius']]
    return dict(grid=grid, cores=initial, coreContacts=contacts, planetContacts=collisions,
                caveat='Grid sampling is not a mathematical safety proof. Warnings do not reject imports.')


def write_svg(path, planets, report, extent):
    scale = 700 / (2 * extent)
    def xy(p):
        return 50 + (p[0]+extent)*scale, 50 + (extent-p[1])*scale
    parts = ['<svg xmlns="http://www.w3.org/2000/svg" width="800" height="840" viewBox="0 0 800 840">',
             '<rect width="800" height="840" fill="white"/>',
             '<text x="50" y="25">Battle U | red: gravity &gt;= 100 U/s | arrows: direction</text>',
             '<defs><clipPath id="area"><rect x="50" y="50" width="700" height="700"/></clipPath></defs>',
             '<g clip-path="url(#area)">']
    for p in planets:
        x, y = xy((p['center']['x'], p['center']['y']))
        parts.append(f'<circle cx="{x}" cy="{y}" r="{p["radius"]*scale}" fill="#eee" stroke="#777"/>')
    for s in report['grid'] + report['cores']:
        x, y = xy(s['position'])
        color = '#d22' if s['warning'] else '#268'
        title = html.escape(f'{s.get("id", "grid")} P={s["position"]} G={s["vector"]} |G|={s["strength"]:.6g} U/s')
        parts.append(f'<g><title>{title}</title><circle cx="{x}" cy="{y}" r="{5 if "id" in s else 2}" fill="{color}"/>')
        if s['strength'] > 0:
            dx, dy = s['vector'][0]/s['strength']*10, -s['vector'][1]/s['strength']*10
            parts.append(f'<path d="M {x} {y} l {dx} {dy} m {-dx*.3-dy*.2} {-dy*.3+dx*.2} l {dx*.3+dy*.2} {dy*.3-dx*.2} l {-dx*.3+dy*.2} {-dy*.3-dx*.2}" fill="none" stroke="{color}"/>')
        parts.append('</g>')
    parts.extend(['</g><rect x="50" y="50" width="700" height="700" fill="none" stroke="black"/>',
                  '<text x="50" y="785">Hover points for vectors and strength. Grid sampling is not a safety proof.</text>',
                  f'<text x="50" y="810">Core contacts: {len(report["coreContacts"])} | Planet contacts: {len(report["planetContacts"])}</text></svg>'])
    Path(path).write_text('\n'.join(parts), encoding='utf-8')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('planets', help='CSV: stageId,center (JSON x/y),radius,gravitySpeed')
    parser.add_argument('--stage', required=True)
    parser.add_argument('--half-extent', type=float, required=True)
    parser.add_argument('--cores', help='Optional CSV: stageId,id,x,y (absolute core coordinates)')
    parser.add_argument('--grid', type=int, default=31)
    parser.add_argument('--output', required=True, help='Output prefix for .json and .svg')
    args = parser.parse_args()
    planets = read_planets(args.planets, args.stage)
    cores = []
    if args.cores:
        with open(args.cores, encoding='utf-8-sig', newline='') as f:
            cores = [dict(id=r['id'], x=float(r['x']), y=float(r['y'])) for r in csv.DictReader(f) if r['stageId'] == args.stage]
        if any(not math.isfinite(c[k]) for c in cores for k in ('x', 'y')):
            raise ValueError('Invalid core coordinates')
    report = preview(planets, cores, args.half_extent, args.grid)
    Path(args.output + '.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    write_svg(args.output + '.svg', planets, report, args.half_extent)
    print(f'{args.stage}: {sum(s["warning"] for s in report["grid"])} grid warnings; {sum(s["warning"] for s in report["cores"])} core warnings')


if __name__ == '__main__':
    main()
