#!/usr/bin/env python3
"""Measure whether the first-bite guide's deliberate close-range floor hides it.

ArenaRenderer only lights the first-bite ring for an edible body segment whose
squared distance is >= 4, i.e. at least 2 world units from the player head. The
open question was whether that floor can leave the player without guidance at
contact. Using fixed scripted inputs, this counts, before the first body bite,
every sampled frame with edible body and whether any edible segment sits in the
[2, 15) ring band. A frame is a "dead-zone-only blackout" only when edible body
exists but every edible segment is closer than 2 world units. Scripted policies
are straight, nearest fruit, nearest tail and sustained boost; results are not
human or device observations, and the policies are not adaptive players.

Reproduce: python3 scripts/evaluate-first-bite-contact-band.py --seeds 200 --seed-start 1
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
parser.add_argument('--seed-start', type=int, default=1)
args = parser.parse_args()
if not 1 <= args.seeds <= 10000: parser.error('seeds must be 1..10000')
if not 1 <= args.seed_start <= 2147483647 - args.seeds: parser.error('seed-start is out of range')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int n=int.Parse(args[0]); int seedStart=int.Parse(args[1]);
foreach(bool first in new[]{true,false}) for(int policy=0;policy<4;policy++)
{
 int games=0,gamesWithBite=0,framesEdible=0,framesGlobalOff=0,framesDeadZoneOnly=0,framesFarOnly=0;
 int gamesGlobalOffLast20=0;
 for(int seed=seedStart;seed<seedStart+n;seed++)
 {
  var w=new PveFixedWorld(seed,first,null,true,localAdvantage:true,localOpeningFood:true,
   localOpeningEncounter:true,localRecoverySupply:true,localSafeRecovery:true,localAlignedStart:true,
   localCappedStart:true,localStableBlocked:true,localRecoveryPriority:true,localSqueezeEscape:true,
   localMultiBite:true,localHeadTieAfterBite:true,localOpeningBoost:true,localFreeBoost:true,
   localOpeningDefense:true,localOpeningFruit:true,localGrowthLevel:1,localMultiOpening:true,localProtectedBite:true);
  byte heading=0; bool globalOffLast20=false; var history=new List<bool>();
  while(!w.Finished && w.Tick<1200 && w.PlayerSegmentsEaten==0)
  {
   if(w.Tick%8==0 && (policy==1||policy==2))
   {
    var st=w.RenderState(); var p=st.snakes[0].segments[0]; double best=double.MaxValue,tx=0,ty=0;
    if(policy==1) foreach(var f in w.Fruit){double dx=f.position.x/1000.0-p.x,dy=f.position.y/1000.0-p.y,d=dx*dx+dy*dy;if(d<best){best=d;tx=dx;ty=dy;}}
    else foreach(var s in st.snakes.Skip(1)){if(!s.alive||s.segments.Count<=5)continue;var t=s.segments[^1];double dx=t.x-p.x,dy=t.y-p.y,d=dx*dx+dy*dy;if(d<best){best=d;tx=dx;ty=dy;}}
    if(best<double.MaxValue)heading=(byte)(((int)Math.Round(Math.Atan2(ty,tx)*128/Math.PI)+256)&255);
   }
   w.Step(heading,policy==3,true);
   bool bitNow=w.PlayerSegmentsEaten>0;
   if(w.Finished||!w.Fighters[0].alive)break;
   if(w.Tick%2!=0)continue;
   var state=w.RenderState();
   if(!string.IsNullOrEmpty(state.strengthHeadThreat))continue;
   var me=state.snakes[0].segments[0];
   bool anyEdible=false,inBand=false,anyNear=false,anyFar=false;
   foreach(var s in state.snakes.Skip(1))
    for(int i=1;s.alive&&i<s.segments.Count&&i<s.strengthWeakSegments.Count;i++)
    {
     if(!s.strengthWeakSegments[i])continue;
     anyEdible=true; var pt=s.segments[i];
     double dx=pt.x-me.x,dy=pt.y-me.y,d=Math.Sqrt(dx*dx+dy*dy);
     if(d>=2.0&&d<15.0)inBand=true; if(d<2.0)anyNear=true; if(d>=15.0)anyFar=true;
    }
   if(!anyEdible){if(!bitNow)history.Add(false);continue;}
   framesEdible++;
   bool globalOff=!inBand;
   if(globalOff){framesGlobalOff++;if(anyNear)framesDeadZoneOnly++;if(anyFar)framesFarOnly++;}
   if(bitNow)
   {
    for(int k=Math.Max(0,history.Count-20);k<history.Count;k++) if(history[k]){globalOffLast20=true;break;}
    if(globalOffLast20)gamesGlobalOffLast20++;
    break;
   }
   history.Add(globalOff);
  }
  games++; if(w.PlayerSegmentsEaten>0)gamesWithBite++;
 }
 Console.WriteLine($"first={first} policy={policy} games={games} gamesWithBite={gamesWithBite} framesEdible={framesEdible} framesGlobalOff={framesGlobalOff} framesDeadZoneOnly={framesDeadZoneOnly} framesFarOnly={framesFarOnly} gamesGlobalOffLast20BeforeBite={gamesGlobalOffLast20}");
}
'''
with tempfile.TemporaryDirectory(prefix='snake-first-bite-band-') as directory:
    folder = Path(directory); shutil.copytree(source, folder / 'Core')
    digest = hashlib.sha256()
    for file in sorted((folder / 'Core').glob('*.cs')):
        digest.update(file.name.encode() + b'\0' + file.read_bytes() + b'\0')
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print('core_sha256=' + digest.hexdigest(), flush=True)
    print('Fixed scripted inputs only; framesDeadZoneOnly>0 would mean the 2-unit floor hid guidance while edible body existed.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seeds), str(args.seed_start)], check=False).returncode)
