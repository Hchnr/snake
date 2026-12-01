#!/usr/bin/env python3
"""Measure a controlled Unity Editor render path; not a mobile FPS benchmark.

Runs client regressions in a disposable project and measures Mono heap growth
for 200 calls to RenderState + Draw after warmup and collection. Use --renderer
with an older ArenaRenderer.cs for a same-machine comparison. A GC during the
measurement invalidates the heap-growth comparison.
"""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parent.parent
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--renderer', type=Path, default=root / 'unity/Assets/Snake/ArenaRenderer.cs')
args = parser.parse_args()
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
if not editor.is_file() or not args.renderer.is_file():
    sys.exit('Unity editor or renderer source not found.')
fixture = (root / 'test/v3/SnakeClientRegression.cs').read_text()
anchor = '''                var match = World(); renderer.Draw(match.RenderState(), "you");
                Require(!ring.enabled'''
patch = '''                var match = World(); renderer.Draw(match.RenderState(), "you");
                for (int i = 0; i < 25; i++) renderer.Draw(match.RenderState(), "you");
                int collectionProbe = GC.CollectionCount(0);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                if (GC.CollectionCount(0) <= collectionProbe) throw new InvalidOperationException("GC counter is unavailable");
                long memoryBefore = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                int collectionsBefore = GC.CollectionCount(0);
                for (int i = 0; i < 200; i++) renderer.Draw(match.RenderState(), "you");
                Debug.Log("SNAKE_RENDER_MEMORY_200 " + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - memoryBefore) + " collections=" + (GC.CollectionCount(0) - collectionsBefore));
                Require(!ring.enabled'''
if fixture.count(anchor) != 1:
    sys.exit('Unity render benchmark fixture anchor changed.')
fixture = fixture.replace(anchor, patch, 1)
with tempfile.TemporaryDirectory(prefix='snake-render-benchmark-') as directory:
    base = Path(directory); project = base / 'project'; project.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name,
                        ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
    shutil.copy2(args.renderer, project / 'Assets/Snake/ArenaRenderer.cs')
    (project / 'Assets/Snake/Editor/SnakeClientRegression.cs').write_text(fixture)
    stamp = base / 'passed'; log = base / 'unity.log'
    env = dict(os.environ, SNAKE_UNITY_TEST_STAMP=str(stamp))
    command = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project),
               '-executeMethod', 'SnakeClub.Tests.Editor.ClientRegression.Run', '-logFile', str(log)]
    result = subprocess.run(command, env=env, timeout=300, check=False)
    output = log.read_text(errors='replace') if log.exists() else ''
    if result.returncode != 0 or not stamp.exists():
        print('\n'.join(output.splitlines()[-100:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    lines = [line for line in output.splitlines() if line.startswith('SNAKE_RENDER_MEMORY_200 ')]
    if len(lines) != 1:
        sys.exit('Expected exactly one render measurement.')
    print(lines[0])
    if not lines[0].endswith('collections=0'):
        sys.exit('GC occurred during the measurement; retry before comparing.')
