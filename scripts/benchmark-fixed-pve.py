#!/usr/bin/env python3
"""Measure the experimental integer PvE on desktop .NET, not device FPS."""
import argparse
from pathlib import Path
import subprocess
import tempfile
from xml.sax.saxutils import escape

parser = argparse.ArgumentParser()
group = parser.add_mutually_exclusive_group()
group.add_argument('--strength', action='store_true', help='measure the experimental strength rules')
group.add_argument('--local-strength', action='store_true', help='measure the default offline v16 strength practice')
parser.add_argument('--render-state', action='store_true', help='also build the presentation state once per tick')
parser.add_argument('--long-projection', action='store_true', help='measure a static full-length multiplayer projection stress fixture')
parser.add_argument('--opening-init', action='store_true', help='compare v16 and multi-opening initialization on desktop')
args = parser.parse_args()
if args.opening_init and (args.long_projection or args.render_state or args.strength or args.local_strength):
    parser.error('--opening-init cannot be combined with other benchmark modes')
root = Path(__file__).resolve().parent.parent
sources = escape(str(root / 'unity/Assets/Snake/Core/*.cs'))
project = f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="{sources}"/></ItemGroup></Project>'''
program = '''using SnakeClub.Core;
for (int pass = 0; pass < 2; pass++)
{
    long ticks = 0, before = GC.GetAllocatedBytesForCurrentThread();
    var timer = System.Diagnostics.Stopwatch.StartNew();
    for (int seed = 1; seed <= 20; seed++)
    {
        var world = new PveFixedWorld(seed, false, new PlayerProgress(), strengthPreview: STRENGTH,
            localAdvantage: LOCAL, localOpeningFood: LOCAL, localOpeningEncounter: LOCAL, localRecoverySupply: LOCAL,
            localSafeRecovery: LOCAL, localAlignedStart: LOCAL, localCappedStart: LOCAL, localStableBlocked: LOCAL,
            localRecoveryPriority: LOCAL, localSqueezeEscape: LOCAL, localMultiBite: LOCAL, localHeadTieAfterBite: LOCAL,
            localOpeningBoost: LOCAL, localFreeBoost: LOCAL, localOpeningDefense: LOCAL, localOpeningFruit: LOCAL);
        while (!world.Finished && world.Tick < 1800)
        {
            world.Step((byte)(world.Tick / 80 * 31 + seed), world.Tick % 120 >= 100);
            if (RENDER) world.RenderState();
            ticks++;
        }
    }
    timer.Stop();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.WriteLine($"{(pass == 0 ? "warmup" : "measured")}: ticks={ticks} bytes={bytes} bytes_per_tick={(ticks == 0 ? 0 : bytes / ticks)} elapsed_ms={timer.ElapsedMilliseconds}");
}'''
program = program.replace('STRENGTH', str(args.strength or args.local_strength).lower()).replace('LOCAL', str(args.local_strength).lower()).replace('RENDER', str(args.render_state).lower())
if args.long_projection:
    program = '''using SnakeClub.Core;
var world = new PveFixedWorld(1, false, new PlayerProgress(), strengthPreview: true);
foreach (var fighter in world.Fighters) { fighter.motion.Grow(80); fighter.shieldTicks = 0; }
for (int pass = 0; pass < 3; pass++)
{
    int weak = 0; var timer = System.Diagnostics.Stopwatch.StartNew();
    for (int i = 0; i < 100000; i++)
        foreach (var snake in world.RenderState().snakes)
            foreach (bool value in snake.strengthWeakSegments) if (value) weak++;
    timer.Stop(); Console.WriteLine($"pass={pass} elapsed_ms={timer.ElapsedMilliseconds} weak={weak}");
}'''
if args.opening_init:
    program = '''using SnakeClub.Core;
static PveFixedWorld Create(int seed, bool multi) => new PveFixedWorld(seed, false, null, true,
    localAdvantage:true, localOpeningFood:true, localOpeningEncounter:true, localRecoverySupply:true,
    localSafeRecovery:true, localAlignedStart:true, localCappedStart:true, localStableBlocked:true,
    localRecoveryPriority:true, localSqueezeEscape:true, localMultiBite:true, localHeadTieAfterBite:true,
    localOpeningBoost:true, localFreeBoost:true, localOpeningDefense:true, localOpeningFruit:true, localMultiOpening:multi);
foreach (bool multi in new[] { false, true }) for (int seed=1;seed<=1000;seed++) Create(seed,multi);
for (int pass=1;pass<=2;pass++)
foreach (bool multi in new[] { false, true })
{
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    long start=GC.GetAllocatedBytesForCurrentThread(); var timer=System.Diagnostics.Stopwatch.StartNew();
    for (int seed=1;seed<=1000;seed++) Create(seed,multi);
    timer.Stop(); Console.WriteLine($"pass={pass} multi={multi} openings=1000 elapsed_ms={timer.Elapsed.TotalMilliseconds:F1} allocated_bytes={GC.GetAllocatedBytesForCurrentThread()-start}");
}'''
with tempfile.TemporaryDirectory(prefix='snake-fixed-pve-benchmark-') as directory:
    path = Path(directory)
    (path / 'Benchmark.csproj').write_text(project, encoding='utf-8')
    (path / 'Program.cs').write_text(program, encoding='utf-8')
    print(f'Desktop .NET benchmark (strength={args.strength}, local_v16={args.local_strength}, render_state={args.render_state}, long_projection={args.long_projection}, opening_init={args.opening_init}); excludes Unity rendering.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(path / 'Benchmark.csproj'), '-c', 'Release', '--verbosity', 'quiet'], check=False).returncode)
