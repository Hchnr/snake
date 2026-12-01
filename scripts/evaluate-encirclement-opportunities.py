#!/usr/bin/env python3
"""Describe actual loop-buff opportunities under simple scripted movement.

Uses untouched core rules. The orbit strategy first grows to 32 segments by
chasing fruit, then steers tangentially around the nearest unprotected opponent
with a 3-unit target radius. All policies are scripted, not human play; states
within a match are not independent samples.
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=100)
parser.add_argument('--seed-start', type=int, default=1)
args = parser.parse_args()
if not 1 <= args.seeds <= 10000 or args.seed_start < 1 or args.seed_start + args.seeds > 2147483647:
    parser.error('seeds must be 1..10000 and seed interval must fit the signed 32-bit loop bound')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int start = int.Parse(args[0]), n = int.Parse(args[1]);
foreach(bool multi in new[]{false,true}) foreach(bool first in new[]{false,true}) foreach(string policy in new[]{"straight","fruit","tail","orbit"}) {
 int loopGames=0, loopEvents=0, biteAfterLoopGames=0, biteAfterLoopSteps=0, loopTicks=0, aliveTicks=0, deaths=0, orbitGames=0;
 for(int seed=start;seed<start+n;seed++) {
  var w = new PveFixedWorld(seed,first,null,true,null,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,
       localGrowthLevel: multi ? 1 : 0, localMultiOpening: multi);
  byte heading=0; bool sawLoop=false, sawBite=false, attemptedOrbit=false;
  while(!w.Finished && w.Tick<1800) {
   if(policy!="straight" && w.Tick%8==0) {
    var s=w.RenderState(); var h=s.snakes[0].segments[0]; double best=double.PositiveInfinity; Point dest=default;
    if(policy=="tail") { foreach(var o in s.snakes.Skip(1)) if(o.alive && o.segments.Count>1) {var p=o.segments[^1]; double dx=p.x-h.x,dy=p.y-h.y,d=dx*dx+dy*dy; if(d<best){best=d;dest=p;}} }
    else if(policy=="orbit" && s.snakes[0].segments.Count>=32 && s.snakes[0].shield<=0) {
     foreach(var o in s.snakes.Skip(1)) if(o.alive && o.shield<=0 && o.segments.Count>0) {var p=o.segments[0]; double dx=p.x-h.x,dy=p.y-h.y,d=dx*dx+dy*dy; if(d<best){best=d;dest=p;}}
     if(double.IsFinite(best)) {
      attemptedOrbit=true; double dx=dest.x-h.x,dy=dest.y-h.y,d=Math.Sqrt(best);
      if(d>0.001) {double radial=Math.Clamp((d-3.0)/3.0,-1.0,1.0); double x=(dx*radial-dy)/d,y=(dy*radial+dx)/d; dest=new Point((float)(h.x+x),(float)(h.y+y));}
     }
    }
    else foreach(var f in w.Fruit) {var p=new Point(f.position.x/1000f,f.position.y/1000f); double dx=p.x-h.x,dy=p.y-h.y,d=dx*dx+dy*dy; if(d<best){best=d;dest=p;}}
    if(double.IsFinite(best)) heading=(byte)(((int)Math.Round(Math.Atan2(dest.y-h.y,dest.x-h.x)*128/Math.PI)+256)&255);
   }
   int before=w.StrengthLoopTicks("you"); w.Step(heading,false,true); int after=w.StrengthLoopTicks("you"); aliveTicks++;
   if(after>before) {sawLoop=true; loopEvents++;}
   if(before>0) {loopTicks++; if(w.LastPlayerAttackTick==w.Tick) {sawBite=true; biteAfterLoopSteps++;}}
  }
  if(attemptedOrbit)orbitGames++; if(sawLoop)loopGames++; if(sawBite)biteAfterLoopGames++; if(!w.Fighters[0].alive)deaths++;
 }
 Console.WriteLine($"rules={(multi?"multi-growth-l1":"v16")} first={first} policy={policy} games={n} orbitGames={orbitGames} loopGames={loopGames} loopEvents={loopEvents} activeTicks={loopTicks} biteDuringBuffGames={biteAfterLoopGames} biteDuringBuffSteps={biteAfterLoopSteps} deaths={deaths} ticks={aliveTicks}");
}
'''
with tempfile.TemporaryDirectory(prefix='snake-loop-eval-') as temp:
    folder = Path(temp)
    shutil.copytree(source, folder / 'Core')
    fingerprint = hashlib.sha256()
    for item in sorted((folder / 'Core').glob('*.cs')):
        fingerprint.update(item.name.encode() + b'\0' + item.read_bytes() + b'\0')
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'core_sha256={fingerprint.hexdigest()} seeds={args.seed_start}..{args.seed_start + args.seeds - 1}', flush=True)
    print('Scripted input only; not human or device evidence.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seed_start), str(args.seeds)], check=False).returncode)
