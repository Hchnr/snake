import importlib.util
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('preview_manifest', ROOT / 'scripts/preview_manifest.py')
manifest = importlib.util.module_from_spec(spec)
spec.loader.exec_module(manifest)


class ManifestTests(unittest.TestCase):
    def test_tree_digest_depends_on_paths_and_content(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / 'a').write_bytes(b'one')
            before = manifest.tree_sha256(root)
            self.assertEqual(before, manifest.tree_sha256(root))
            (root / 'a').rename(root / 'b')
            self.assertNotEqual(before, manifest.tree_sha256(root))
            (root / 'b').rename(root / 'a')
            (root / 'a').write_bytes(b'two')
            self.assertNotEqual(before, manifest.tree_sha256(root))

    @unittest.skipUnless(shutil.which('git'), 'git is unavailable')
    def test_git_state_is_best_effort_and_includes_untracked_files(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.assertEqual(manifest.git_start_state(root), (None, None))
            subprocess.run(['git', 'init', '-q', str(root)], check=True)
            (root / 'tracked').write_text('original')
            subprocess.run(['git', '-C', str(root), 'add', 'tracked'], check=True)
            subprocess.run(['git', '-C', str(root), '-c', 'user.name=Fixture', '-c', 'user.email=fixture@example.invalid', '-c', 'commit.gpgsign=false',
                            'commit', '-qm', 'fixture'], check=True)
            head, dirty = manifest.git_start_state(root)
            self.assertRegex(head, r'^[0-9a-f]{40,64}$')
            self.assertFalse(dirty)
            (root / 'untracked').write_text('change')
            self.assertEqual(manifest.git_start_state(root), (head, True))


if __name__ == '__main__':
    unittest.main()
