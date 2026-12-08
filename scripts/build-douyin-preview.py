#!/usr/bin/env python3
"""Build an offline TTSDK preview in an isolated Unity project; do not upload it."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

from unity_defines import enable_webgl_define
from preview_manifest import git_start_state, tree_sha256
from stage_music_candidate import stage_battle_candidate, CANDIDATE_ID

root = Path(__file__).resolve().parent.parent

def preserve_failure_log(source):
    # Temporary build projects are deleted at exit. Keep failed build logs
    # private and separate so native failures can actually be investigated.
    if not source.is_file():
        return
    try:
        fd, name = tempfile.mkstemp(prefix='snake-douyin-failure-', suffix='.log')
        with os.fdopen(fd, 'wb') as target, source.open('rb') as original:
            shutil.copyfileobj(original, target)
        print(f'Unity failure log preserved: {name}', file=sys.stderr)
    except OSError as error:
        print(f'Could not preserve Unity failure log: {error}', file=sys.stderr)

parser = argparse.ArgumentParser()
parser.add_argument('--appid', required=True, help='Douyin mini-game AppID')
parser.add_argument('--output', required=True, help='new TTSDK build output directory')
parser.add_argument('--candidate-battle-music', action='store_true', help='stage the CC0 Flowerbed Fields music candidate in this offline build')
parser.add_argument('--include-reference-skins', action='store_true', help='include local reference art for internal testing only')
parser.add_argument('--reference-3d-preview', action='store_true', help='enable experimental 3D character in internal reference preview')
parser.add_argument('--fixed-pve-preview', action='store_true', help='enable experimental integer PvE in this offline preview')
parser.add_argument('--strength-pve-preview', action='store_true', help='enable experimental strength body-eating in this offline preview')
parser.add_argument('--bite-guard-preview', action='store_true', help='enable offline v17 bite guard experiment; requires --strength-pve-preview')
parser.add_argument('--local-growth-preview', action='store_true', help='enable isolated device-only growth candidate; requires --strength-pve-preview')
parser.add_argument('--opportunity-spawn-preview', action='store_true', help='enable isolated ordinary-round opening spawn candidate; requires --strength-pve-preview')
parser.add_argument('--multi-opening-preview', action='store_true', help='enable isolated multidirectional opening candidate; requires --strength-pve-preview')
parser.add_argument('--protected-bite-preview', action='store_true', help='allow first-run shielded bites in isolated multi-opening growth preview')
parser.add_argument('--guard-comparison-preview', action='store_true', help='offer isolated v16/v17 comparison with a shared initial seed')
graphics = parser.add_mutually_exclusive_group()
graphics.add_argument('--no-graphics', dest='no_graphics', action='store_true', help='run Unity without graphics (default)')
graphics.add_argument('--graphics', dest='no_graphics', action='store_false', help='allow graphics if the installed TTSDK needs them')
parser.set_defaults(no_graphics=True)
args = parser.parse_args()
if args.reference_3d_preview and not args.include_reference_skins:
    parser.error('--reference-3d-preview requires --include-reference-skins')
if args.protected_bite_preview and not (args.strength_pve_preview and args.local_growth_preview and args.multi_opening_preview):
    parser.error('--protected-bite-preview requires strength, local-growth and multi-opening preview flags')
if args.multi_opening_preview and (not args.strength_pve_preview or args.bite_guard_preview or args.opportunity_spawn_preview or args.guard_comparison_preview):
    parser.error('--multi-opening-preview requires --strength-pve-preview and cannot combine with guard or opportunity candidates')
if args.bite_guard_preview and not args.strength_pve_preview:
    parser.error('--bite-guard-preview requires --strength-pve-preview')
if args.local_growth_preview and (not args.strength_pve_preview or args.bite_guard_preview or args.opportunity_spawn_preview):
    parser.error('--local-growth-preview requires --strength-pve-preview and cannot combine with other candidates')
if args.opportunity_spawn_preview and (not args.strength_pve_preview or args.bite_guard_preview):
    parser.error('--opportunity-spawn-preview requires --strength-pve-preview and cannot combine with bite guard')
if args.guard_comparison_preview and (args.fixed_pve_preview or args.strength_pve_preview or args.bite_guard_preview):
    parser.error('--guard-comparison-preview cannot be combined with other gameplay preview flags')
if not args.appid or args.appid != args.appid.strip():
    parser.error('--appid must be non-empty and have no surrounding whitespace')
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
output = Path(args.output).expanduser().resolve()
sdk = root / 'unity/Assets/Plugins/ByteGame/com.bytedance.starksdk/package.json'
if not editor.is_file():
    sys.exit(f'Unity Editor not found: {editor}')
if not sdk.is_file():
    sys.exit('Install TTSDK with ByteGame Develop Tools before building.')
if output.exists():
    sys.exit(f'Output already exists: {output}; choose a new path to preserve it.')
references = root / 'unity/Assets/Editor/ReferenceSkins'
if args.include_reference_skins and not (references / 'wenda.png').is_file():
    sys.exit('The local reference art is missing; build without --include-reference-skins instead.')
git_head, git_dirty = git_start_state(root)

with tempfile.TemporaryDirectory(prefix='snake-douyin-preview-') as directory:
    project = Path(directory) / 'project'
    project.mkdir()
    excluded = ['.DS_Store']
    if not args.include_reference_skins:
        excluded.extend(['ReferenceSkins', 'ReferenceSkins.meta'])
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name, ignore=shutil.ignore_patterns(*excluded))
    if args.candidate_battle_music:
        try: stage_battle_candidate(root, project)
        except ValueError as error: sys.exit(str(error))
    settings_path = project / 'ProjectSettings/ProjectSettings.asset'
    try:
        settings_path.write_text(enable_webgl_define(settings_path.read_text(), 'SNAKE_DOUYIN_TTSDK'))
    except ValueError as error:
        sys.exit(f'Cannot configure Douyin SDK in the isolated project: {error}')
    config_path = project / 'Assets/Resources/GameConfig.json'
    # Preview configuration is an allowlist. Copying unknown fields could put
    # local-only credentials or new production options into the player bundle.
    config = dict(serverUrl='', apiUrl='', rewardedAdUnitId='', allowDevLogin=False, allowReferenceSkinPreview=args.include_reference_skins, experimentalReference3D=args.reference_3d_preview,
                  experimentalFixedPve=args.fixed_pve_preview or args.strength_pve_preview, experimentalStrengthPve=args.strength_pve_preview,
                  experimentalBiteGuard=args.bite_guard_preview,
                  experimentalOpportunitySpawn=args.opportunity_spawn_preview, experimentalLocalGrowth=args.local_growth_preview, experimentalMultiOpening=args.multi_opening_preview, experimentalProtectedBite=args.protected_bite_preview,
                  experimentalGuardComparison=args.guard_comparison_preview,
                  experimentalFixedPveServer=False, experimentalStrengthPveServer=False, experimentalLocalStrengthPveServer=False, experimentalLocalStrengthPveV16=False, experimentalLocalStrengthPveV17=False, experimentalComparison=False)
    config_path.write_text(json.dumps(config, ensure_ascii=False, indent=2) + '\n')
    shutil.copy2(root / 'scripts/DouyinPreviewBuild.cs', project / 'Assets/Snake/Editor/DouyinPreviewBuild.cs')
    # Hash the exact staged project, including SDK, opt-in references and
    # generated offline configuration, before Unity can modify the copy.
    snapshot_hash = tree_sha256(project)
    settings = settings_path.read_text(encoding='utf-8')
    version_match = re.search(r'^\s*bundleVersion:\s*(\S+)\s*$', settings, re.MULTILINE)
    sdk_version = None
    try:
        sdk_data = json.loads((project / 'Assets/Plugins/ByteGame/com.bytedance.starksdk/package.json').read_text(encoding='utf-8'))
        if isinstance(sdk_data, dict) and isinstance(sdk_data.get('version'), str): sdk_version = sdk_data['version']
    except (OSError, UnicodeError, json.JSONDecodeError):
        pass
    log = Path(directory) / 'build.log'
    stamp = Path(directory) / 'built'
    environment = {**os.environ, 'SNAKE_DOUYIN_PREVIEW_APPID': args.appid,
                   'SNAKE_DOUYIN_PREVIEW_OUTPUT': str(output), 'SNAKE_DOUYIN_PREVIEW_STAMP': str(stamp),
                   'SNAKE_DOUYIN_REFERENCE_PREVIEW': '1' if args.include_reference_skins else '0'}
    command = [str(editor), '-batchmode']
    if args.no_graphics:
        command.append('-nographics')
    command += ['-projectPath', str(project), '-buildTarget', 'WebGL',
               '-executeMethod', 'DouyinPreviewBuild.Run', '-logFile', str(log)]
    print(f'Building an offline Douyin preview: {output}', flush=True)
    try:
        result = subprocess.run(command, env=environment, timeout=900, check=False)
    except subprocess.TimeoutExpired:
        preserve_failure_log(log)
        sys.exit('TTSDK build timed out.')
    contents = log.read_text(errors='replace') if log.exists() else ''
    if result.returncode or not stamp.exists():
        preserve_failure_log(log)
        errors = [line for line in contents.splitlines() if 'error CS' in line or 'DOUYIN_PREVIEW_BUILD_FAILED' in line]
        print('\n'.join(errors[-20:] or contents.splitlines()[-30:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    try:
        artifact = Path(stamp.read_text(encoding='utf-8').strip()).resolve()
        try:
            artifact.relative_to(output)
        except ValueError:
            raise ValueError('artifact path is outside the requested output directory')
        game = json.loads((artifact / 'game.json').read_text(encoding='utf-8'))
        config = json.loads((artifact / 'project.config.json').read_text(encoding='utf-8'))
        entry = artifact / 'game.js'
        if not isinstance(game, dict) or game.get('deviceOrientation') != 'portrait':
            raise ValueError('game.json must describe a portrait mini-game')
        subpackages = game.get('subpackages', [])
        if not isinstance(subpackages, list):
            raise ValueError('game.json subpackages must be an array')
        for package in subpackages:
            package_root = package.get('root') if isinstance(package, dict) else None
            if not isinstance(package_root, str) or not package_root.strip() or Path(package_root).is_absolute():
                raise ValueError('game.json contains an invalid subpackage root')
            resolved = (artifact / package_root).resolve()
            try:
                resolved.relative_to(artifact)
            except ValueError:
                raise ValueError('subpackage root is outside the mini-game project')
            if resolved == artifact or not resolved.is_dir():
                raise ValueError('game.json references a missing subpackage directory')
        if not isinstance(config, dict) or config.get('appid') != args.appid:
            raise ValueError('project.config.json AppID does not match the requested AppID')
        if not entry.is_file() or entry.stat().st_size == 0:
            raise ValueError('game.js is missing or empty')
    except (OSError, UnicodeError, json.JSONDecodeError, ValueError) as error:
        preserve_failure_log(log)
        sys.exit(f'TTSDK returned an invalid project: {error}')
    if artifact != output:
        # A sibling of the project, never inside the uploadable project tree.
        manifest = {
            'schema': 1,
            'git_head_at_start': git_head,
            'git_dirty_at_start': git_dirty,
            'staged_project_sha256': snapshot_hash,
            'exported_project_sha256': tree_sha256(artifact),
            'unity_bundle_version': version_match.group(1) if version_match else None,
            'ttsdk_version': sdk_version,
            'offline_preview': True,
            'guard_comparison_preview': args.guard_comparison_preview,
            'strength_pve_preview': args.strength_pve_preview,
            'bite_guard_preview': args.bite_guard_preview,
            'opportunity_spawn_preview': args.opportunity_spawn_preview,
            'multi_opening_preview': args.multi_opening_preview,
            'local_growth_preview': args.local_growth_preview,
            'protected_bite_preview': args.protected_bite_preview,
            'fixed_pve_preview': args.fixed_pve_preview,
            'reference_skins': args.include_reference_skins,
            'reference_3d_preview': args.reference_3d_preview,
            'battle_music_candidate': CANDIDATE_ID if args.candidate_battle_music else None,
            'no_graphics': args.no_graphics,
        }
        manifest_path = output / 'snake-preview-build.json'
        with manifest_path.open('x', encoding='utf-8') as target:
            json.dump(manifest, target, ensure_ascii=False, indent=2)
            target.write('\n')
        print(f'Local build provenance: {manifest_path}')
    else:
        print('Build provenance omitted: project occupies the output root.', file=sys.stderr)
    print(f'Douyin preview project: {artifact}')
