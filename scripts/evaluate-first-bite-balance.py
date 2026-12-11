#!/usr/bin/env python3
"""Compare complete offline rounds with simple scripted controls.

Policies are straight, chase nearest fruit, chase nearest opponent tail and
straight with sustained boost. Results do not represent real players or devices.
Different rules can consume random numbers differently and diverge afterwards.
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
if not 1 <= args.seeds <= 10000 or not 1 <= args.seed_start <= 2147483647 - args.seeds:
    parser.error('seeds must be 1..10000 and seed-start must be a positive in-range integer')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int start=int.Parse(args[0]), n=int.Parse(args[1]);
string Median(List<int> samples) {if(samples.Count==0)return "none";samples.Sort();int k=samples.Count/2;return samples.Count%2==1?samples[k].ToString():((samples[k-1]+samples[k])/2.0).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);}
foreach(int level in new[]{0,1,41}) foreach(bool prot in (level==0?new[]{false}:new[]{false,true})) foreach(bool first in new[]{true,false}) foreach(string policy in new[]{"straight","fruit","tail","boost"}) {
 int fruitGames=0,biteGames=0,noBiteDeaths=0,dead15=0,deadEnd=0,wins=0,ties=0,biteSteps=0; long eaten=0,lost=0;
 var firstFruit=new List<int>(); var firstBite=new List<int>();
 for(int seed=start;seed<start+n;seed++) {
  var w=new PveFixedWorld(seed,first,null,true,null,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,
      localGrowthLevel:level,localMultiOpening:level>0,localProtectedBite:prot);
  string expected=level==0?PveFixedRecording.LocalStrengthOpeningFruitRules:prot?PveFixedRecording.LocalStrengthProtectedBiteRules:PveFixedRecording.LocalStrengthMultiGrowthRules;
  if(w.RulesVersion!=expected || w.LocalGrowthLevel!=level) throw new InvalidOperationException("wrong rules");
  int fruitTick=-1,biteTick=-1; byte heading=0; bool recorded15=false;
  while(!w.Finished) {
   if((policy=="fruit"||policy=="tail") && w.Tick%8==0) {
    var s=w.RenderState();var h=s.snakes[0].segments[0]; double nearest=double.PositiveInfinity; Point dest=default;
    if(policy=="fruit") foreach(var f in w.Fruit){var p=new Point(f.position.x/1000f,f.position.y/1000f);double x=p.x-h.x,y=p.y-h.y,d=x*x+y*y;if(d<nearest){nearest=d;dest=p;}}
    else foreach(var o in s.snakes.Skip(1))if(o.alive&&o.segments.Count>1){var p=o.segments[^1];double x=p.x-h.x,y=p.y-h.y,d=x*x+y*y;if(d<nearest){nearest=d;dest=p;}}
    if(double.IsFinite(nearest))heading=(byte)(((int)Math.Round(Math.Atan2(dest.y-h.y,dest.x-h.x)*128/Math.PI)+256)&255);
   }
   w.Step(heading,policy=="boost",true);
   if(fruitTick<0 && w.LastPlayerFruitTick==w.Tick)fruitTick=w.Tick;
   if(w.LastPlayerAttackTick==w.Tick){if(biteTick<0)biteTick=w.Tick;biteSteps++;}
   if(w.Tick==300){recorded15=true;if(!w.Fighters[0].alive)dead15++;}
  }
  if(!recorded15&&!w.Fighters[0].alive)dead15++;
  if(fruitTick>0){fruitGames++;firstFruit.Add(fruitTick);} if(biteTick>0){biteGames++;firstBite.Add(biteTick);}
  if(!w.Fighters[0].alive){deadEnd++;if(biteTick<0)noBiteDeaths++;}
  if(w.Winner=="you")wins++; else if(w.Winner=="")ties++;
  eaten+=w.PlayerSegmentsEaten;lost+=w.PlayerSegmentsLostToBites;
 }
 Console.WriteLine($"rules={(level==0?"v16":prot?$"protected-l{level}":$"multi-growth-l{level}")} first={first} policy={policy} games={n} fruitGames={fruitGames} firstFruitMedianTicks={Median(firstFruit)} biteGames={biteGames} firstBiteMedianTicks={Median(firstBite)} noBiteDeaths={noBiteDeaths} dead15={dead15} deadEnd={deadEnd} wins={wins} ties={ties} biteSteps={biteSteps} eaten={eaten} lost={lost}");
}
'''
with tempfile.TemporaryDirectory(prefix='snake-balance-eval-') as temp:
    folder=Path(temp)
    shutil.copytree(source,folder/'Core')
    fingerprint=hashlib.sha256()
    for item in sorted((folder/'Core').glob('*.cs')):
        fingerprint.update(item.name.encode()+b'\0'+item.read_bytes()+b'\0')
    (folder/'Program.cs').write_text(program)
    (folder/'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'core_sha256={fingerprint.hexdigest()} seeds={args.seed_start}..{args.seed_start+args.seeds-1}',flush=True)
    print('Complete rounds; scripted input only; tick rate 20/s; not human or device evidence.',flush=True)
    raise SystemExit(subprocess.run(['dotnet','run','--project',str(folder/'Eval.csproj'),'-c','Release','--',str(args.seed_start),str(args.seeds)],check=False).returncode)
