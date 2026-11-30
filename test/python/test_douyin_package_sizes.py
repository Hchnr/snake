import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[2] / 'scripts/inspect-douyin-package.py'


class DouyinPackageSizesTest(unittest.TestCase):
    def test_separates_main_and_subpackages_and_rejects_overlap(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / 'game.json').write_text(json.dumps({'subpackages': [{'root': 'data/'}]}))
            (root / 'game.js').write_bytes(b'123')
            (root / 'data').mkdir()
            (root / 'data' / 'asset.bin').write_bytes(b'12345')
            result = subprocess.run([sys.executable, str(SCRIPT), str(root)], capture_output=True, text=True, check=True)
            report = json.loads(result.stdout)
            self.assertEqual(report['groups']['data']['raw_bytes'], 5)
            self.assertEqual(report['groups']['main']['files'], 2)
            self.assertEqual(report['total_raw_bytes'], 8 + (root / 'game.json').stat().st_size)
            (root / 'data' / 'nested').mkdir()
            (root / 'game.json').write_text(json.dumps({'subpackages': [{'root': 'data/'}, {'root': 'data/nested/'}]}))
            self.assertNotEqual(subprocess.run([sys.executable, str(SCRIPT), str(root)], capture_output=True).returncode, 0)


if __name__ == '__main__':
    unittest.main()
