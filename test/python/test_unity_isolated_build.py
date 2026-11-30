import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]


class RepositoryConfigurationTests(unittest.TestCase):
    def test_checked_in_player_configuration_is_offline(self):
        config = json.loads((ROOT / 'unity/Assets/Resources/GameConfig.json').read_text())
        self.assertEqual(config.get('serverUrl'), '')
        self.assertEqual(config.get('apiUrl'), '')
        self.assertFalse(config.get('allowDevLogin'))
        self.assertFalse(config.get('allowReferenceSkinPreview'))


class IsolatedBuildTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        (self.root / 'scripts').mkdir()
        shutil.copy2(ROOT / 'scripts/build-unity-isolated.py', self.root / 'scripts/build-unity-isolated.py')
        shutil.copy2(ROOT / 'scripts/stage_music_candidate.py', self.root / 'scripts/stage_music_candidate.py')
        for name in ('Assets/Resources', 'Assets/Editor/ReferenceSkins', 'Packages', 'ProjectSettings'):
            (self.root / 'unity' / name).mkdir(parents=True, exist_ok=True)
        (self.root / 'unity/Assets/Editor/ReferenceSkins/local.png').write_bytes(b'fixture')
        music = self.root / 'unity/Assets/Resources/Music'; music.mkdir()
        (music / 'Battle.wav').write_bytes(b'original')
        (music / 'Battle.wav.meta').write_text('guid: existing')
        candidate = self.root / 'docs/audio-candidates'; candidate.mkdir(parents=True)
        (candidate / 'flowerbed-fields-loop-26s.ogg').write_bytes(b'candidate')
        self.config = self.root / 'unity/Assets/Resources/GameConfig.json'
        self.config.write_text(json.dumps({'serverUrl': 'ws://local', 'apiUrl': 'http://local', 'allowDevLogin': True}))
        self.editor = self.root / 'fake-editor'
        self.editor.write_text('#!' + sys.executable + '''
import json, os, pathlib, sys
project = pathlib.Path(sys.argv[sys.argv.index('-projectPath') + 1])
pathlib.Path(os.environ['SNAKE_TEST_CAPTURE']).write_text(json.dumps({
    'args': sys.argv[1:],
    'config': json.loads((project / 'Assets/Resources/GameConfig.json').read_text()),
    'reference': (project / 'Assets/Editor/ReferenceSkins/local.png').exists(),
    'candidateMusic': (project / 'Assets/Resources/Music/Battle.ogg').is_file(),
    'originalMusic': (project / 'Assets/Resources/Music/Battle.wav').is_file()
}))
pathlib.Path(os.environ['SNAKE_BUILD_STAMP']).write_text('ok')
''')
        self.editor.chmod(0o755)

    def tearDown(self):
        self.temp.cleanup()

    def test_guard_comparison_requires_offline_and_exclusive_flags(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out'), '--guard-comparison-preview']
        self.assertNotEqual(subprocess.run(base, capture_output=True).returncode, 0)
        self.assertNotEqual(subprocess.run(base + ['--offline-practice', '--fixed-pve-preview'], capture_output=True).returncode, 0)
        capture = self.root / 'guard-comparison.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(base + ['--offline-practice', '--no-graphics'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        config = json.loads(capture.read_text())['config']
        self.assertTrue(config['experimentalGuardComparison'])
        self.assertEqual(config['apiUrl'], '')
        self.assertFalse(config['allowDevLogin'])
        self.assertFalse(config['experimentalBiteGuard'])

    def test_candidate_music_requires_offline_and_stays_in_copy(self):
        command = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl',
                   '--output', str(self.root / 'out'), '--candidate-battle-music']
        rejected = subprocess.run(command, capture_output=True, text=True)
        self.assertIn('requires --offline-practice', rejected.stderr)
        capture = self.root / 'candidate.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(command + ['--offline-practice'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        data = json.loads(capture.read_text())
        self.assertTrue(data['candidateMusic'])
        self.assertFalse(data['originalMusic'])
        self.assertEqual((self.root / 'unity/Assets/Resources/Music/Battle.wav').read_bytes(), b'original')

    def test_local_growth_requires_isolated_strength_and_does_not_modify_source(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out'), '--local-growth-preview']
        for extra in ([], ['--offline-practice'], ['--offline-practice', '--strength-pve-preview', '--bite-guard-preview'],
                      ['--offline-practice', '--strength-pve-preview', '--opportunity-spawn-preview']):
            self.assertNotEqual(subprocess.run(base + extra, capture_output=True).returncode, 0)
        capture = self.root / 'growth.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(base + ['--offline-practice', '--strength-pve-preview'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        config = json.loads(capture.read_text())['config']
        self.assertTrue(config['experimentalLocalGrowth'])
        self.assertFalse(config['experimentalBiteGuard'])
        self.assertEqual(config['apiUrl'], '')
        self.assertNotIn('experimentalLocalGrowth', json.loads(self.config.read_text()))

    def test_multi_opening_requires_isolation(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out'), '--multi-opening-preview']
        for extra in ([], ['--strength-pve-preview'], ['--offline-practice', '--strength-pve-preview', '--bite-guard-preview'],
                      ['--offline-practice', '--strength-pve-preview', '--opportunity-spawn-preview']):
            self.assertNotEqual(subprocess.run(base + extra, capture_output=True).returncode, 0)
        capture = self.root / 'multi.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(base + ['--offline-practice', '--strength-pve-preview'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        config = json.loads(capture.read_text())['config']
        self.assertTrue(config['experimentalMultiOpening'])
        self.assertFalse(config['experimentalOpportunitySpawn'])
        self.assertNotIn('experimentalMultiOpening', json.loads(self.config.read_text()))

    def test_combined_opening_growth_is_offline(self):
        capture = self.root / 'combined.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run([sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl',
            '--output', str(self.root / 'out'), '--offline-practice', '--strength-pve-preview',
            '--local-growth-preview', '--multi-opening-preview'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        config = json.loads(capture.read_text())['config']
        self.assertTrue(config['experimentalLocalGrowth'] and config['experimentalMultiOpening'])
        self.assertEqual(config['apiUrl'], '')
        self.assertNotIn('experimentalLocalGrowth', json.loads(self.config.read_text()))

    def test_protected_bite_requires_combined_offline_preview(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out'), '--protected-bite-preview']
        for extra in ([], ['--offline-practice', '--strength-pve-preview'],
                      ['--offline-practice', '--strength-pve-preview', '--local-growth-preview'],
                      ['--offline-practice', '--strength-pve-preview', '--multi-opening-preview']):
            self.assertNotEqual(subprocess.run(base + extra, capture_output=True).returncode, 0)
        capture = self.root / 'protected.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(base + ['--offline-practice', '--strength-pve-preview', '--local-growth-preview', '--multi-opening-preview'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertTrue(json.loads(capture.read_text())['config']['experimentalProtectedBite'])
        self.assertNotIn('experimentalProtectedBite', json.loads(self.config.read_text()))

    def test_fixed_preview_requires_offline_practice(self):
        result = subprocess.run([sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl',
                                 '--output', str(self.root / 'out'), '--fixed-pve-preview'], capture_output=True, text=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('requires --offline-practice', result.stderr)

    def test_headless_fixed_preview_is_offline_and_does_not_modify_source(self):
        capture = self.root / 'capture.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run([sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl',
                                 '--output', str(self.root / 'out'), '--offline-practice', '--fixed-pve-preview', '--no-graphics'],
                                env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        data = json.loads(capture.read_text())
        self.assertIn('-nographics', data['args'])
        self.assertEqual(data['config']['apiUrl'], '')
        self.assertEqual(data['config']['serverUrl'], '')
        self.assertFalse(data['config']['allowDevLogin'])
        self.assertTrue(data['config']['experimentalFixedPve'])
        self.assertFalse(data['reference'])
        self.assertEqual(json.loads(self.config.read_text())['apiUrl'], 'http://local')

    def test_local_strength_requires_isolation_and_excludes_other_modes(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out')]
        option = ['--local-strength-pve-api', 'http://127.0.0.1:2568']
        for extra in ([], ['--offline-practice', '--fixed-pve-preview'],
                      ['--offline-practice', '--strength-pve-preview'], ['--offline-practice', '--comparison-preview'],
                      ['--offline-practice', '--fixed-pve-local-api', 'http://127.0.0.1:2569']):
            with self.subTest(extra=extra):
                result = subprocess.run(base + option + extra, capture_output=True, text=True)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn('--local-strength-pve-api requires', result.stderr)

    def test_local_strength_rejects_non_loopback_or_non_origin_addresses(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out'), '--offline-practice', '--local-strength-pve-api']
        for address in ('http://localhost:2568', 'https://127.0.0.1:2568', 'http://127.0.0.2:2568',
                        'http://user@127.0.0.1:2568', 'http://127.0.0.1:2568/path',
                        'http://127.0.0.1:2568/?x=1', 'http://127.0.0.1:2568/#x', 'http://127.0.0.1', 'http://127.0.0.1:70000'):
            with self.subTest(address=address):
                result = subprocess.run(base + [address], capture_output=True, text=True)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn('must be http://127.0.0.1:PORT', result.stderr)

    def test_local_strength_config_is_explicit_and_does_not_modify_source(self):
        capture = self.root / 'capture-local.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run([sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl',
                                 '--output', str(self.root / 'out'), '--offline-practice', '--no-graphics',
                                 '--local-strength-pve-api', 'http://127.0.0.1:2568'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        data = json.loads(capture.read_text())
        self.assertEqual(data['config']['apiUrl'], 'http://127.0.0.1:2568')
        self.assertEqual(data['config']['serverUrl'], '')
        self.assertTrue(data['config']['allowDevLogin'])
        self.assertTrue(data['config']['experimentalLocalStrengthPveServer'])
        self.assertFalse(data['config']['experimentalLocalStrengthPveV16'])
        self.assertFalse(data['config']['experimentalLocalStrengthPveV17'])
        for key in ('experimentalFixedPve', 'experimentalStrengthPve', 'experimentalFixedPveServer', 'experimentalStrengthPveServer', 'experimentalComparison'):
            self.assertFalse(data['config'][key], key)
        self.assertFalse(data['reference'])
        self.assertIn('-nographics', data['args'])
        self.assertEqual(json.loads(self.config.read_text())['apiUrl'], 'http://local')

    def test_local_v16_requires_verifier_and_sets_only_copied_config(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out')]
        invalid = subprocess.run(base + ['--offline-practice', '--local-strength-pve-v16'], capture_output=True, text=True)
        self.assertNotEqual(invalid.returncode, 0)
        self.assertIn('requires --local-strength-pve-api', invalid.stderr)
        capture = self.root / 'capture-v16.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(base + ['--offline-practice', '--local-strength-pve-api', 'http://127.0.0.1:2568',
                                        '--local-strength-pve-v16'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        config = json.loads(capture.read_text())['config']
        self.assertTrue(config['experimentalLocalStrengthPveServer'])
        self.assertTrue(config['experimentalLocalStrengthPveV16'])
        self.assertNotIn('experimentalLocalStrengthPveV16', json.loads(self.config.read_text()))

    def test_local_v17_requires_exclusive_verifier_and_is_confined_to_copy(self):
        base = [sys.executable, str(self.root / 'scripts/build-unity-isolated.py'), 'webgl', '--output', str(self.root / 'out'), '--offline-practice']
        invalid = subprocess.run(base + ['--local-strength-pve-v17'], capture_output=True, text=True)
        self.assertNotEqual(invalid.returncode, 0)
        self.assertIn('requires --local-strength-pve-api', invalid.stderr)
        api = ['--local-strength-pve-api', 'http://127.0.0.1:2568']
        invalid = subprocess.run(base + api + ['--local-strength-pve-v16', '--local-strength-pve-v17'], capture_output=True, text=True)
        self.assertNotEqual(invalid.returncode, 0)
        self.assertIn('choose only one', invalid.stderr)
        capture = self.root / 'capture-v17.json'
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        result = subprocess.run(base + api + ['--local-strength-pve-v17'], env=env, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        config = json.loads(capture.read_text())['config']
        self.assertTrue(config['experimentalLocalStrengthPveServer'])
        self.assertTrue(config['experimentalLocalStrengthPveV17'])
        self.assertFalse(config['experimentalLocalStrengthPveV16'])
        self.assertNotIn('experimentalLocalStrengthPveV17', json.loads(self.config.read_text()))


if __name__ == '__main__':
    unittest.main()
