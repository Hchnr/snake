import hashlib
import pathlib
import sys
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'scripts'))
from stage_music_candidate import stage_battle_candidate


class StageMusicCandidateTest(unittest.TestCase):
    def test_staging_replaces_only_the_temporary_battle_asset(self):
        with tempfile.TemporaryDirectory() as directory:
            project = pathlib.Path(directory) / 'project'
            music = project / 'Assets/Resources/Music'
            music.mkdir(parents=True)
            (music / 'Battle.wav').write_bytes(b'original')
            (music / 'Battle.wav.meta').write_text('guid: preserved\n')
            (music / 'Home.wav').write_bytes(b'home')
            stage_battle_candidate(ROOT, project)
            self.assertFalse((music / 'Battle.wav').exists())
            self.assertFalse((music / 'Battle.wav.meta').exists())
            self.assertEqual((music / 'Battle.ogg.meta').read_text(), 'guid: preserved\n')
            self.assertEqual((music / 'Home.wav').read_bytes(), b'home')
            self.assertEqual(hashlib.sha256((music / 'Battle.ogg').read_bytes()).hexdigest(),
                             '541673c3e20218add8e46a52c20946a644ef0ec091ea0812dc76428aa02ca713')
            with self.assertRaises(ValueError):
                stage_battle_candidate(ROOT, project)
            self.assertEqual((music / 'Home.wav').read_bytes(), b'home')

    def test_conflict_leaves_original_alone(self):
        with tempfile.TemporaryDirectory() as directory:
            project = pathlib.Path(directory)
            music = project / 'Assets/Resources/Music'
            music.mkdir(parents=True)
            (music / 'Battle.wav').write_bytes(b'original')
            (music / 'Battle.wav.meta').write_text('original metadata')
            (music / 'Battle.ogg').write_bytes(b'conflict')
            with self.assertRaises(ValueError):
                stage_battle_candidate(ROOT, project)
            self.assertEqual((music / 'Battle.wav').read_bytes(), b'original')
            self.assertEqual((music / 'Battle.ogg').read_bytes(), b'conflict')


if __name__ == '__main__':
    unittest.main()
