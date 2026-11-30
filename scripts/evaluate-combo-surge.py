#!/usr/bin/env python3
"""Compare a temporary combo buff candidate against actual offline v16 rules.

The isolated candidate gives the player +5% operation strength for 3 seconds
on a second real bite within 3 seconds without damage. It cannot stack with
a stronger loop buff, and can trigger at most once every 15 seconds. It is
injected only into a temporary source copy: no game or server rules change.
With --attack-only, the candidate increases only attack and never defense,
and is suppressed while the existing loop buff is active.
Two simple bots pursue the nearest fruit or opponent tail, without boosting,
for at most 60 seconds. Their results do not represent human players or prove
causality once paths and random state diverge.
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
parser.add_argument('--attack-only', action='store_true')
parser.add_argument('--attack-factor', type=int, default=1050, help='attack-only multiplier in thousandths (1000..1200)')
args = parser.parse_args()
if not 1 <= args.seeds <= 10000:
    parser.error('seeds must be 1..10000')
if not 1000 <= args.attack_factor <= 1200 or (not args.attack_only and args.attack_factor != 1050):
    parser.error('--attack-factor must be 1000..1200 and requires --attack-only')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int n = int.Parse(args[0]); bool attackOnly = args[1] == "1"; int attackFactor = int.Parse(args[2]);
foreach(bool first in new[]{true,false}) foreach(bool chase in new[]{false,true}) foreach(bool candidate in new[]{false,true}) {
 int biteGames=0, triggerGames=0, triggers=0, deaths=0, wins=0; long eaten=0, lost=0, length=0, ticks=0, activeSamples=0, newWeakSamples=0, nearWeakSamples=0;
 for(int seed=1;seed<=n;seed++) {
  var w = new PveFixedWorld(seed,first,null,true,null,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true);
  w.DiagnosticComboCandidate=candidate; w.DiagnosticAttackOnly=attackOnly; w.DiagnosticAttackFactor=attackFactor; byte heading=0; int priorTriggers=0, lastTrigger=-10000;
  var strengthFor=typeof(PveFixedWorld).GetMethod("StrengthFor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
  while(!w.Finished && w.Tick<1200) {
   if(w.Tick%8==0) { var s=w.RenderState(); var h=s.snakes[0].segments[0]; double best=double.PositiveInfinity; Point dest=default;
    if(chase) { foreach(var other in s.snakes.Skip(1)) if(other.alive && other.segments.Count>1) { var p=other.segments[^1]; var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;} } }
    else foreach(var f in w.Fruit) {var p=new Point(f.position.x/1000f,f.position.y/1000f);var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;}}
    if(double.IsFinite(best)) heading=(byte)(((int)Math.Round(Math.Atan2(dest.y-h.y,dest.x-h.x)*128/Math.PI)+256)&255);
   }
   w.Step(heading,false,true);
   if(candidate && attackOnly && w.Tick%20==0 && w.Fighters[0].alive && w.Fighters[0].ProtectionTicks==0) {
    var p=(StrengthInputs)strengthFor.Invoke(w,new object[]{w.Fighters[0]})!;
    if(p.diagnosticAttackFactor>1000 && BodyStrength.TryCalculate(p,0,out var boosted)) {
     activeSamples++; p.diagnosticAttackFactor=1000; BodyStrength.TryCalculate(p,0,out var normal);
     bool any=false, near=false; var head=w.Fighters[0].motion.Segments[0];
     foreach(var other in w.Fighters.Skip(1)) {
      if(!other.alive || other.ProtectionTicks>0 || other.motion.Length<=PveFixedMotion.MinimumLength) continue;
      var defense=(StrengthInputs)strengthFor.Invoke(w,new object[]{other})!;
      for(int part=1;part<other.motion.Length;part++) {
       if(!BodyStrength.TryCalculate(defense,part,out var body) || BodyStrength.CanEat(normal.attack,body.defense) || !BodyStrength.CanEat(boosted.attack,body.defense)) continue;
       any=true; var point=other.motion.Segments[part]; long dx=(long)point.x-head.x,dy=(long)point.y-head.y;
       if(dx*dx+dy*dy<=10000L*10000L) near=true;
      }
     }
     if(any)newWeakSamples++; if(near)nearWeakSamples++;
    }
   }
   if(w.DiagnosticComboTriggers != priorTriggers) {
    if(!candidate || w.DiagnosticComboTriggers != priorTriggers+1 || w.Tick-lastTrigger<300 ||
       w.LastPlayerAttackTick!=w.Tick || w.LastPlayerDamageTick==w.Tick)
     throw new InvalidOperationException("Candidate trigger violated event or cooldown bounds");
    var input=(StrengthInputs)strengthFor.Invoke(w,new object[]{w.Fighters[0]})!;
    bool loop=w.StrengthLoopTicks("you")>0;
    if(input.operationFactor != (loop ? 1100 : attackOnly ? 1000 : 1050) ||
       input.diagnosticAttackFactor != (attackOnly && !loop ? attackFactor : 1000))
     throw new InvalidOperationException("Candidate operation buff did not follow non-stacking rule");
    if(attackOnly) {
     var neutral=input; neutral.diagnosticAttackFactor=1000;
     if(!BodyStrength.TryCalculate(input,0,out var actual) || !BodyStrength.TryCalculate(neutral,0,out var without) ||
        actual.defense!=without.defense || actual.attack<without.attack)
      throw new InvalidOperationException("Attack-only candidate changed defense or reduced attack");
    }
    priorTriggers=w.DiagnosticComboTriggers; lastTrigger=w.Tick;
   }
  }
  if(w.PlayerSegmentsEaten>0)biteGames++; if(w.DiagnosticComboTriggers>0)triggerGames++;
  triggers+=w.DiagnosticComboTriggers; eaten+=w.PlayerSegmentsEaten; lost+=w.PlayerSegmentsLostToBites;
  if(!w.Fighters[0].alive)deaths++; if(w.Finished && w.Winner=="you")wins++;
  length+=w.Fighters[0].motion.Length; ticks+=w.Tick;
 }
 Console.WriteLine($"first={first} policy={(chase?"tail":"fruit")} attackOnly={attackOnly} factor={attackFactor} candidate={candidate} n={n} biteGames={biteGames} triggerGames={triggerGames} triggers={triggers} deaths={deaths} wins={wins} eaten={eaten} lost={lost} length={length} ticks={ticks} activeSamples={activeSamples} newWeakSamples={newWeakSamples} nearWeakSamples={nearWeakSamples}");
}
'''

with tempfile.TemporaryDirectory(prefix='snake-combo-surge-') as temp:
    folder = Path(temp)
    shutil.copytree(source, folder / 'Core')
    fingerprint = hashlib.sha256()
    for item in sorted((folder / 'Core').glob('*.cs')):
        fingerprint.update(item.name.encode('utf-8') + b'\0' + item.read_bytes() + b'\0')
    world_path = folder / 'Core/PveFixedWorld.cs'
    world = world_path.read_text()
    def replace_once(before, after):
        global world
        if world.count(before) != 1:
            raise SystemExit('Temporary combo fixture hook changed: ' + repr(before[:100]))
        world = world.replace(before, after, 1)
    before = '        private readonly int[] strengthBuffTicks = new int[8];'
    replace_once(before, before + '''
        // Diagnostic-only candidate: never copied back into the project.
        public bool DiagnosticComboCandidate, DiagnosticAttackOnly;
        public int DiagnosticAttackFactor;
        public int DiagnosticComboTriggers;
        private int diagnosticComboLast = -1, diagnosticComboUntil = -1, diagnosticComboReady;
''')
    before = '            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : 1000'
    replace_once(before, '''            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : !DiagnosticAttackOnly && DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil ? 1050 : 1000,
            diagnosticAttackFactor = DiagnosticAttackOnly && DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil && StrengthLoopTicks(fighter.id) == 0 ? DiagnosticAttackFactor : 1000''')
    before = '                foreach (var bite in bites) RecordStrengthBite(bite);'
    replace_once(before, before + '''
                if (DiagnosticComboCandidate && fighters[0].alive)
                {
                    if (LastPlayerDamageTick == Tick) diagnosticComboLast = -1;
                    else if (LastPlayerAttackTick == Tick)
                    {
                        if (diagnosticComboLast >= 0 && Tick - diagnosticComboLast <= 60 && Tick >= diagnosticComboReady)
                        { DiagnosticComboTriggers++; diagnosticComboUntil = Tick + 60; diagnosticComboReady = Tick + 300; }
                        diagnosticComboLast = Tick;
                    }
                }
''')
    world_path.write_text(world)
    body_path = folder / 'Core/BodyStrength.cs'
    body = body_path.read_text()
    before = '        public int basePower, matchLevel, length, hardness;'
    if body.count(before) != 1: raise SystemExit('Temporary strength field hook changed')
    body = body.replace(before, before + '\n        public int diagnosticAttackFactor;', 1)
    before = '            int defense = (strength * body / 1000 + strength * hardness / 1000) * effect / 1000;'
    if body.count(before) != 1: raise SystemExit('Temporary attack calculation hook changed')
    body = body.replace(before, '            attack = attack * Math.Max(1000, Math.Min(1200, input.diagnosticAttackFactor)) / 1000;\n' + before, 1)
    body_path.write_text(body)
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'baseline_core_sha256={fingerprint.hexdigest()} seeds=1..{args.seeds}', flush=True)
    print('Temporary candidate; scripted inputs only, not human or device evidence.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seeds), '1' if args.attack_only else '0', str(args.attack_factor)], check=False).returncode)
