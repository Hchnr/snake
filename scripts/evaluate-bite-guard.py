#!/usr/bin/env python3
"""Compare v16 and experimental v17 using deterministic scripted policies.

Inputs and random streams can diverge after outcomes differ. These policies are
not people, and aggregate differences do not establish a causal effect.
First-bite totals cover the observed whole match (at most 1800 ticks), not only
its first 15 seconds. A same-tick mutual bite is not damage before first bite.
"""
import argparse
import hashlib
from pathlib import Path
import subprocess
import tempfile
from xml.sax.saxutils import escape

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
parser.add_argument('--core-dir', type=Path, default=Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core')
args = parser.parse_args()
if not 1 <= args.seeds <= 10000:
    parser.error('--seeds must be 1..10000')
source = args.core_dir.resolve()
if not (source / 'PveFixedWorld.cs').is_file():
    parser.error('missing core sources')
fingerprint = hashlib.sha256()
for item in sorted(source.glob('*.cs')):
    fingerprint.update(item.name.encode() + b'\0' + item.read_bytes() + b'\0')
core = escape(str(source / '*.cs'))
program = r'''using SnakeClub.Core;
int count = int.Parse(args[0]);
foreach (bool first in new[] { false, true })
for (int policy = 0; policy < 6; policy++)
foreach (bool guard in new[] { false, true })
{
    int bit15 = 0, dead15 = 0, dead60 = 0, deaths = 0, winners = 0, finished = 0;
    int awardedMatches = 0, consumedMatches = 0, awards = 0, consumes = 0;
    int firstBites = 0, damagedBeforeBite = 0, diedBeforeBite = 0;
    long firstBiteTickSum = 0, eaten15 = 0, lost15 = 0, eaten = 0, lost = 0, guardTicks = 0;
    for (int seed = 1; seed <= count; seed++)
    {
        var world = new PveFixedWorld(seed, first, null, true, localAdvantage: true, localOpeningFood: true,
            localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
            localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
            localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
            localOpeningDefense: true, localOpeningFruit: true, localBiteGuard: guard);
        if (world.RulesVersion != (guard ? PveFixedRecording.LocalStrengthBiteGuardRules : PveFixedRecording.LocalStrengthOpeningFruitRules))
            throw new InvalidOperationException("Unexpected local rules");
        byte heading = 0; bool saw15 = false, saw60 = false, matchAward = false, matchConsume = false, sawBite = false, sawDamageBeforeBite = false;
        while (!world.Finished && world.Tick < 1800)
        {
            if (world.Tick % 8 == 0 && policy >= 2)
            {
                var me = world.Fighters[0].motion; long best = long.MaxValue; int tx = 0, ty = 0;
                if (policy >= 4)
                    foreach (var fruit in world.Fruit)
                    { int x = fruit.position.x - me.X, y = fruit.position.y - me.Y; long d = (long)x*x + (long)y*y; if (d < best) { best = d; tx = x; ty = y; } }
                else
                    foreach (var other in world.Fighters.Skip(1))
                    { if (!other.alive || other.motion.Length <= PveFixedMotion.MinimumLength) continue; var tail = other.motion.Segments[other.motion.Length-1]; int x = tail.x-me.X, y = tail.y-me.Y; long d = (long)x*x + (long)y*y; if (d < best) { best = d; tx = x; ty = y; } }
                if (best < long.MaxValue) heading = (byte)(((int)Math.Round(Math.Atan2(ty, tx)*128/Math.PI)+256)&255);
            }
            bool boost = policy == 1 || ((policy == 3 || policy == 5) && world.Tick % 80 < 30);
            world.Step(heading, boost, policy >= 2);
            if (!sawBite && world.PlayerSegmentsEaten > 0) { sawBite = true; firstBites++; firstBiteTickSum += world.Tick; }
            // Same-step mutual eating is not classified as damage before the first bite.
            if (!sawBite && world.PlayerSegmentsLostToBites > 0) sawDamageBeforeBite = true;
            if (world.LastBiteGuardAwardTick == world.Tick) { awards++; matchAward = true; }
            if (world.LastBiteGuardConsumedTick == world.Tick) { consumes++; matchConsume = true; }
            if (world.BiteGuardRemaining > 0) guardTicks++;
            if (world.Tick == 300) { saw15 = true; if (world.PlayerSegmentsEaten > 0) bit15++; if (!world.Fighters[0].alive) dead15++; eaten15 += world.PlayerSegmentsEaten; lost15 += world.PlayerSegmentsLostToBites; }
            if (world.Tick == 1200) { saw60 = true; if (!world.Fighters[0].alive) dead60++; }
        }
        if (!saw15) { if (world.PlayerSegmentsEaten > 0) bit15++; if (!world.Fighters[0].alive) dead15++; eaten15 += world.PlayerSegmentsEaten; lost15 += world.PlayerSegmentsLostToBites; }
        if (!saw60 && !world.Fighters[0].alive) dead60++;
        if (matchAward) awardedMatches++; if (matchConsume) consumedMatches++;
        if (sawDamageBeforeBite) damagedBeforeBite++;
        if (!world.Fighters[0].alive && !sawBite) diedBeforeBite++;
        if (!world.Fighters[0].alive) deaths++;
        if (world.Finished) { finished++; if (world.Winner == "you") winners++; }
        eaten += world.PlayerSegmentsEaten; lost += world.PlayerSegmentsLostToBites;
    }
    Console.WriteLine($"first={first} policy={policy} version={(guard ? 17 : 16)} n={count} bite15={bit15} dead15={dead15} eaten15={eaten15} lost15={lost15} dead60={dead60} deaths={deaths} finished={finished} winners={winners} eaten={eaten} lost={lost} firstBites={firstBites} firstBiteTickSum={firstBiteTickSum} damagedBeforeBite={damagedBeforeBite} diedBeforeBite={diedBeforeBite} awardedMatches={awardedMatches} awards={awards} consumedMatches={consumedMatches} consumes={consumes} guardTicks={guardTicks}");
}'''
project = f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="{core}"/></ItemGroup></Project>'
with tempfile.TemporaryDirectory(prefix='snake-bite-guard-eval-') as temp:
    folder = Path(temp)
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text(project)
    print(f'core_sha256={fingerprint.hexdigest()} seeds=1..{args.seeds}', flush=True)
    print('Policies: 0 straight, 1 straight+boost, 2/3 nearest tail, 4/5 nearest fruit; odd pursuit policies boost periodically. Samples are not people.', flush=True)
    print('firstBites and firstBiteTickSum cover the observed full match; damagedBeforeBite excludes damage on the first-bite tick.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--verbosity', 'quiet', '--', str(args.seeds)], check=False).returncode)
