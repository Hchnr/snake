import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]


class PreviewScriptTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        scripts = self.root / 'scripts'
        scripts.mkdir()
        for name in ('build-douyin-preview.py', 'preview_manifest.py', 'unity_defines.py', 'stage_music_candidate.py', 'DouyinPreviewBuild.cs'):
            shutil.copy2(ROOT / 'scripts' / name, scripts / name)
        unity = self.root / 'unity'
        for folder in ('Assets/Resources', 'Assets/Snake/Editor', 'Assets/Editor/ReferenceSkins',
                       'Assets/Plugins/ByteGame/com.bytedance.starksdk', 'Packages', 'ProjectSettings'):
            (unity / folder).mkdir(parents=True, exist_ok=True)
        (unity / 'Assets/Editor/ReferenceSkins/wenda.png').write_bytes(b'local reference fixture')
        music = unity / 'Assets/Resources/Music'; music.mkdir()
        (music / 'Battle.wav').write_bytes(b'original')
        (music / 'Battle.wav.meta').write_text('guid: existing')
        candidate = self.root / 'docs/audio-candidates'; candidate.mkdir(parents=True)
        (candidate / 'flowerbed-fields-loop-26s.ogg').write_bytes(b'candidate')
        (unity / 'Assets/Plugins/ByteGame/com.bytedance.starksdk/package.json').write_text('{}')
        (unity / 'Assets/Resources/GameConfig.json').write_text(json.dumps({
            'serverUrl': 'ws://localhost', 'apiUrl': 'http://localhost',
            'allowDevLogin': True, 'allowReferenceSkinPreview': True,
            'rewardedAdUnitId': 'local-ad-unit', 'unknownLocalField': 'local-secret-fixture'
        }))
        (unity / 'ProjectSettings/ProjectSettings.asset').write_text('  scriptingDefineSymbols: {}\n  scriptingBackend: {}\n')
        self.editor = self.root / 'fake-editor'
        self.editor.write_text('''#!''' + sys.executable + '''
import json, os, pathlib, sys
project = pathlib.Path(sys.argv[sys.argv.index('-projectPath') + 1])
if os.environ.get('SNAKE_TEST_FAIL') == '1':
    pathlib.Path(sys.argv[sys.argv.index('-logFile') + 1]).write_text('native failure fixture\\nfull diagnostic tail\\n')
    sys.exit(7)
capture = pathlib.Path(os.environ['SNAKE_TEST_CAPTURE'])
capture.write_text(json.dumps({
    'settings': (project / 'ProjectSettings/ProjectSettings.asset').read_text(),
    'config': json.loads((project / 'Assets/Resources/GameConfig.json').read_text()),
    'referencePresent': (project / 'Assets/Editor/ReferenceSkins/wenda.png').exists(),
    'referenceOptIn': os.environ['SNAKE_DOUYIN_REFERENCE_PREVIEW'],
    'noGraphics': '-nographics' in sys.argv,
    'candidateMusic': (project / 'Assets/Resources/Music/Battle.ogg').is_file(),
    'originalMusic': (project / 'Assets/Resources/Music/Battle.wav').is_file(),
    'guard': '#error Douyin preview' in (project / 'Assets/Snake/Editor/DouyinPreviewBuild.cs').read_text()
}))
artifact = pathlib.Path(os.environ['SNAKE_DOUYIN_PREVIEW_OUTPUT']) / 'tt-minigame'
artifact.mkdir(parents=True)
mode = os.environ.get('SNAKE_TEST_ARTIFACT', 'valid')
subpackages = [{'name': 'wasmcode', 'root': 'wasmcode/'}, {'name': 'data-package', 'root': 'data-package/'}]
for package in subpackages:
    (artifact / package['root']).mkdir()
    (artifact / package['root'] / 'game.js').write_text('')
if mode == 'bad_subpackages': subpackages = {}
if mode == 'bad_subpackage_entry': subpackages = ['bad']
if mode == 'missing_subpackage': subpackages = [{'root': 'missing/'}]
if mode == 'escaping_subpackage': subpackages = [{'root': '../'}]
if mode == 'absolute_subpackage': subpackages = [{'root': str(artifact.parent)}]
if mode == 'symlink_subpackage':
    (artifact / 'external-link').symlink_to(artifact.parent, target_is_directory=True)
    subpackages = [{'root': 'external-link/'}]
(artifact / 'game.json').write_text('{broken' if mode == 'bad_game_json' else
    json.dumps([] if mode == 'nonobject_game' else {'deviceOrientation': 'landscape' if mode == 'wrong_orientation' else 'portrait', 'subpackages': subpackages}))
(artifact / 'project.config.json').write_text('{broken' if mode == 'bad_config_json' else
    json.dumps([] if mode == 'nonobject_config' else {'appid': 'wrong' if mode == 'wrong_appid' else os.environ['SNAKE_DOUYIN_PREVIEW_APPID']}))
if mode != 'missing_entry':
    (artifact / 'game.js').write_text('' if mode == 'empty_entry' else '/* mini-game entry */')
if mode == 'outside_stamp':
    external = artifact.parent.parent / 'external-project'
    external.mkdir()
    (external / 'game.json').write_text(json.dumps({'deviceOrientation': 'portrait'}))
    (external / 'project.config.json').write_text(json.dumps({'appid': os.environ['SNAKE_DOUYIN_PREVIEW_APPID']}))
    (external / 'game.js').write_text('/* valid but stale */')
    artifact = external
pathlib.Path(os.environ['SNAKE_DOUYIN_PREVIEW_STAMP']).write_text(str(artifact))
''')
        self.editor.chmod(0o755)

    def tearDown(self):
        self.temp.cleanup()

    def build(self, include_reference=False, reference_3d=False, fixed_pve=False, no_graphics=False, graphics=False, strength=False, guard=False, guard_comparison=False, candidate_music=False, local_growth=False, multi_opening=False, protected_bite=False):
        capture = self.root / 'capture.json'
        output = self.root / ('internal' if include_reference else 'normal')
        command = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'),
                   '--appid', 'test-appid', '--output', str(output)]
        if protected_bite:
            command.append('--protected-bite-preview')
        if local_growth:
            command.append('--local-growth-preview')
        if multi_opening:
            command.append('--multi-opening-preview')
        if candidate_music:
            command.append('--candidate-battle-music')
        if include_reference:
            command.append('--include-reference-skins')
        if reference_3d:
            command.append('--reference-3d-preview')
        if fixed_pve:
            command.append('--fixed-pve-preview')
        if strength:
            command.append('--strength-pve-preview')
        if guard:
            command.append('--bite-guard-preview')
        if guard_comparison:
            command.append('--guard-comparison-preview')
        if no_graphics:
            command.append('--no-graphics')
        if graphics:
            command.append('--graphics')
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_CAPTURE': str(capture)}
        completed = subprocess.run(command, capture_output=True, text=True, env=env)
        self.assertEqual(completed.returncode, 0, completed.stdout + completed.stderr)
        return json.loads(capture.read_text())

    def test_default_is_offline_sdk_enabled_and_excludes_references(self):
        result = self.build()
        self.assertIn('WebGL: SNAKE_DOUYIN_TTSDK', result['settings'])
        self.assertTrue(result['guard'])
        self.assertEqual(result['config']['apiUrl'], '')
        self.assertEqual(result['config']['serverUrl'], '')
        self.assertEqual(result['config']['rewardedAdUnitId'], '')
        self.assertNotIn('unknownLocalField', result['config'])
        self.assertFalse(result['config']['allowDevLogin'])
        self.assertFalse(result['config']['experimentalFixedPve'])
        self.assertFalse(result['config']['experimentalBiteGuard'])
        self.assertFalse(result['config']['experimentalLocalGrowth'])
        self.assertFalse(result['config']['experimentalGuardComparison'])
        self.assertFalse(result['config']['allowReferenceSkinPreview'])
        self.assertFalse(result['config']['experimentalReference3D'])
        self.assertFalse(result['referencePresent'])
        self.assertEqual(result['referenceOptIn'], '0')
        self.assertTrue(result['noGraphics'])
        self.assertIn('scriptingDefineSymbols: {}', (self.root / 'unity/ProjectSettings/ProjectSettings.asset').read_text())

    def test_preview_provenance_is_outside_the_project_and_tracks_staged_content(self):
        self.build()
        output = self.root / 'normal'
        manifest = json.loads((output / 'snake-preview-build.json').read_text())
        self.assertEqual(manifest['schema'], 1)
        self.assertTrue(manifest['offline_preview'])
        self.assertTrue(manifest['no_graphics'])
        self.assertFalse(manifest['reference_skins'])
        self.assertRegex(manifest['staged_project_sha256'], r'^[0-9a-f]{64}$')
        self.assertRegex(manifest['exported_project_sha256'], r'^[0-9a-f]{64}$')
        self.assertFalse((output / 'tt-minigame' / 'snake-preview-build.json').exists())
        self.assertNotIn('local-secret-fixture', json.dumps(manifest))
        output.rename(self.root / 'first-output')
        (self.root / 'unity/Assets/Resources/new-asset.txt').write_text('changed staged content')
        self.build()
        changed = json.loads((output / 'snake-preview-build.json').read_text())
        self.assertNotEqual(manifest['staged_project_sha256'], changed['staged_project_sha256'])
        self.assertEqual(manifest['exported_project_sha256'], changed['exported_project_sha256'])

    def test_candidate_music_is_opt_in_and_recorded(self):
        baseline = self.build()
        self.assertTrue(baseline['originalMusic'])
        self.assertFalse(baseline['candidateMusic'])
        first = json.loads((self.root / 'normal/snake-preview-build.json').read_text())
        self.assertIsNone(first['battle_music_candidate'])
        (self.root / 'normal').rename(self.root / 'baseline')
        candidate = self.build(candidate_music=True)
        self.assertFalse(candidate['originalMusic'])
        self.assertTrue(candidate['candidateMusic'])
        second = json.loads((self.root / 'normal/snake-preview-build.json').read_text())
        self.assertEqual(second['battle_music_candidate'], 'flowerbed-fields-loop-26s')
        self.assertNotEqual(first['staged_project_sha256'], second['staged_project_sha256'])
        self.assertEqual((self.root / 'unity/Assets/Resources/Music/Battle.wav').read_bytes(), b'original')

    def test_local_growth_requires_offline_strength_and_is_recorded(self):
        result = self.build(strength=True, local_growth=True)
        self.assertTrue(result['config']['experimentalLocalGrowth'])
        self.assertFalse(result['config']['experimentalBiteGuard'])
        self.assertFalse(result['config']['experimentalOpportunitySpawn'])
        self.assertEqual(result['config']['apiUrl'], '')
        self.assertTrue(json.loads((self.root / 'normal/snake-preview-build.json').read_text())['local_growth_preview'])
        base = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'), '--appid', 'test-appid',
                '--output', str(self.root / 'conflict'), '--local-growth-preview']
        for extra in ([], ['--strength-pve-preview', '--bite-guard-preview'], ['--strength-pve-preview', '--opportunity-spawn-preview']):
            self.assertNotEqual(subprocess.run(base + extra, capture_output=True).returncode, 0)

    def test_multi_opening_requires_offline_strength_and_is_recorded(self):
        result = self.build(strength=True, multi_opening=True)
        self.assertTrue(result['config']['experimentalMultiOpening'])
        self.assertFalse(result['config']['experimentalOpportunitySpawn'])
        self.assertTrue(json.loads((self.root / 'normal/snake-preview-build.json').read_text())['multi_opening_preview'])
        base = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'), '--appid', 'test-appid',
                '--output', str(self.root / 'conflict'), '--multi-opening-preview']
        for extra in ([], ['--strength-pve-preview', '--bite-guard-preview'],
                      ['--strength-pve-preview', '--opportunity-spawn-preview']):
            self.assertNotEqual(subprocess.run(base + extra, capture_output=True).returncode, 0)

    def test_combined_opening_growth_is_explicit_and_recorded(self):
        result = self.build(strength=True, local_growth=True, multi_opening=True)
        self.assertTrue(result['config']['experimentalMultiOpening'])
        self.assertTrue(result['config']['experimentalLocalGrowth'])
        manifest = json.loads((self.root / 'normal/snake-preview-build.json').read_text())
        self.assertTrue(manifest['multi_opening_preview'] and manifest['local_growth_preview'])
        self.assertEqual(result['config']['apiUrl'], '')

    def test_protected_bite_requires_combined_offline_preview(self):
        result = self.build(strength=True, local_growth=True, multi_opening=True, protected_bite=True)
        self.assertTrue(result['config']['experimentalProtectedBite'])
        self.assertTrue(json.loads((self.root / 'normal/snake-preview-build.json').read_text())['protected_bite_preview'])
        base = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'), '--appid', 'test-appid',
                '--output', str(self.root / 'conflict'), '--protected-bite-preview']
        for extra in ([], ['--strength-pve-preview'], ['--strength-pve-preview', '--local-growth-preview'],
                      ['--strength-pve-preview', '--multi-opening-preview']):
            self.assertNotEqual(subprocess.run(base + extra, capture_output=True).returncode, 0)

    def test_fixed_pve_preview_is_explicit_and_offline(self):
        result = self.build(fixed_pve=True)
        self.assertTrue(result['config']['experimentalFixedPve'])
        self.assertEqual(result['config']['apiUrl'], '')
        self.assertEqual(result['config']['serverUrl'], '')
        self.assertFalse(result['config']['allowDevLogin'])
        self.assertFalse(result['referencePresent'])

    def test_strength_preview_does_not_enable_guard_implicitly(self):
        result = self.build(strength=True)
        self.assertTrue(result['config']['experimentalStrengthPve'])
        self.assertFalse(result['config']['experimentalBiteGuard'])

    def test_guard_comparison_is_explicit_and_exclusive(self):
        config = self.build(guard_comparison=True)['config']
        self.assertTrue(config['experimentalGuardComparison'])
        self.assertFalse(config['experimentalBiteGuard'])
        self.assertFalse(config['allowDevLogin'])
        self.assertEqual(config['apiUrl'], '')
        command = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'), '--appid', 'test-appid',
                   '--output', str(self.root / 'conflict'), '--guard-comparison-preview', '--strength-pve-preview']
        self.assertNotEqual(subprocess.run(command, capture_output=True).returncode, 0)

    def test_guard_preview_requires_explicit_offline_strength_mode(self):
        result = self.build(strength=True, guard=True)
        config = result['config']
        self.assertTrue(config['experimentalFixedPve'])
        self.assertTrue(config['experimentalStrengthPve'])
        self.assertTrue(config['experimentalBiteGuard'])
        self.assertFalse(config['experimentalFixedPveServer'])
        self.assertFalse(config['experimentalLocalStrengthPveServer'])
        self.assertFalse(config['experimentalLocalStrengthPveV17'])
        self.assertFalse(config['allowDevLogin'])
        self.assertEqual(config['serverUrl'], '')
        self.assertEqual(config['apiUrl'], '')

    def test_guard_without_strength_is_rejected_before_build(self):
        command = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'),
                   '--appid', 'test-appid', '--output', str(self.root / 'bad'), '--bite-guard-preview']
        result = subprocess.run(command, capture_output=True, text=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn('--bite-guard-preview requires --strength-pve-preview', result.stderr)
        self.assertFalse((self.root / 'bad').exists())

    def test_reference_art_requires_explicit_internal_opt_in(self):
        result = self.build(include_reference=True)
        self.assertTrue(result['referencePresent'])
        self.assertTrue(result['config']['allowReferenceSkinPreview'])
        self.assertFalse(result['config']['experimentalReference3D'])
        self.assertEqual(result['referenceOptIn'], '1')
        self.assertIn('WebGL: SNAKE_DOUYIN_TTSDK', result['settings'])

    def test_reference_3d_requires_and_records_internal_opt_in(self):
        command = [sys.executable, str(self.root / 'scripts/build-douyin-preview.py'),
                   '--appid', 'test-appid', '--output', str(self.root / 'bad'), '--reference-3d-preview']
        rejected = subprocess.run(command, capture_output=True, text=True)
        self.assertNotEqual(rejected.returncode, 0)
        self.assertIn('--reference-3d-preview requires --include-reference-skins', rejected.stderr)
        result = self.build(include_reference=True, reference_3d=True)
        self.assertTrue(result['config']['experimentalReference3D'])
        manifest = json.loads((self.root / 'internal/snake-preview-build.json').read_text())
        self.assertTrue(manifest['reference_3d_preview'])

    def test_no_graphics_is_forwarded_to_unity(self):
        result = self.build(no_graphics=True)
        self.assertTrue(result['noGraphics'])
        self.assertFalse(result['referencePresent'])

    def test_failed_build_preserves_private_log(self):
        env = {**os.environ, 'UNITY_EDITOR': str(self.editor), 'SNAKE_TEST_FAIL': '1', 'TMPDIR': str(self.root)}
        completed = subprocess.run([sys.executable, str(self.root / 'scripts/build-douyin-preview.py'),
                                    '--appid', 'test-appid', '--output', str(self.root / 'failed')],
                                   capture_output=True, text=True, env=env)
        self.assertEqual(completed.returncode, 7)
        logs = list(self.root.glob('snake-douyin-failure-*.log'))
        self.assertEqual(len(logs), 1)
        self.assertIn('full diagnostic tail', logs[0].read_text())
        self.assertIn(str(logs[0]), completed.stderr)
        self.assertEqual(logs[0].stat().st_mode & 0o077, 0)

    def test_graphics_requires_explicit_opt_in(self):
        result = self.build(graphics=True)
        self.assertFalse(result['noGraphics'])

    def test_rejects_incomplete_or_wrong_preview_artifacts(self):
        for mode in ('missing_entry', 'empty_entry', 'bad_game_json', 'nonobject_game',
                     'wrong_orientation', 'bad_config_json', 'nonobject_config',
                     'wrong_appid', 'outside_stamp', 'bad_subpackages', 'bad_subpackage_entry',
                     'missing_subpackage', 'escaping_subpackage', 'absolute_subpackage',
                     'symlink_subpackage'):
            with self.subTest(mode=mode):
                env = {**os.environ, 'UNITY_EDITOR': str(self.editor),
                       'SNAKE_TEST_CAPTURE': str(self.root / (mode + '.json')),
                       'SNAKE_TEST_ARTIFACT': mode}
                result = subprocess.run([sys.executable, str(self.root / 'scripts/build-douyin-preview.py'),
                                         '--appid', 'test-appid', '--output', str(self.root / mode)],
                                        capture_output=True, text=True, env=env)
                self.assertNotEqual(result.returncode, 0, result.stdout + result.stderr)
                self.assertIn('TTSDK returned an invalid project:', result.stderr)
                self.assertNotIn('Douyin preview project:', result.stdout)

    def test_rejects_empty_or_padded_appid_before_build(self):
        for appid in ('', '  ', ' test-appid '):
            with self.subTest(appid=appid):
                env = {**os.environ, 'UNITY_EDITOR': str(self.editor),
                       'SNAKE_TEST_CAPTURE': str(self.root / 'capture.json')}
                result = subprocess.run([sys.executable, str(self.root / 'scripts/build-douyin-preview.py'),
                                         '--appid', appid, '--output', str(self.root / 'invalid')],
                                        capture_output=True, text=True, env=env)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn('--appid must be non-empty', result.stderr)
                self.assertFalse((self.root / 'capture.json').exists())


if __name__ == '__main__':
    unittest.main()
