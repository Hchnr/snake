#!/usr/bin/env python3
"""Compare a temporary combo buff candidate against actual offline v16 rules.

The isolated candidate gives the player +5% operation strength for 3 seconds
on a second real bite within 3 seconds without damage. It cannot stack with
a stronger loop buff, and can trigger at most once every 15 seconds. It is
injected only into a temporary source copy: no game or server rules change.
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
args = parser.parse_args()
if not 1 <= args.seeds <= 10000:
    parser.error('seeds must be 1..10000')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int n = int.Parse(args[0]);
foreach(bool first in new[]{true,false}) foreach(bool chase in new[]{false,true}) foreach(bool candidate in new[]{false,true}) {
 int biteGames=0, triggerGames=0, triggers=0, deaths=0, wins=0; long eaten=0, lost=0, length=0, ticks=0;
 for(int seed=1;seed<=n;seed++) {
  var w = new PveFixedWorld(seed,first,null,true,null,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true,true);
  w.DiagnosticComboCandidate=candidate; byte heading=0; int priorTriggers=0, lastTrigger=-10000;
  var strengthFor=typeof(PveFixedWorld).GetMethod("StrengthFor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
  while(!w.Finished && w.Tick<1200) {
   if(w.Tick%8==0) { var s=w.RenderState(); var h=s.snakes[0].segments[0]; double best=double.PositiveInfinity; Point dest=default;
    if(chase) { foreach(var other in s.snakes.Skip(1)) if(other.alive && other.segments.Count>1) { var p=other.segments[^1]; var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;} } }
    else foreach(var f in w.Fruit) {var p=new Point(f.position.x/1000f,f.position.y/1000f);var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;}}
    if(double.IsFinite(best)) heading=(byte)(((int)Math.Round(Math.Atan2(dest.y-h.y,dest.x-h.x)*128/Math.PI)+256)&255);
   }
   w.Step(heading,false,true);
   if(w.DiagnosticComboTriggers != priorTriggers) {
    if(!candidate || w.DiagnosticComboTriggers != priorTriggers+1 || w.Tick-lastTrigger<300 ||
       w.LastPlayerAttackTick!=w.Tick || w.LastPlayerDamageTick==w.Tick)
     throw new InvalidOperationException("Candidate trigger violated event or cooldown bounds");
    var input=(StrengthInputs)strengthFor.Invoke(w,new object[]{w.Fighters[0]})!;
    if(input.operationFactor != (w.StrengthLoopTicks("you")>0 ? 1100 : 1050))
     throw new InvalidOperationException("Candidate operation buff did not follow non-stacking rule");
    priorTriggers=w.DiagnosticComboTriggers; lastTrigger=w.Tick;
   }
  }
  if(w.PlayerSegmentsEaten>0)biteGames++; if(w.DiagnosticComboTriggers>0)triggerGames++;
  triggers+=w.DiagnosticComboTriggers; eaten+=w.PlayerSegmentsEaten; lost+=w.PlayerSegmentsLostToBites;
  if(!w.Fighters[0].alive)deaths++; if(w.Finished && w.Winner=="you")wins++;
  length+=w.Fighters[0].motion.Length; ticks+=w.Tick;
 }
 Console.WriteLine($"first={first} policy={(chase?"tail":"fruit")} candidate={candidate} n={n} biteGames={biteGames} triggerGames={triggerGames} triggers={triggers} deaths={deaths} wins={wins} eaten={eaten} lost={lost} length={length} ticks={ticks}");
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
        public bool DiagnosticComboCandidate;
        public int DiagnosticComboTriggers;
        private int diagnosticComboLast = -1, diagnosticComboUntil = -1, diagnosticComboReady;
''')
    before = '            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : 1000'
    replace_once(before, '            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil ? 1050 : 1000')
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
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'baseline_core_sha256={fingerprint.hexdigest()} seeds=1..{args.seeds}', flush=True)
    print('Temporary candidate; scripted inputs only, not human or device evidence.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seeds)], check=False).returncode)
