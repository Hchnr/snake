#!/usr/bin/env python3
"""Evaluate one disposable opening-body-guard candidate against v16.

The candidate starts v17's one-use body guard for at most 15 simulation
seconds. A successful bite replaces the opening guard with the normal
three-second guard, which can shorten its remaining duration. It does not
protect the head. This changes only a temporary copy of the core; it does not
define a shippable rules version or change the project sources.
"""
import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
args = parser.parse_args()
if not 1 <= args.seeds <= 10000:
    parser.error('--seeds must be 1..10000')

with tempfile.TemporaryDirectory(prefix='snake-opening-guard-candidate-') as tmp:
    core = Path(tmp) / 'Core'
    shutil.copytree(root / 'unity/Assets/Snake/Core', core)
    world = core / 'PveFixedWorld.cs'
    text = world.read_text(encoding='utf-8')
    anchor = '            openingFruitMoved = localOpeningFruit ? new bool[Arena.FruitCount] : null;'
    if text.count(anchor) != 1:
        raise SystemExit('Candidate injection point changed; inspect before evaluating.')
    text = text.replace(anchor, '            if (LocalBiteGuard) BiteGuardUntilTick = 15 * TickRate;\n' + anchor, 1)
    world.write_text(text, encoding='utf-8')
    print('Candidate: v17 plus a one-use opening body guard through tick 300, replaced on a bite; v16 remains unchanged.', flush=True)
    raise SystemExit(subprocess.run(['python3', str(root / 'scripts/evaluate-bite-guard.py'),
                                    '--seeds', str(args.seeds), '--core-dir', str(core)], check=False).returncode)
