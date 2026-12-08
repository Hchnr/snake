#!/usr/bin/env python3
"""Compare temporary combo candidates against offline v16 or current growth rules.

The isolated candidate gives the player +5% operation strength for 3 seconds
on a second real bite within 3 seconds without damage. It cannot stack with
a stronger loop buff, and can trigger at most once every 15 seconds. It is
injected only into a temporary source copy: no game or server rules change.
With --attack-only, the candidate increases only attack and never defense,
and is suppressed while the existing loop buff is active.
With --defense-only, it increases only defense, is suppressed by the loop
buff, and ends after the first actual body damage or its three-second timeout.
With --one-hit-cap, each simultaneous successful bite against the player is
capped to one removed segment; the effect ends after that damage step.
With --trigger-first, the first real bite after the cooldown triggers it
instead of requiring two bites in three seconds.
With --bite-growth, a successful bite grants one extra body segment, at most
four times per match and at least 15 seconds apart; no extra XP is granted.
With --boost-recharge, two real bites within three seconds without damage grant
one second of optional free boost, capped at four seconds per match and eight
seconds remaining, with a 15-second cooldown. This is diagnostic-only.
With --boost-bank, unused earned boost is held in a bounded reserve and moves
into the ordinary eight-second allowance as it is used; this lets a player see
an earned reward even when the allowance is still full. It requires
--boost-recharge. With --protected-growth LEVEL, use the current four-direction
protected-bite practice rules at that local level instead of older v16 rules.
Two simple bots pursue the nearest fruit or opponent tail for at most 60
seconds; --boost-pattern changes their scripted boost. Their results do not
represent human players or prove causality once paths and random state diverge.
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--seeds', type=int, default=200)
group = parser.add_mutually_exclusive_group()
group.add_argument('--attack-only', action='store_true')
group.add_argument('--defense-only', action='store_true')
group.add_argument('--one-hit-cap', action='store_true')
group.add_argument('--bite-growth', action='store_true')
group.add_argument('--boost-recharge', action='store_true')
parser.add_argument('--attack-factor', type=int, default=1050, help='attack-only multiplier in thousandths (1000..1200)')
parser.add_argument('--defense-factor', type=int, default=1050, help='defense-only multiplier in thousandths (1000..1200)')
parser.add_argument('--boost-pattern', choices=('none', 'periodic', 'always'), default='none')
parser.add_argument('--trigger-first', action='store_true')
parser.add_argument('--protected-growth', type=int, choices=range(1, 42), metavar='LEVEL', help='evaluate current protected-bite rules at local level 1..41')
parser.add_argument('--boost-bank', action='store_true', help='hold earned boost until the normal allowance has room')
args = parser.parse_args()
if args.boost_bank and not args.boost_recharge:
    parser.error('--boost-bank requires --boost-recharge')
if not 1 <= args.seeds <= 10000:
    parser.error('seeds must be 1..10000')
if not 1000 <= args.attack_factor <= 1200 or (not args.attack_only and args.attack_factor != 1050):
    parser.error('--attack-factor must be 1000..1200 and requires --attack-only')
if not 1000 <= args.defense_factor <= 1200 or (not args.defense_only and args.defense_factor != 1050):
    parser.error('--defense-factor must be 1000..1200 and requires --defense-only')
source = Path(__file__).resolve().parent.parent / 'unity/Assets/Snake/Core'
program = r'''using SnakeClub.Core;
int n = int.Parse(args[0]); bool attackOnly = args[1] == "1"; int attackFactor = int.Parse(args[2]);
bool defenseOnly = args[3] == "1"; int defenseFactor = int.Parse(args[4]);
bool capOnly = args[5] == "1";
string boostPattern = args[6];
bool triggerFirst = args[7] == "1";
bool growthOnly = args[8] == "1";
bool boostRecharge = args[9] == "1";
int growthLevel = int.Parse(args[10]);
bool boostBank = args[11] == "1";
if(capOnly) {
 foreach(bool capped in new[]{false,true}) {
  var attacker=new PveFixedFighter("attacker",new PveFixedMotion(-11700,0,0,16));
  var defender=new PveFixedFighter("you",new PveFixedMotion(0,0,0,16));
  StrengthInputs power=new(){basePower=100,length=16,speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
  var defended=power; defended.diagnosticBiteCap=capped ? 1 : 0;
  var combat=new StrengthBodyCombat();
  var hits=combat.ResolveBuffered(0,new[]{attacker,defender},new[]{power,defended},true,true);
  int expected=capped ? 1 : 3;
  if(hits.Count!=1 || hits[0].removed!=expected || attacker.motion.Length!=16+expected || defender.motion.Length!=16-expected)
   throw new InvalidOperationException("Bite-cap fixture changed eligibility, actual loss or attacker growth incorrectly");
 }
 Console.WriteLine("PASS controlled real-body bite cap and attacker growth");
}
var baseline = new Dictionary<(bool first, bool chase, int seed), (int lost, int eaten, bool dead, bool won)>();
foreach(bool first in new[]{true,false}) foreach(bool chase in new[]{false,true}) foreach(bool candidate in new[]{false,true}) {
 int biteGames=0, triggerGames=0, triggers=0, consumed=0, savedGames=0, savedContacts=0, cappedGames=0, cappedSegments=0, growthGranted=0, boostGranted=0, boostUsed=0, boostGames=0, bankGames=0, bankRemaining=0, deaths=0, wins=0; long eaten=0, lost=0, length=0, ticks=0, activeSamples=0, newWeakSamples=0, nearWeakSamples=0;
 int lessLoss=0, sameLoss=0, moreLoss=0, savedDeath=0, newDeath=0, moreEaten=0, lessEaten=0;
 for(int seed=1;seed<=n;seed++) {
  StrengthBodyCombat.DiagnosticCappedSegments=0;
  var w = new PveFixedWorld(seed, first, null, true, null,
    localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true,
    localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true,
    localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
    localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true,
    localOpeningFruit: true, localGrowthLevel: growthLevel, localMultiOpening: growthLevel > 0,
    localProtectedBite: growthLevel > 0);
  if (growthLevel > 0 && w.RulesVersion != PveFixedRecording.LocalStrengthProtectedBiteRules)
   throw new InvalidOperationException("Protected growth fixture did not use current practice rules");
  w.DiagnosticComboCandidate=candidate; w.DiagnosticAttackOnly=attackOnly; w.DiagnosticAttackFactor=attackFactor;
  w.DiagnosticDefenseOnly=defenseOnly; w.DiagnosticDefenseFactor=defenseFactor; w.DiagnosticCapOnly=capOnly;
  w.DiagnosticTriggerFirst=triggerFirst; w.DiagnosticGrowthOnly=growthOnly; w.DiagnosticBoostRecharge=boostRecharge; w.DiagnosticBoostBank=boostBank;
  byte heading=0; int priorTriggers=0, priorConsumed=0, lastTrigger=-10000;
  var strengthFor=typeof(PveFixedWorld).GetMethod("StrengthFor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
  while(!w.Finished && w.Tick<1200) {
   if(w.Tick%8==0) { var s=w.RenderState(); var h=s.snakes[0].segments[0]; double best=double.PositiveInfinity; Point dest=default;
    if(chase) { foreach(var other in s.snakes.Skip(1)) if(other.alive && other.segments.Count>1) { var p=other.segments[^1]; var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;} } }
    else foreach(var f in w.Fruit) {var p=new Point(f.position.x/1000f,f.position.y/1000f);var dx=p.x-h.x;var dy=p.y-h.y;double d=dx*dx+dy*dy;if(d<best){best=d;dest=p;}}
    if(double.IsFinite(best)) heading=(byte)(((int)Math.Round(Math.Atan2(dest.y-h.y,dest.x-h.x)*128/Math.PI)+256)&255);
   }
   bool boost = boostPattern == "always" || (boostPattern == "periodic" && w.Tick % 80 < 30);
   w.Step(heading,boost,true);
   if(w.DiagnosticComboConsumed != priorConsumed) {
    if(!candidate || !(defenseOnly || capOnly) || w.DiagnosticComboConsumed != priorConsumed+1 ||
       w.LastPlayerDamageTick != w.Tick || w.DiagnosticComboConsumed > w.DiagnosticComboTriggers ||
       ((StrengthInputs)strengthFor.Invoke(w,new object[]{w.Fighters[0]})!).diagnosticDefenseFactor != 1000 ||
       ((StrengthInputs)strengthFor.Invoke(w,new object[]{w.Fighters[0]})!).diagnosticBiteCap != 0)
     throw new InvalidOperationException("Defense candidate consumed without real damage or stayed active after consumption");
    priorConsumed=w.DiagnosticComboConsumed;
   }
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
    if(input.operationFactor != (loop ? 1100 : attackOnly || defenseOnly || capOnly || growthOnly || boostRecharge ? 1000 : 1050) ||
       input.diagnosticAttackFactor != (attackOnly && !loop ? attackFactor : 1000) ||
       input.diagnosticDefenseFactor != (defenseOnly && !loop ? defenseFactor : 1000) ||
       input.diagnosticBiteCap != (capOnly ? 1 : 0))
     throw new InvalidOperationException("Candidate operation buff did not follow non-stacking rule");
    if(attackOnly) {
     var neutral=input; neutral.diagnosticAttackFactor=1000;
     if(!BodyStrength.TryCalculate(input,0,out var actual) || !BodyStrength.TryCalculate(neutral,0,out var without) ||
        actual.defense!=without.defense || actual.attack<without.attack)
      throw new InvalidOperationException("Attack-only candidate changed defense or reduced attack");
    }
    if(defenseOnly) {
     var neutral=input; neutral.diagnosticDefenseFactor=1000;
     if(!BodyStrength.TryCalculate(input,0,out var actual) || !BodyStrength.TryCalculate(neutral,0,out var without) ||
        actual.attack!=without.attack || actual.defense<without.defense)
      throw new InvalidOperationException("Defense-only candidate changed attack or reduced defense");
    }
    if(growthOnly && (w.DiagnosticGrowthGranted != w.DiagnosticComboTriggers || w.DiagnosticGrowthGranted > 4))
     throw new InvalidOperationException("Bite growth did not respect its four-use limit");
    priorTriggers=w.DiagnosticComboTriggers; lastTrigger=w.Tick;
   }
  }
  if(w.PlayerSegmentsEaten>0)biteGames++; if(w.DiagnosticComboTriggers>0)triggerGames++;
  var current=(w.PlayerSegmentsLostToBites,w.PlayerSegmentsEaten,!w.Fighters[0].alive,w.Finished && w.Winner=="you");
  if(!candidate) baseline[(first,chase,seed)]=current;
  else {
   var old=baseline[(first,chase,seed)];
   if(current.Item1<old.lost)lessLoss++;else if(current.Item1>old.lost)moreLoss++;else sameLoss++;
   if(old.dead && !current.Item3)savedDeath++; if(!old.dead && current.Item3)newDeath++;
   if(current.Item2>old.eaten)moreEaten++;else if(current.Item2<old.eaten)lessEaten++;
  }
  triggers+=w.DiagnosticComboTriggers; consumed+=w.DiagnosticComboConsumed;
  savedContacts+=w.DiagnosticSavedContacts; if(w.DiagnosticSavedContacts>0)savedGames++;
  cappedSegments+=StrengthBodyCombat.DiagnosticCappedSegments; if(StrengthBodyCombat.DiagnosticCappedSegments>0)cappedGames++;
  growthGranted+=w.DiagnosticGrowthGranted; boostGranted+=w.DiagnosticBoostGranted;
  bankRemaining+=w.DiagnosticBoostBanked; if(w.DiagnosticBoostBanked>0)bankGames++;
  if(w.DiagnosticBoostBanked < 0 || w.DiagnosticBoostBanked > w.DiagnosticBoostGranted || w.DiagnosticBoostBanked > 80)
   throw new InvalidOperationException("Boost reserve violated its limit");
  int earnedUsed=Math.Min(w.DiagnosticBoostGranted,Math.Max(0,w.FreeBoostTicksUsed-PveFixedWorld.FreeBoostDurationTicks));
  boostUsed+=earnedUsed; if(earnedUsed>0)boostGames++;
  if(w.DiagnosticBoostGranted>80 || w.FreeBoostRemaining>PveFixedWorld.FreeBoostDurationTicks || (!candidate && w.DiagnosticBoostGranted!=0) ||
     (boostBank && boostPattern == "none" && (w.FreeBoostTicksUsed != 0 || w.DiagnosticBoostBanked != w.DiagnosticBoostGranted)))
   throw new InvalidOperationException("Boost recharge violated allowance, reserve or baseline isolation");
  if(candidate && boostBank && boostPattern == "none" && current != baseline[(first,chase,seed)])
   throw new InvalidOperationException("Unused boost reserve changed the actual match outcome");
  eaten+=w.PlayerSegmentsEaten; lost+=w.PlayerSegmentsLostToBites;
  if(!w.Fighters[0].alive)deaths++; if(w.Finished && w.Winner=="you")wins++;
  length+=w.Fighters[0].motion.Length; ticks+=w.Tick;
 }
 Console.WriteLine($"first={first} policy={(chase?"tail":"fruit")} boost={boostPattern} attackOnly={attackOnly} factor={attackFactor} defenseOnly={defenseOnly} defenseFactor={defenseFactor} capOnly={capOnly} growthOnly={growthOnly} boostRecharge={boostRecharge} triggerFirst={triggerFirst} candidate={candidate} n={n} biteGames={biteGames} triggerGames={triggerGames} triggers={triggers} consumed={consumed} savedGames={savedGames} savedContacts={savedContacts} cappedGames={cappedGames} cappedSegments={cappedSegments} growthGranted={growthGranted} boostGranted={boostGranted} boostUsed={boostUsed} boostGames={boostGames} bankGames={bankGames} bankRemaining={bankRemaining} boostBank={boostBank} deaths={deaths} wins={wins} eaten={eaten} lost={lost} length={length} ticks={ticks} activeSamples={activeSamples} newWeakSamples={newWeakSamples} nearWeakSamples={nearWeakSamples} pairedLossLess/Same/More={lessLoss}/{sameLoss}/{moreLoss} pairedDeathAvoided/New={savedDeath}/{newDeath} pairedEatenMore/Less={moreEaten}/{lessEaten}");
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
        public bool DiagnosticComboCandidate, DiagnosticAttackOnly, DiagnosticDefenseOnly, DiagnosticCapOnly, DiagnosticTriggerFirst, DiagnosticGrowthOnly, DiagnosticBoostRecharge, DiagnosticBoostBank;
        public int DiagnosticAttackFactor, DiagnosticDefenseFactor;
        public int DiagnosticComboTriggers, DiagnosticComboConsumed, DiagnosticSavedContacts, DiagnosticGrowthGranted, DiagnosticBoostGranted, DiagnosticBoostBanked;
        private int diagnosticComboLast = -1, diagnosticComboUntil = -1, diagnosticComboReady;
''')
    before = '        public int FreeBoostRemaining => LocalFreeBoost ? Math.Max(0, FreeBoostDurationTicks + BoostReserveGranted - BoostReserveBanked - FreeBoostTicksUsed) : 0;'
    replace_once(before, '        public int FreeBoostRemaining => LocalFreeBoost ? Math.Max(0, FreeBoostDurationTicks + BoostReserveGranted - BoostReserveBanked + DiagnosticBoostGranted - DiagnosticBoostBanked - FreeBoostTicksUsed) : 0;')
    before = '            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : 1000'
    replace_once(before, '''            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : !DiagnosticAttackOnly && !DiagnosticDefenseOnly && !DiagnosticCapOnly && !DiagnosticGrowthOnly && !DiagnosticBoostRecharge && DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil ? 1050 : 1000,
            diagnosticAttackFactor = DiagnosticAttackOnly && DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil && StrengthLoopTicks(fighter.id) == 0 ? DiagnosticAttackFactor : 1000,
            diagnosticDefenseFactor = DiagnosticDefenseOnly && DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil && StrengthLoopTicks(fighter.id) == 0 ? DiagnosticDefenseFactor : 1000,
            diagnosticBiteCap = DiagnosticCapOnly && DiagnosticComboCandidate && fighter.id == "you" && Tick <= diagnosticComboUntil ? 1 : 0''')
    before = '                var bites = strengthCombat.ResolveBuffered(Tick, fighters, strengthInputs, LocalStableBlocked, LocalMultiBite, guardActive ? "you" : null, BirthProtectedBiteActive);'
    after = '''                bool diagnosticDefenseWasActive = strengthInputs[0].diagnosticDefenseFactor > 1000;
                bool diagnosticCapWasActive = strengthInputs[0].diagnosticBiteCap == 1;
''' + before + '''
                if (diagnosticDefenseWasActive)
                {
                    foreach (var contact in strengthCombat.AllBlockedContacts)
                    {
                        if (contact.defender != fighters[0].id || contact.segment <= 0) continue;
                        int attackerIndex = Array.FindIndex(fighters, actor => actor.id == contact.attacker);
                        if (attackerIndex < 0) continue;
                        var neutral = strengthInputs[0]; neutral.diagnosticDefenseFactor = 1000;
                        if (BodyStrength.TryCalculate(strengthInputs[attackerIndex], 0, out var attackerPower) &&
                            BodyStrength.TryCalculate(neutral, contact.segment, out var baseDefense) &&
                            BodyStrength.TryCalculate(strengthInputs[0], contact.segment, out var boostedDefense) &&
                            BodyStrength.CanEat(attackerPower.attack, baseDefense.defense) &&
                            !BodyStrength.CanEat(attackerPower.attack, boostedDefense.defense)) DiagnosticSavedContacts++;
                    }
                }
                if (diagnosticCapWasActive)
                    foreach (var bite in bites)
                        if (bite.defender == fighters[0].id && bite.removed != 1)
                            throw new InvalidOperationException("Bite-cap candidate did not limit a real hit to one segment");
'''
    replace_once(before, after)
    # Mirror the candidate's pre-movement release when the old allowance is empty.
    before = '            for (int i = 0; i < fighters.Length; i++) previouslyAlive[i] = fighters[i].alive;'
    replace_once(before, '''            if (DiagnosticBoostBank && DiagnosticBoostBanked > 0 && fighters[0].alive)
                DiagnosticBoostBanked -= Math.Min(DiagnosticBoostBanked, FreeBoostDurationTicks - FreeBoostRemaining);
''' + before)
    before = '                foreach (var bite in bites) RecordStrengthBite(bite);'
    replace_once(before, before + '''
                if (DiagnosticComboCandidate && fighters[0].alive)
                {
                    if (DiagnosticBoostBanked > 0)
                        DiagnosticBoostBanked -= Math.Min(DiagnosticBoostBanked, FreeBoostDurationTicks - FreeBoostRemaining);
                    if (LastPlayerDamageTick == Tick)
                    {
                        diagnosticComboLast = -1;
                        if ((DiagnosticDefenseOnly && diagnosticDefenseWasActive) || (DiagnosticCapOnly && diagnosticCapWasActive))
                        { diagnosticComboUntil = -1; DiagnosticComboConsumed++; }
                    }
                    else if (LastPlayerAttackTick == Tick)
                    {
                        if ((DiagnosticTriggerFirst || DiagnosticGrowthOnly || (diagnosticComboLast >= 0 && Tick - diagnosticComboLast <= 60)) && Tick >= diagnosticComboReady &&
                            (!DiagnosticGrowthOnly || (DiagnosticGrowthGranted < 4 && fighters[0].motion.Length < Arena.MaximumLength)) &&
                            (!DiagnosticBoostRecharge || (DiagnosticBoostGranted < 80 && (DiagnosticBoostBank || FreeBoostRemaining < FreeBoostDurationTicks))))
                        {
                            DiagnosticComboTriggers++; diagnosticComboUntil = Tick + 60; diagnosticComboReady = Tick + 300;
                            if (DiagnosticBoostRecharge)
                            {
                                int grant = Math.Min(20, 80 - DiagnosticBoostGranted);
                                if (!DiagnosticBoostBank) grant = Math.Min(grant, FreeBoostDurationTicks - FreeBoostRemaining);
                                DiagnosticBoostGranted += grant;
                                if (DiagnosticBoostBank) DiagnosticBoostBanked += grant;
                            }
                            if (DiagnosticGrowthOnly)
                            {
                                int beforeGrowth = fighters[0].motion.Length;
                                fighters[0].motion.Grow(1);
                                if (fighters[0].motion.Length != beforeGrowth + 1)
                                    throw new InvalidOperationException("Bite growth did not add exactly one real segment");
                                DiagnosticGrowthGranted++;
                            }
                        }
                        diagnosticComboLast = Tick;
                    }
                }
''')
    world_path.write_text(world)
    body_path = folder / 'Core/BodyStrength.cs'
    body = body_path.read_text()
    before = '        public int basePower, matchLevel, length, hardness;'
    if body.count(before) != 1: raise SystemExit('Temporary strength field hook changed')
    body = body.replace(before, before + '\n        public int diagnosticAttackFactor, diagnosticDefenseFactor, diagnosticBiteCap;', 1)
    before = '            int defense = (strength * body / 1000 + strength * hardness / 1000) * effect / 1000;'
    if body.count(before) != 1: raise SystemExit('Temporary attack calculation hook changed')
    body = body.replace(before, '            attack = attack * Math.Max(1000, Math.Min(1200, input.diagnosticAttackFactor)) / 1000;\n' + before, 1)
    before = '            result = new StrengthValues { attack = attack, defense = defense, baseStrength = strength,'
    if body.count(before) != 1: raise SystemExit('Temporary defense calculation hook changed')
    body = body.replace(before, '            defense = defense * Math.Max(1000, Math.Min(1200, input.diagnosticDefenseFactor)) / 1000;\n' + before, 1)
    body_path.write_text(body)
    combat_path = folder / 'Core/StrengthBodyCombat.cs'
    combat = combat_path.read_text()
    before = '        private readonly Dictionary<(string attacker, string defender), long> nextHit'
    if combat.count(before) != 1: raise SystemExit('Temporary combat counter hook changed')
    combat = combat.replace(before, '        public static int DiagnosticCappedSegments;\n' + before, 1)
    before = '                    if (fighters[candidate.defender].id == guardedDefender) count = Math.Min(count, 1);\n                    candidate.count = count;'
    after = '''                    if (fighters[candidate.defender].id == guardedDefender) count = Math.Min(count, 1);
                    if (powers[candidate.defender].diagnosticBiteCap == 1 && count > 1)
                    { DiagnosticCappedSegments += count - 1; count = 1; }
                    candidate.count = count;'''
    if combat.count(before) != 1: raise SystemExit('Temporary bite cap hook changed')
    combat_path.write_text(combat.replace(before, after, 1))
    (folder / 'Program.cs').write_text(program)
    (folder / 'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'baseline_core_sha256={fingerprint.hexdigest()} seeds=1..{args.seeds} protected_growth_level={args.protected_growth or 0}', flush=True)
    print('Temporary candidate; scripted inputs only, not human or device evidence.', flush=True)
    raise SystemExit(subprocess.run(['dotnet', 'run', '--project', str(folder / 'Eval.csproj'), '-c', 'Release', '--', str(args.seeds), '1' if args.attack_only else '0', str(args.attack_factor), '1' if args.defense_only else '0', str(args.defense_factor), '1' if args.one_hit_cap else '0', args.boost_pattern, '1' if args.trigger_first else '0', '1' if args.bite_growth else '0', '1' if args.boost_recharge else '0', str(args.protected_growth or 0), '1' if args.boost_bank else '0'], check=False).returncode)
