#!/usr/bin/env python3
"""Explore bounded account-growth curves on a temporary v16 copy.

This does not implement persistence, rewards, matchmaking or a release rule.
Modes: 0 current v16; 1 base P/H plus growth with unchanged opening P;
2 mode 1 plus the same power growth during the opening; 3 half-size growth;
4 the implemented local-growth candidate for comparison with mode 3.
Fixed scripted inputs and diverging simulations do not establish player balance.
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
if not 1 <= args.seeds <= 10000: parser.error('seeds must be 1..10000')
if not 1 <= args.seed_start <= 2147483647 - args.seeds: parser.error('invalid seed-start')
root = Path(__file__).resolve().parent.parent
program = r'''using SnakeClub.Core;
int n=int.Parse(args[0]), start=int.Parse(args[1]);
foreach(var row in new[]{(0,1),(1,21),(1,41),(2,21),(2,41),(3,21),(3,41),(4,21),(4,41)})
{
 int mode=row.Item1,level=row.Item2;
 int powerDelta=mode==0?0:Math.Min(mode>=3?10:20,(level-1)/(mode>=3?4:2));
 int hardnessDelta=mode==0?0:Math.Min(mode>=3?40:80,(level-1)*(mode>=3?1:2));
 var p=new StrengthInputs{basePower=120+powerDelta,hardness=80+hardnessDelta,length=16,speed=300,baseSpeed=300,randomFactor=1000,operationFactor=1000};
 BodyStrength.TryCalculate(p,15,out var tail);
 Console.WriteLine($"math mode={mode} level={level} power={p.basePower} hardness={p.hardness} tailDefense={tail.defense} startingOpponentAttack=100 firstEdibleSegment={BodyStrength.FirstEdibleBodySegment(p,100)} (16 means no eligible body)");
}
foreach(bool first in new[]{false,true}) for(int policy=0;policy<4;policy++)
foreach(var experiment in new[]{(0,1),(1,21),(1,41),(2,21),(2,41),(3,21),(3,41),(4,21),(4,41)})
{
 int mode=experiment.Item1,level=experiment.Item2;
 PveFixedWorld.EvalGrowthMode=mode;PveFixedWorld.EvalGrowthLevel=level;
 int bit15=0,damage15=0,dead15=0,dead60=0,wins60=0,finished60=0,beforeBite=0;
 long eaten15=0,lost15=0,eaten60=0,lost60=0,kills60=0;
 for(int seed=start;seed<start+n;seed++)
 {
  var w=new PveFixedWorld(seed,first,null,true,localAdvantage:true,localOpeningFood:true,
   localOpeningEncounter:true,localRecoverySupply:true,localSafeRecovery:true,localAlignedStart:true,
   localCappedStart:true,localStableBlocked:true,localRecoveryPriority:true,localSqueezeEscape:true,
   localMultiBite:true,localHeadTieAfterBite:true,localOpeningBoost:true,localFreeBoost:true,
   localOpeningDefense:true,localOpeningFruit:true,localGrowthLevel:mode==4?level:0);
  if(w.RulesVersion!=(mode==4?PveFixedRecording.LocalStrengthGrowthRules:PveFixedRecording.LocalStrengthOpeningFruitRules))throw new Exception("Unexpected baseline");
  byte heading=0;bool seen15=false,damagedFirst=false;
  while(!w.Finished && w.Tick<1200)
  {
   if(w.Tick%8==0 && policy!=0)
   {
    var me=w.Fighters[0].motion;long best=long.MaxValue;int tx=0,ty=0;
    if(policy==1 || policy==3) foreach(var f in w.Fruit) {int x=f.position.x-me.X,y=f.position.y-me.Y;long d=(long)x*x+(long)y*y;if(d<best){best=d;tx=x;ty=y;}}
    else foreach(var other in w.Fighters.Skip(1)){if(!other.alive||other.motion.Length<=PveFixedMotion.MinimumLength)continue;var p=other.motion.Segments[other.motion.Length-1];int x=p.x-me.X,y=p.y-me.Y;long d=(long)x*x+(long)y*y;if(d<best){best=d;tx=x;ty=y;}}
    if(best<long.MaxValue)heading=(byte)(((int)Math.Round(Math.Atan2(ty,tx)*128/Math.PI)+256)&255);
   }
   bool boost=policy==3 && w.Tick%80<30;
   w.Step(heading,boost,policy!=0);
   if(w.PlayerSegmentsEaten==0 && w.PlayerSegmentsLostToBites>0)damagedFirst=true;
   if(w.Tick==300){seen15=true;if(w.PlayerSegmentsEaten>0)bit15++;if(w.PlayerSegmentsLostToBites>0)damage15++;if(!w.Fighters[0].alive)dead15++;eaten15+=w.PlayerSegmentsEaten;lost15+=w.PlayerSegmentsLostToBites;}
  }
  if(!seen15){if(w.PlayerSegmentsEaten>0)bit15++;if(w.PlayerSegmentsLostToBites>0)damage15++;if(!w.Fighters[0].alive)dead15++;eaten15+=w.PlayerSegmentsEaten;lost15+=w.PlayerSegmentsLostToBites;}
  if(damagedFirst)beforeBite++;if(!w.Fighters[0].alive)dead60++;if(w.Finished){finished60++;if(w.Winner=="you")wins60++;}
  eaten60+=w.PlayerSegmentsEaten;lost60+=w.PlayerSegmentsLostToBites;kills60+=w.Fighters[0].kills;
 }
 Console.WriteLine($"first={first} policy={policy} mode={mode} level={level} seeds={start}..{start+n-1} bit15={bit15} damage15={damage15} dead15={dead15} eaten15={eaten15} lost15={lost15} damageBeforeBite={beforeBite} dead60={dead60} finished60={finished60} wins60={wins60} eaten60={eaten60} lost60={lost60} kills60={kills60}");
}
'''
with tempfile.TemporaryDirectory(prefix='snake-local-growth-eval-') as directory:
    folder=Path(directory)
    shutil.copytree(root/'unity/Assets/Snake/Core', folder/'Core')
    digest=hashlib.sha256()
    for item in sorted((folder/'Core').glob('*.cs')):
        digest.update(item.name.encode()+b'\0'+item.read_bytes()+b'\0')
    path=folder/'Core/PveFixedWorld.cs'; code=path.read_text()
    def replace_once(before,after):
        global code
        if code.count(before)!=1: raise SystemExit('Evaluation hook changed: '+before)
        code=code.replace(before,after,1)
    replace_once('        public bool LocalOpportunitySpawn { get; }', '''        public static int EvalGrowthMode, EvalGrowthLevel;
        private static int EvalPowerDelta => EvalGrowthMode == 0 || EvalGrowthMode == 4 ? 0 : Math.Min(EvalGrowthMode == 3 ? 10 : 20, Math.Max(0, EvalGrowthLevel - 1) / (EvalGrowthMode == 3 ? 4 : 2));
        private static int EvalHardnessDelta => EvalGrowthMode == 0 || EvalGrowthMode == 4 ? 0 : Math.Min(EvalGrowthMode == 3 ? 40 : 80, Math.Max(0, EvalGrowthLevel - 1) * (EvalGrowthMode == 3 ? 1 : 2));
        public bool LocalOpportunitySpawn { get; }''')
    replace_once('strengthSnapshot.EffectivePower : localGrowthLevel > 0 ? StrengthLocalGrowth.BasePower(localGrowthLevel) : localAdvantage ? 120 : 100;', 'strengthSnapshot.EffectivePower : localGrowthLevel > 0 ? StrengthLocalGrowth.BasePower(localGrowthLevel) : localAdvantage ? 120 + EvalPowerDelta : 100;')
    replace_once('strengthSnapshot.EffectiveHardness : localGrowthLevel > 0 ? StrengthLocalGrowth.Hardness(localGrowthLevel) : localAdvantage ? 80 : 0;', 'strengthSnapshot.EffectiveHardness : localGrowthLevel > 0 ? StrengthLocalGrowth.Hardness(localGrowthLevel) : localAdvantage ? 80 + EvalHardnessDelta : 0;')
    replace_once('LocalOpeningBoost && Tick <= 300 ? 140 : StrengthBasePower', 'LocalOpeningBoost && Tick <= 300 ? 140 + (EvalGrowthMode == 2 ? EvalPowerDelta : 0) : StrengthBasePower')
    path.write_text(code)
    (folder/'Program.cs').write_text(program)
    (folder/'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print('core_sha256='+digest.hexdigest(),flush=True)
    print('Modes 0-3 are temporary modified v16; mode 4 is the isolated implementation. No persistence, rewards, human, device or causal inference.',flush=True)
    raise SystemExit(subprocess.run(['dotnet','run','--project',str(folder/'Eval.csproj'),'-c','Release','--',str(args.seeds),str(args.seed_start)],check=False).returncode)
