#!/usr/bin/env python3
"""Measure scripted v16 bite streaks; this is not a human or device test.

Every eight simulation ticks a simple bot follows either the nearest fruit or
the nearest living opponent tail. It never boosts, uses a 3-second streak
window and resets on simultaneous or later damage. Each seed runs at most 60
seconds. Results are descriptive and should not be treated as causal balance
or player-retention evidence.
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
args = parser.parse_args()
if not 1 <= args.seeds <= 10000:
    parser.error('seeds must be 1..10000')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int n = int.Parse(args[0]);
foreach(bool first in new[]{true,false}) foreach(bool chase in new[]{false,true}) {
 int biteGames=0, streakGames=0, streakEvents=0, fullTicks=0;
 for(int seed=1;seed<=n;seed++) {
  var w = new PveFixedWorld(seed,first,null,true,null,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true);
  int last=-1000, hits=0; bool streak=false; byte heading=0;
  while(!w.Finished && w.Tick<1200) {
   if(w.Tick%8==0) { var s=w.RenderState(); var h=s.snakes[0].segments[0]; double best=double.PositiveInfinity; Point dest=default;
    if(chase) { foreach(var other in s.snakes.Skip(1)) if(other.alive && other.segments.Count>1) { var p=other.segments[^1]; var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;} } }
    else foreach(var f in w.Fruit) {var p=new Point(f.position.x/1000f,f.position.y/1000f);var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;}}
    if(double.IsFinite(best)) heading=(byte)(((int)Math.Round(Math.Atan2(dest.y-h.y,dest.x-h.x)*128/Math.PI)+256)&255);
   }
   w.Step(heading,false,true); fullTicks++;
   if(!w.Fighters[0].alive || w.LastPlayerDamageTick==w.Tick) last=-1000;
   else if(w.LastPlayerAttackTick==w.Tick) { hits++; if(w.Tick-last<=60) {streak=true;streakEvents++;} last=w.Tick; }
  }
  if(hits>0)biteGames++;if(streak)streakGames++;
 }
 Console.WriteLine($"first={first} policy={(chase?"tail":"fruit")} n={n} ticks={fullTicks} biteGames={biteGames} comboGames={streakGames} comboEvents={streakEvents}");
}
'''

with tempfile.TemporaryDirectory(prefix='snake-bite-streak-') as temp:
    folder = Path(temp)
    shutil.copytree(source, folder / 'Core')
    fingerprint = hashlib.sha256()
    for item in sorted((folder / 'Core').glob('*.cs')):
        fingerprint.update(item.name.encode('utf-8') + b'\0' + item.read_bytes() + b'\0')
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'core_sha256={fingerprint.hexdigest()} seeds=1..{args.seeds}', flush=True)
    print('Scripted input only; not human or device evidence.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seeds)], check=False).returncode)
