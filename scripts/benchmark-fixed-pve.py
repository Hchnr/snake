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
args = parser.parse_args()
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
            ticks++;
        }
    }
    timer.Stop();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.WriteLine($"{(pass == 0 ? "warmup" : "measured")}: ticks={ticks} bytes={bytes} bytes_per_tick={(ticks == 0 ? 0 : bytes / ticks)} elapsed_ms={timer.ElapsedMilliseconds}");
}'''
program = program.replace('STRENGTH', str(args.strength or args.local_strength).lower()).replace('LOCAL', str(args.local_strength).lower())
with tempfile.TemporaryDirectory(prefix='snake-fixed-pve-benchmark-') as directory:
    path = Path(directory)
    (path / 'Benchmark.csproj').write_text(project, encoding='utf-8')
    (path / 'Program.cs').write_text(program, encoding='utf-8')
    print(f'Desktop .NET benchmark (strength={args.strength}, local_v16={args.local_strength}); includes match setup and excludes Unity rendering.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(path / 'Benchmark.csproj'), '-c', 'Release', '--verbosity', 'quiet'], check=False).returncode)
