import csv
import json
import math
from pathlib import Path
import tempfile
import unittest
from planet_gravity import gravity_at, sample, preview, read_planets, write_svg


def planet(x=0, y=0, r=10, g=100):
    return dict(center=dict(x=x, y=y), radius=r, gravitySpeed=g)


class GravityTests(unittest.TestCase):
    def test_distance_and_center(self):
        for r, expected in [(0, 0), (1e-8, -100), (5, -100), (10, -100), (20, -50), (50, -20), (100, -10)]:
            self.assertEqual(gravity_at([planet()], (r, 0)), (expected, 0))
        self.assertEqual(gravity_at([planet(g=0)], (1, 2)), (0, 0))
        self.assertEqual(gravity_at([], (1, 2)), (0, 0))

    def test_vectors_and_threshold(self):
        self.assertEqual(gravity_at([planet(x=20), planet(x=-20)], (0, 0)), (0, 0))
        self.assertEqual(gravity_at([planet(x=20), planet(x=20)], (0, 0)), (100, 0))
        self.assertEqual(gravity_at([planet(x=20), planet(y=20)], (0, 0)), (50, 50))
        self.assertTrue(sample([planet()], (10, 0))['warning'])
        self.assertFalse(sample([planet()], (10.00001, 0))['warning'])

    def test_contacts_independent_of_gravity(self):
        data = preview([planet(g=0), planet(x=20, g=0)], [dict(id='enemy', x=10, y=0)], 10, 3)
        self.assertFalse(data['cores'][0]['warning'])
        self.assertEqual(len(data['coreContacts']), 2)
        self.assertTrue(all(not c['inside'] for c in data['coreContacts']))
        self.assertEqual(data['planetContacts'], [[0, 1]])
        self.assertEqual(len(data['grid']), 9)

    def test_csv_and_svg(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d)/'planets.csv'
            with path.open('w', encoding='utf-8-sig', newline='') as f:
                w = csv.DictWriter(f, fieldnames=['stageId', 'center', 'radius', 'gravitySpeed'])
                w.writeheader()
                for stage in ['A', 'B']:
                    w.writerow(dict(stageId=stage, center='{"x":20,"y":0}', radius=10, gravitySpeed=100))
            before = path.read_bytes()
            planets = read_planets(path, 'A')
            self.assertEqual(len(planets), 1)
            # The center lies outside the preview bounds, but still contributes.
            self.assertEqual(gravity_at(planets, (0, 0)), (50, 0))
            report = preview(planets, [], 10, 3)
            write_svg(Path(d)/'preview.svg', planets, report, 10)
            import xml.etree.ElementTree as ET
            ET.parse(Path(d)/'preview.svg')
            self.assertEqual(path.read_bytes(), before)


if __name__ == '__main__':
    unittest.main()
