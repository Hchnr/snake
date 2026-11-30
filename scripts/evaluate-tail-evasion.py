#!/usr/bin/env python3
"""Evaluate a disposable AI tail-evasion candidate; never change game rules.

This modifies a temporary source copy only. Scripted policies do not measure
human difficulty; differing outcomes can change future AI and random streams.
"""
import argparse
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=50)
args = parser.parse_args()
if not 1 <= args.seeds <= 10000:
    parser.error('--seeds must be 1..10000')
root = Path(__file__).resolve().parent.parent
source = root / 'unity/Assets/Snake/Core'
marker = '            byte wander = (byte)Next(256);'
candidate = '''            // Research candidate: move away from an approaching head that
            // can eat this bot's tail. This only uses the current state.
            if (StrengthPreview && self.alive && self.ProtectionTicks <= 0 && self.motion.Length > PveFixedMotion.MinimumLength)
            {
                var tailPoint = self.motion.Segments[self.motion.Length - 1];
                BodyStrength.TryCalculate(StrengthFor(self), self.motion.Length - 1, out var tailDefense);
                foreach (var pursuer in fighters)
                {
                    if (pursuer == self || !pursuer.alive || pursuer.ProtectionTicks > 0 ||
                        strengthCombat.IsPairCoolingDown(Tick, pursuer.id, self.id)) continue;
                    long dx = (long)tailPoint.x - pursuer.motion.X, dy = (long)tailPoint.y - pursuer.motion.Y;
                    if (dx * dx + dy * dy >= 8000L * 8000L) continue;
                    if (!BodyStrength.TryCalculate(StrengthFor(pursuer), 0, out var attack) ||
                        !BodyStrength.CanEat(attack.attack, tailDefense.defense)) continue;
                    byte direction = (byte)(pursuer.motion.Angle >> 8);
                    if (dx * PveFixedMotion.DirectionX(direction) + dy * PveFixedMotion.DirectionY(direction) <= 0) continue;
                    vx += ((long)self.motion.X - pursuer.motion.X) * 2;
                    vy += ((long)self.motion.Y - pursuer.motion.Y) * 2;
                }
            }
'''
with tempfile.TemporaryDirectory(prefix='snake-ai-tail-candidate-') as temp:
    candidate_core = Path(temp) / 'Core'
    shutil.copytree(source, candidate_core)
    world = candidate_core / 'PveFixedWorld.cs'
    code = world.read_text()
    if code.count(marker) != 1:
        raise SystemExit('AI instrumentation anchor changed; inspect the candidate before running.')
    world.write_text(code.replace(marker, candidate + marker))
    for name, core in [('baseline', source), ('tail_evasion_candidate', candidate_core)]:
        print(f'variant={name}', flush=True)
        result = subprocess.run([sys.executable, str(root / 'scripts/evaluate-bite-guard.py'),
                                 '--seeds', str(args.seeds), '--core-dir', str(core)], check=False)
        if result.returncode:
            raise SystemExit(result.returncode)
