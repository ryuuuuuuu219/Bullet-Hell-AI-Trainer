"""Compare actual Unity output, export preview CSVs, and report existing stage warnings."""
import argparse
import csv
import json
import math
from pathlib import Path
from planet_gravity import gravity_at


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('unity_json')
    parser.add_argument('--output', required=True, help='Directory for read-only exported CSVs and report')
    args = parser.parse_args()
    data = json.loads(Path(args.unity_json).read_text(encoding='utf-8-sig'))
    out = Path(args.output)
    out.mkdir(parents=True, exist_ok=True)
    total = 0
    max_error = 0
    stages = []
    with (out/'planets.csv').open('w', encoding='utf-8', newline='') as pf, (out/'cores.csv').open('w', encoding='utf-8', newline='') as cf:
        pw = csv.writer(pf); pw.writerow(['stageId', 'center', 'radius', 'gravitySpeed'])
        cw = csv.writer(cf); cw.writerow(['stageId', 'id', 'x', 'y'])
        for case in data['cases']:
            core_warnings = grid_warnings = 0
            peak = 0
            for p in case['points']:
                expected = gravity_at(case['planets'], (p['position']['x'], p['position']['y']))
                for actual, value in zip((p['vector']['x'], p['vector']['y']), expected):
                    error = abs(actual-value)
                    max_error = max(max_error, error)
                    if not math.isclose(actual, value, rel_tol=2e-5, abs_tol=0.002):
                        raise AssertionError((case['id'], p['id'], actual, value))
                total += 1
                strength = math.hypot(*expected)
                peak = max(peak, strength)
                if p['id'] == 'grid':
                    grid_warnings += strength >= 100
                else:
                    core_warnings += strength >= 100
                    if case['halfExtent'] > 0:
                        cw.writerow([case['id'], p['id'], p['position']['x'], p['position']['y']])
            if case['halfExtent'] > 0:
                for p in case['planets']:
                    pw.writerow([case['id'], json.dumps(p['center']), p['radius'], p['gravitySpeed']])
                stages.append(dict(stageId=case['id'], halfExtent=case['halfExtent'], planetCount=len(case['planets']),
                                   coreWarnings=core_warnings, gridWarnings=grid_warnings, sampledPeak=peak))
    report = dict(comparedPoints=total, maxComponentError=max_error, absoluteTolerance=0.002, relativeTolerance=2e-5,
                  stages=stages, note='21x21 grid; sampled warnings, not safety proof. No source asset values changed.')
    (out/'report.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(f'UNITY_PYTHON_GRAVITY_PASS points={total} max_component_error={max_error:.9g}')
    print(f'Stages={len(stages)}; stages with core warnings={sum(s["coreWarnings"] > 0 for s in stages)}')
    print(f'IP stages with core warnings={sum(s["stageId"].startswith("IP") and s["coreWarnings"] > 0 for s in stages)}')


if __name__ == '__main__':
    main()
