#!/usr/bin/env python3
"""Build a local Unity player without closing an already-open project."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from stage_music_candidate import stage_battle_candidate

root = Path(__file__).resolve().parent.parent
parser = argparse.ArgumentParser()
parser.add_argument('target', choices=('mac', 'webgl'))
parser.add_argument('--output', required=True, help='new player output path')
parser.add_argument('--candidate-battle-music', action='store_true', help='stage the CC0 Flowerbed Fields music candidate in an offline build')
parser.add_argument('--offline-practice', action='store_true', help='disable development login and reference-only characters in the copied project')
parser.add_argument('--comparison-preview', action='store_true', help='enable offline A/B/C gameplay comparison')
parser.add_argument('--fixed-pve-preview', action='store_true', help='enable experimental integer PvE in an offline practice build')
parser.add_argument('--strength-pve-preview', action='store_true', help='enable experimental strength body-eating in offline practice')
parser.add_argument('--bite-guard-preview', action='store_true', help='enable offline v17 bite guard experiment; requires --strength-pve-preview')
parser.add_argument('--local-growth-preview', action='store_true', help='enable isolated device-only growth candidate; requires --strength-pve-preview')
parser.add_argument('--opportunity-spawn-preview', action='store_true', help='enable isolated ordinary-round opening spawn candidate; requires --strength-pve-preview')
parser.add_argument('--multi-opening-preview', action='store_true', help='enable isolated multidirectional opening candidate; requires --strength-pve-preview')
parser.add_argument('--protected-bite-preview', action='store_true', help='allow first-run shielded bites in isolated multi-opening growth preview')
parser.add_argument('--guard-comparison-preview', action='store_true', help='offer isolated v16/v17 guard comparison')
parser.add_argument('--fixed-pve-local-api', help='enable local fixed PvE verification against http://127.0.0.1:PORT')
parser.add_argument('--local-strength-pve-api', help='enable local strength verification against http://127.0.0.1:PORT (v13 by default)')
parser.add_argument('--local-strength-pve-v16', action='store_true', help='use the v16 local verifier with --local-strength-pve-api')
parser.add_argument('--local-strength-pve-v17', action='store_true', help='use the v17 local verifier with --local-strength-pve-api')
parser.add_argument('--no-graphics', action='store_true', help='run the build with Unity -nographics (availability depends on build target)')
args = parser.parse_args()
if args.protected_bite_preview and not (args.strength_pve_preview and args.local_growth_preview and args.multi_opening_preview):
    parser.error('--protected-bite-preview requires strength, local-growth and multi-opening preview flags')
if args.candidate_battle_music and not args.offline_practice:
    parser.error('--candidate-battle-music requires --offline-practice')
if args.guard_comparison_preview and (not args.offline_practice or args.comparison_preview or args.fixed_pve_preview or args.strength_pve_preview or args.bite_guard_preview or args.fixed_pve_local_api or args.local_strength_pve_api):
    parser.error('--guard-comparison-preview requires offline practice and cannot be combined with another preview or verifier')
if args.multi_opening_preview and (not args.strength_pve_preview or args.bite_guard_preview or args.opportunity_spawn_preview or args.guard_comparison_preview):
    parser.error('--multi-opening-preview requires --strength-pve-preview and cannot combine with guard or opportunity candidates')
if args.bite_guard_preview and not args.strength_pve_preview:
    parser.error('--bite-guard-preview requires --strength-pve-preview')
if args.local_growth_preview and (not args.strength_pve_preview or args.bite_guard_preview or args.opportunity_spawn_preview):
    parser.error('--local-growth-preview requires --strength-pve-preview and cannot combine with other candidates')
if args.opportunity_spawn_preview and (not args.strength_pve_preview or args.bite_guard_preview):
    parser.error('--opportunity-spawn-preview requires --strength-pve-preview and cannot combine with bite guard')
if args.local_strength_pve_v16 and args.local_strength_pve_v17:
    parser.error('choose only one local strength verifier version')
if (args.local_strength_pve_v16 or args.local_strength_pve_v17) and not args.local_strength_pve_api:
    parser.error('local strength verifier version requires --local-strength-pve-api')
if args.local_strength_pve_api and (not args.offline_practice or args.comparison_preview or args.fixed_pve_preview or args.strength_pve_preview or args.fixed_pve_local_api):
    parser.error('--local-strength-pve-api requires --offline-practice and cannot be combined with another preview or verifier')
if args.strength_pve_preview and (not args.offline_practice or args.comparison_preview or args.fixed_pve_local_api):
    parser.error('--strength-pve-preview requires offline practice and cannot be combined with comparison or a local verifier')
if args.strength_pve_preview:
    args.fixed_pve_preview = True
if args.comparison_preview and (not args.offline_practice or args.fixed_pve_preview or args.fixed_pve_local_api):
    parser.error('--comparison-preview requires --offline-practice and cannot be combined with fixed PvE flags')
if args.fixed_pve_preview and not args.offline_practice:
    parser.error('--fixed-pve-preview requires --offline-practice')
if args.fixed_pve_local_api and (not args.offline_practice or args.fixed_pve_preview):
    parser.error('--fixed-pve-local-api requires --offline-practice and cannot be combined with --fixed-pve-preview')
for option, address in (('--fixed-pve-local-api', args.fixed_pve_local_api), ('--local-strength-pve-api', args.local_strength_pve_api)):
    if not address:
        continue
    from urllib.parse import urlsplit
    try:
        url = urlsplit(address)
        valid = url.scheme == 'http' and url.hostname == '127.0.0.1' and url.port and not url.username and not url.password and url.path in ('', '/') and not url.query and not url.fragment
    except ValueError:
        valid = False
    if not valid:
        parser.error(option + ' must be http://127.0.0.1:PORT')
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
if not editor.is_file():
    sys.exit(f'Unity Editor not found: {editor}; set UNITY_EDITOR.')
output = Path(args.output).expanduser().resolve()
if output.exists():
    sys.exit(f'Output already exists: {output}; choose a new path to preserve it.')
target = 'StandaloneOSX' if args.target == 'mac' else 'WebGL'
method = 'SnakeClub.Editor.SnakeBuilder.BuildMac' if args.target == 'mac' else 'SnakeClub.Editor.SnakeBuilder.BuildWebGL'
with tempfile.TemporaryDirectory(prefix='snake-unity-build-') as directory:
    project = Path(directory) / 'project'
    project.mkdir()
    excluded = ['ByteGame', 'ByteGame.meta', '.DS_Store']
    if args.offline_practice:
        excluded.extend(['ReferenceSkins', 'ReferenceSkins.meta'])
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name, ignore=shutil.ignore_patterns(*excluded))
    if args.candidate_battle_music:
        try: stage_battle_candidate(root, project)
        except ValueError as error: sys.exit(str(error))
    if args.offline_practice:
        config_path = project / 'Assets/Resources/GameConfig.json'
        config = json.loads(config_path.read_text())
        config.update(serverUrl='', apiUrl='', allowDevLogin=False, allowReferenceSkinPreview=False, experimentalFixedPve=args.fixed_pve_preview, experimentalStrengthPve=args.strength_pve_preview)
        config['experimentalBiteGuard'] = args.bite_guard_preview
        config['experimentalOpportunitySpawn'] = args.opportunity_spawn_preview
        config['experimentalMultiOpening'] = args.multi_opening_preview
        config['experimentalLocalGrowth'] = args.local_growth_preview
        config['experimentalProtectedBite'] = args.protected_bite_preview
        config['experimentalComparison'] = args.comparison_preview
        config['experimentalGuardComparison'] = args.guard_comparison_preview
        config['experimentalStrengthPveServer'] = False
        config['experimentalLocalStrengthPveServer'] = False
        config['experimentalLocalStrengthPveV16'] = False
        config['experimentalLocalStrengthPveV17'] = False
        if args.local_strength_pve_api:
            config.update(apiUrl=args.local_strength_pve_api, allowDevLogin=True, experimentalLocalStrengthPveServer=True,
                          experimentalLocalStrengthPveV16=args.local_strength_pve_v16, experimentalLocalStrengthPveV17=args.local_strength_pve_v17)
        if args.fixed_pve_local_api:
            config.update(apiUrl=args.fixed_pve_local_api, allowDevLogin=True, experimentalFixedPveServer=True)
        else:
            config['experimentalFixedPveServer'] = False
        config_path.write_text(json.dumps(config, ensure_ascii=False, indent=2) + '\n')
    log = Path(directory) / 'build.log'
    stamp = Path(directory) / 'built'
    environment = {**os.environ, 'SNAKE_BUILD_OUTPUT': str(output), 'SNAKE_BUILD_STAMP': str(stamp)}
    if args.offline_practice:
        environment['SNAKE_INCLUDE_REFERENCE_ASSETS'] = '0'
    command = [str(editor), '-batchmode']
    if args.no_graphics:
        command.append('-nographics')
    command.extend(['-quit', '-projectPath', str(project), '-buildTarget', target, '-executeMethod', method, '-logFile', str(log)])
    print(f'Building {target} in an isolated project: {output}', flush=True)
    try:
        result = subprocess.run(command, env=environment, timeout=420, check=False)
    except subprocess.TimeoutExpired:
        sys.exit('Unity build timed out.')
    contents = log.read_text(errors='replace') if log.exists() else ''
    if result.returncode or not stamp.exists():
        lines = contents.splitlines()
        errors = [line for line in lines if 'error CS' in line or 'Exception:' in line or 'error :' in line]
        print('\n'.join(errors[-25:] or lines[-80:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    print(f'Build completed: {output}')
