#!/usr/bin/env python3
"""Estimate how often fixed HUD regions cover nearby first-bite opportunities.

Uses immediately centered orthographic camera approximation and fixed scripted
inputs; excludes camera lag, visibility fades, sprites, dynamic HUD and humans.
Policies are straight, nearest fruit, nearest tail, and straight with boost.
All run with steering recorded from the first step. This is not a phone or
player-experience measurement.
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
parser.add_argument('--radius', type=int, default=10)
parser.add_argument('--seed-start', type=int, default=1)
args = parser.parse_args()
if not 1 <= args.seeds <= 10000: parser.error('seeds must be 1..10000')
if not 2 <= args.radius <= 30: parser.error('radius must be 2..30')
if not 1 <= args.seed_start <= 2147483647 - args.seeds: parser.error('seed-start is out of range')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int n=int.Parse(args[0]); double radius=int.Parse(args[1]); int seedStart=int.Parse(args[2]);
foreach(bool first in new[]{false,true}) for(int policy=0;policy<4;policy++)
{
 int samples=0,eligible=0,blockedOnly=0,mixed=0,clearOnly=0,gotBite=0;
 for(int seed=seedStart;seed<seedStart+n;seed++)
 {
  var w=new PveFixedWorld(seed,first,null,true,localAdvantage:true,localOpeningFood:true,
   localOpeningEncounter:true,localRecoverySupply:true,localSafeRecovery:true,localAlignedStart:true,
   localCappedStart:true,localStableBlocked:true,localRecoveryPriority:true,localSqueezeEscape:true,
   localMultiBite:true,localHeadTieAfterBite:true,localOpeningBoost:true,localFreeBoost:true,
   localOpeningDefense:true,localOpeningFruit:true);
  byte heading=0;
  while(!w.Finished && w.Tick<300 && w.PlayerSegmentsEaten==0)
  {
   if(w.Tick%8==0 && (policy==1 || policy==2))
   {
    var st=w.RenderState(); var p=st.snakes[0].segments[0]; double best=double.MaxValue,tx=0,ty=0;
    if(policy==1) foreach(var f in w.Fruit) { double dx=f.position.x/1000.0-p.x,dy=f.position.y/1000.0-p.y,d=dx*dx+dy*dy;if(d<best){best=d;tx=dx;ty=dy;} }
    else foreach(var s in st.snakes.Skip(1)) { if(!s.alive || s.segments.Count<=5)continue;var t=s.segments[^1];double dx=t.x-p.x,dy=t.y-p.y,d=dx*dx+dy*dy;if(d<best){best=d;tx=dx;ty=dy;} }
    if(best<double.MaxValue)heading=(byte)(((int)Math.Round(Math.Atan2(ty,tx)*128/Math.PI)+256)&255);
   }
   w.Step(heading,policy==3,true);
   if(w.Finished||!w.Fighters[0].alive||w.PlayerSegmentsEaten>0||w.Tick%10!=0)continue;
   var state=w.RenderState(); if(!string.IsNullOrEmpty(state.strengthHeadThreat))continue;
   var me=state.snakes[0]; var center=me.segments[0]; double size=GrowthView.CameraSize(me.segments.Count,me.boosting,0);
   double padding=1920*.45/size; bool clear=false,blocked=false;
   foreach(var s in state.snakes.Skip(1))
    for(int i=1;s.alive && i<s.segments.Count && i<s.strengthWeakSegments.Count;i++)
    {
     if(!s.strengthWeakSegments[i])continue;var p=s.segments[i];double dx=p.x-center.x,dy=p.y-center.y,d=dx*dx+dy*dy;if(d<4||d>=radius*radius)continue;
     double up=(.76-29)*Math.Cos(70*Math.PI/180)+(dy+10.5)*Math.Sin(70*Math.PI/180);
     double x=540+dx*960/size,y=960-up*960/size;
     if(x<27||x>=1053||y<27||y>=1893)continue;
     bool covered=false;
     foreach(var r in new[]{(48d,50d,984d,188d),(790d,285d,240d,240d),(55d,285d,215d,76d),(100d,1790d,880d,100d)})
      if(x>=r.Item1-padding && x<r.Item1+r.Item3+padding && y>=r.Item2-padding && y<r.Item2+r.Item4+padding){covered=true;break;}
     if(covered)blocked=true;else clear=true;
    }
   samples++; if(!clear&&!blocked)continue;eligible++;if(clear&&blocked)mixed++;else if(clear)clearOnly++;else blockedOnly++;
  }
  if(w.PlayerSegmentsEaten>0)gotBite++;
 }
 Console.WriteLine($"radius={radius} first={first} policy={policy} seeds={seedStart}..{seedStart+n-1} samples={samples} eligible={eligible} clearOnly={clearOnly} mixed={mixed} blockedOnly={blockedOnly} gotBite={gotBite}");
}
'''
with tempfile.TemporaryDirectory(prefix='snake-first-bite-hud-') as directory:
    folder = Path(directory); shutil.copytree(source, folder / 'Core')
    digest = hashlib.sha256()
    for file in sorted((folder / 'Core').glob('*.cs')):
        digest.update(file.name.encode() + b'\0' + file.read_bytes() + b'\0')
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print('core_sha256=' + digest.hexdigest(), flush=True)
    print('Approximate fixed-input samples; not independent players or device observations.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seeds), str(args.radius), str(args.seed_start)], check=False).returncode)
