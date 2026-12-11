#!/usr/bin/env python3
"""Compare candidate offline opening encounters without modifying the game.

0: current v13; 1: hold initial radial heading through player protection;
2: spawn bot-1 four units closer; 3: narrow arc + same heading through player
protection; 4: as 3 but release ten ticks early; 5: as 4 but hold only when
player is not boosting, aims toward a nearby target and no third head is near.
6: as 4, but pass the held direction through the normal lethal-head avoidance.
7: as 5, but allow the player to boost while aiming toward the target.
8: as 7 with the original spawn direction and arc.
9: as 8 on the first run and 7 on later runs.
10: as 9, limiting the adjustment from the AI's chosen heading to 45 degrees.
11: as 9, but avoid intervention near bodies or edges, while boosting, or when
the AI's chosen heading differs by 45 degrees or more.
12: narrow the ordinary-round spawn as in 9, without later AI intervention.
13: run the actual opt-in implementation of variant 12.
14: diagnostic-only four-direction opponent placement with geometric checks;
    leave the original AI decisions in control after spawning.
15: as 14, but the opponent behind the player initially faces sideways to
    avoid laying its body on the player's starting tail.
16: as 15, with bounded full-body placement checks for remaining opponents.
17: run the actual opt-in multidirectional opening implementation.
18: diagnostic-only: first-run forward opponent begins perpendicular.
19: diagnostic-only: all four first-run opponents begin perpendicular.
20: diagnostic-only: first-run player can bite while personally protected.
21: as 20, also in ordinary rounds. Defenders remain protected normally.
22: actual opt-in protected-bite implementation at device growth level 1.
23: diagnostic-only: ordinary-round player shield +0.5s and protected bites.
24: diagnostic-only: ordinary-round player shield +1s and protected bites.
25: as 22, with the aligned-opening candidate: opponents also keep the
    first-run 4s shield, so no opponent is edible during the player's own
    birth-protection window. Isolated offline rules version only.
Use --current to compare the same candidates against default v16 rather than
the original v13 baseline. Samples are fixed automated inputs, not estimates
of player/device outcomes.
With --directions, hold each of four world-space cardinal headings for the
whole round; these are not adaptive player behaviour or screen gestures.
The original AI still runs while held; its steering and boost can be suppressed,
so this intervention is not a faithful normal-threat-avoidance implementation.
"""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--root', type=Path, default=Path(__file__).resolve().parent.parent)
parser.add_argument('--seeds', type=int, default=200)
parser.add_argument('--seed-start', type=int, default=1, help='first seed in the consecutive sample')
parser.add_argument('--variants', default='0,1,2,3,4,5')
parser.add_argument('--current', action='store_true', help='use default v16 opening and recovery rules')
parser.add_argument('--directions', action='store_true', help='compare four held drag directions instead of the default policies')
args = parser.parse_args()
if not 1 <= args.seeds <= 10000: parser.error('seeds must be 1..10000')
if not 1 <= args.seed_start <= 2147483647 - args.seeds: parser.error('seed-start is out of range')
try:
    variants = [int(v) for v in args.variants.split(',')]
except ValueError:
    parser.error('variants must be a comma-separated list of numbers 0..25')
if not variants or any(v < 0 or v > 25 for v in variants): parser.error('variants must be 0..25')
if any(v in (13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25) for v in variants) and not args.current: parser.error('variants 13 to 25 require --current')
source = args.root.resolve() / 'unity/Assets/Snake/Core'
if not (source / 'PveFixedWorld.cs').is_file(): parser.error('missing core sources')
program = r'''using SnakeClub.Core;
int n = int.Parse(args[0]); bool current = args[2] == "1"; int seedStart = int.Parse(args[3]); bool directions = args[4] == "1";
string Median(List<int> values) { if(values.Count==0)return "none"; values.Sort(); int k=values.Count/2; return values.Count%2==1?values[k].ToString():((values[k-1]+values[k])/2.0).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture); }
// Isolated contact fixture verifies that only the player may bypass their own
// shield, the defender shield still blocks, and ordinary matching is unchanged.
foreach(bool allow in new[]{false,true}) foreach(bool targetProtected in new[]{false,true}) foreach(bool player in new[]{false,true}) foreach(bool squeezed in new[]{false,true})
{
    PveFixedWorld.EvalAllowShieldBite=allow;
    var a=new PveFixedFighter(player ? "you" : "bot-a",new PveFixedMotion(-11700,0,0,16)) { shieldTicks=1, squeezeEscapeTicks=squeezed?1:0 };
    var d=new PveFixedFighter("target",new PveFixedMotion(0,0,0,16)) { shieldTicks=targetProtected?1:0 };
    StrengthInputs power=new(){basePower=100,speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
    var bites=new StrengthBodyCombat().Resolve(0,new[]{a,d},new[]{power,power});
    if((bites.Count==1)!=(allow && player && !targetProtected && !squeezed)) throw new InvalidOperationException("protected bite fixture failed");
}
Console.WriteLine("PASS protected bite fixture: attacker identity, defender and squeeze protection");
foreach (int variant in args[1].Split(',').Select(int.Parse))
foreach (bool first in new[]{false,true})
for (int policy=directions?4:0; policy<(directions?8:4); policy++)
{
    PveFixedWorld.EvalEncounterVariant=variant; PveFixedWorld.EvalAllowShieldBite=variant==21 || variant==23 || variant==24 || (variant==20 && first); PveFixedWorld.EvalAvoidChanges=0; PveFixedWorld.EvalHoldSteps=0;
    PveFixedWorld.EvalLargeOverrides=0; PveFixedWorld.EvalBoostOverrides=0; PveFixedWorld.EvalHoldNearBody=0; PveFixedWorld.EvalHoldNearEdge=0;
    PveFixedWorld.EvalMultiPlaced=0; PveFixedWorld.EvalMultiRejected=0;
    PveFixedWorld.EvalSafeRetries=0; PveFixedWorld.EvalSafeFailures=0;
    int expiryReached=0, expiryFinished=0, expiryPlayable=0, finishedBeforeExpiry=0, expiryKill=0, expiryHeadLoss=0, expiryPlayerDead=0;
    int targetDead=0,targetGold=0,target3=0,target6=0,target10=0,target20=0;
    int near3=0,near6=0,near10=0,near20=0,noGold=0;
    int bite15=0, damage15=0, damageFirst=0, dead15=0, bite60=0, dead60=0, kills15=0,kills60=0;
    int protectedBiteGames=0, protectedBiteSteps=0, protectedBiteSegments=0;
    var firstBiteTicks = new List<int>();
    int initialHeadBodyMatches=0, initialHeadHeadMatches=0, initialBodyOverlapMatches=0;
    long eaten15=0,lost15=0,eaten60=0,lost60=0;
    int shieldEnd=first?80:variant==23?70:variant==24?80:60;
    for (int seed=seedStart; seed<seedStart+n; seed++)
    {
        var w=new PveFixedWorld(seed,first,null,true,localAdvantage:true,localOpeningFood:true,
            localOpeningEncounter:true,localRecoverySupply:true,localSafeRecovery:true,localAlignedStart:true,
            localCappedStart:true,localStableBlocked:true,localRecoveryPriority:true,localSqueezeEscape:true,
            localMultiBite:true,localHeadTieAfterBite:true,localOpeningBoost:true,
            localFreeBoost:current,localOpeningDefense:current,localOpeningFruit:current,localOpportunitySpawn:variant==13,localGrowthLevel:variant>=22?1:0,localMultiOpening:variant>=17,localProtectedBite:variant>=22,localAlignedOpeningProtection:variant>=25);
        if (w.RulesVersion != (variant >= 25 ? PveFixedRecording.LocalStrengthAlignedOpeningProtectionRules : variant >= 22 ? PveFixedRecording.LocalStrengthProtectedBiteRules : variant >= 17 ? PveFixedRecording.LocalStrengthMultiOpeningRules : variant == 13 ? PveFixedRecording.LocalStrengthOpportunityRules : current ? PveFixedRecording.LocalStrengthOpeningFruitRules : PveFixedRecording.LocalStrengthOpeningBoostRules))
            throw new InvalidOperationException("Unexpected baseline configuration");
        bool headBody=false, headHead=false, bodyOverlap=false;
        foreach (var attacker in w.Fighters)
        foreach (var defender in w.Fighters)
        {
            if (attacker == defender) continue;
            long dx=(long)attacker.motion.X-defender.motion.X, dy=(long)attacker.motion.Y-defender.motion.Y;
            if (dx*dx+dy*dy < 1440L*1440L) headHead=true;
            for (int segment=1;segment<defender.motion.Length;segment++)
            {
                var p=defender.motion.Segments[segment]; dx=(long)attacker.motion.X-p.x; dy=(long)attacker.motion.Y-p.y;
                if (dx*dx+dy*dy < 1116L*1116L) { headBody=true; break; }
            }
            foreach (var left in attacker.motion.Segments)
            foreach (var right in defender.motion.Segments)
            {
                dx=(long)left.x-right.x; dy=(long)left.y-right.y;
                if (dx*dx+dy*dy < 2000L*2000L) bodyOverlap=true;
            }
        }
        if (headBody) initialHeadBodyMatches++; if (headHead) initialHeadHeadMatches++; if (bodyOverlap) initialBodyOverlapMatches++;
        byte heading=policy>=4?(byte)((policy-4)*64):(byte)0; int firstB=-1,firstD=-1; bool got15=false, observed=false, protectedBite=false;
        while (!w.Finished && w.Tick<1200)
        {
            if (w.Tick%8==0 && (policy==1 || policy==2))
            {
                var s=w.RenderState(); var me=s.snakes[0].segments[0];
                double nearest=double.MaxValue; float tx=0,ty=0;
                if (policy==1)
                    foreach (var f in w.Fruit)
                    {
                        float x=f.position.x/1000f, y=f.position.y/1000f;
                        double dx=x-me.x,dy=y-me.y,d=dx*dx+dy*dy;
                        if(d<nearest){nearest=d;tx=x;ty=y;}
                    }
                else
                    foreach(var f in s.snakes.Skip(1))
                    {
                        if(!f.alive || f.segments.Count<=5) continue;
                        var p=f.segments[f.segments.Count-1];
                        double dx=p.x-me.x,dy=p.y-me.y,d=dx*dx+dy*dy;
                        if(d<nearest){nearest=d;tx=p.x;ty=p.y;}
                    }
                if(nearest<double.MaxValue)
                    heading=(byte)(((int)Math.Round(Math.Atan2(ty-me.y,tx-me.x)*128/Math.PI)+256)&255);
            }
            int prevKills=w.Fighters[0].kills, prevEaten=w.PlayerSegmentsEaten;
            w.Step(heading,policy==3,true);
            if(w.Fighters[0].ProtectionTicks>0 && w.PlayerSegmentsEaten>prevEaten) { protectedBite=true; protectedBiteSteps++; protectedBiteSegments+=w.PlayerSegmentsEaten-prevEaten; }
            if(w.Tick==shieldEnd)
            {
                observed=true; expiryReached++;
                if(w.Fighters[0].kills>prevKills)expiryKill++;
                if(!w.Fighters[0].alive)expiryPlayerDead++;
                if(!w.Fighters[0].alive && w.Fighters[0].eliminationReason=="strength_head")expiryHeadLoss++;
                if(!w.Fighters[1].alive)targetDead++;
                if(w.Finished) expiryFinished++;
                else
                {
                    expiryPlayable++;
                    var s=w.RenderState(); var me=s.snakes[0].segments[0]; double best=double.MaxValue;
                    foreach(var f in s.snakes.Skip(1))
                        for(int j=1;j<f.segments.Count;j++)
                        {
                            if(!f.strengthWeakSegments[j])continue;
                            double dx=f.segments[j].x-me.x,dy=f.segments[j].y-me.y,d=dx*dx+dy*dy;
                            if(d<best)best=d;
                        }
                    var target=s.snakes.Find(x=>x.id=="bot-1");
                    if(target!=null && target.alive && target.segments.Count>1 && target.strengthWeakSegments[target.segments.Count-1])
                    {
                        targetGold++;var p=target.segments[target.segments.Count-1];
                        double x=p.x-me.x,y=p.y-me.y,d=x*x+y*y;
                        if(d<=9)target3++;if(d<=36)target6++;if(d<=100)target10++;if(d<=400)target20++;
                    }
                    if(best==double.MaxValue)noGold++;
                    else {if(best<=9)near3++;if(best<=36)near6++;if(best<=100)near10++;if(best<=400)near20++;}
                }
            }
            if(firstB<0 && w.PlayerSegmentsEaten>0)firstB=w.Tick;
            if(firstD<0 && w.PlayerSegmentsLostToBites>0)firstD=w.Tick;
            if(w.Tick==300)
            {
                kills15+=w.Fighters[0].kills;got15=true;
                if(!w.Fighters[0].alive)dead15++;
                if(firstB>0)bite15++;if(firstD>0)damage15++;
                if(firstD>0 && (firstB<0 || firstD<firstB))damageFirst++;
                eaten15+=w.PlayerSegmentsEaten;lost15+=w.PlayerSegmentsLostToBites;
            }
        }
        if(!observed) finishedBeforeExpiry++;
        if(!got15)
        {
            kills15+=w.Fighters[0].kills;if(firstB>0)bite15++;if(firstD>0)damage15++;
            if(firstD>0 && (firstB<0||firstD<firstB))damageFirst++;
            if(!w.Fighters[0].alive)dead15++;
            eaten15+=w.PlayerSegmentsEaten;lost15+=w.PlayerSegmentsLostToBites;
        }
        if(protectedBite) protectedBiteGames++;
        if(firstB>0) firstBiteTicks.Add(firstB);
        kills60+=w.Fighters[0].kills;if(firstB>0)bite60++;if(!w.Fighters[0].alive)dead60++;
        eaten60+=w.PlayerSegmentsEaten;lost60+=w.PlayerSegmentsLostToBites;
    }
    Console.WriteLine($"rules={(current ? 16 : 13)} v={variant} first={first} policy={policy} n={n} expiryReached={expiryReached} expiryFinished={expiryFinished} expiryPlayable={expiryPlayable} " +
        $"finishedBeforeExpiry={finishedBeforeExpiry} expiryKill={expiryKill} expiryHeadLoss={expiryHeadLoss} expiryPlayerDead={expiryPlayerDead} targetDead={targetDead} " +
        $"targetGold={targetGold} targetGoldWithin3/6/10/20={target3}/{target6}/{target10}/{target20} " +
        $"anyGold3/6/10/20={near3}/{near6}/{near10}/{near20} noGold={noGold} " +
        $"firstBiteMedianTicks={Median(firstBiteTicks)} protectedBiteGames={protectedBiteGames} protectedBiteSteps={protectedBiteSteps} protectedBiteSegments={protectedBiteSegments} bite15={bite15} damage15={damage15} damageFirst={damageFirst} dead15={dead15} kills15={kills15} " +
        $"eaten15={eaten15} lost15={lost15} bite60={bite60} dead60={dead60} kills60={kills60} eaten60={eaten60} lost60={lost60} holdSteps={PveFixedWorld.EvalHoldSteps} avoidChanges={PveFixedWorld.EvalAvoidChanges} largeOverrides={PveFixedWorld.EvalLargeOverrides} boostOverrides={PveFixedWorld.EvalBoostOverrides} holdNearBody={PveFixedWorld.EvalHoldNearBody} holdNearEdge={PveFixedWorld.EvalHoldNearEdge} multiPlaced={PveFixedWorld.EvalMultiPlaced} multiRejected={PveFixedWorld.EvalMultiRejected} safeRetries={PveFixedWorld.EvalSafeRetries} safeFailures={PveFixedWorld.EvalSafeFailures} initialHeadBodyMatches={initialHeadBodyMatches} initialHeadHeadMatches={initialHeadHeadMatches} initialBodyOverlapMatches={initialBodyOverlapMatches}");
}
'''

def once(text, before, after):
    if text.count(before)!=1: raise RuntimeError('Core source differs; update diagnostic deliberately')
    return text.replace(before,after,1)

with tempfile.TemporaryDirectory(prefix='snake-opening-eval-') as temp:
    folder=Path(temp)
    shutil.copytree(source,folder/'Core')
    fingerprint = hashlib.sha256()
    for item in sorted((folder / 'Core').glob('*.cs')):
        fingerprint.update(item.name.encode('utf-8') + b'\0')
        fingerprint.update(item.read_bytes())
        fingerprint.update(b'\0')
    core=folder/'Core/PveFixedWorld.cs'
    code=core.read_text()
    code=once(code,'private readonly int[] botTimer = new int[8];',
        'public static bool EvalAllowShieldBite;\n        public static int EvalEncounterVariant, EvalAvoidChanges, EvalHoldSteps, EvalLargeOverrides, EvalBoostOverrides, EvalHoldNearBody, EvalHoldNearEdge, EvalMultiPlaced, EvalMultiRejected, EvalSafeRetries, EvalSafeFailures;\n        private byte evalEncounterHeading;\n        private readonly int[] botTimer = new int[8];')
    # Diagnostic only: initial tangential heading on the first run. The
    # implementation's actual full-body placement checks and normal AI remain.
    code=once(code, '                int direction = axis == 128 ? 64 : axis;',
        '                int direction = maxTicks == 60 * TickRate && (EvalEncounterVariant == 19 || (EvalEncounterVariant == 18 && index == 1)) ? unchecked((byte)(axis + 64)) : axis == 128 ? 64 : axis;')
    # Temporary candidates only: extend the ordinary player's initial shield.
    code=once(code, '                botDirection[i] = (byte)heading;',
        '                if (i == 0 && !firstRun && (EvalEncounterVariant == 23 || EvalEncounterVariant == 24)) fighters[i].shieldTicks += EvalEncounterVariant == 23 ? 10 : 20;\n                botDirection[i] = (byte)heading;')
    code=once(code,'botDirection[i] = (byte)heading;',
        'botDirection[i] = (byte)heading;\n                if (i == 1) evalEncounterHeading = (byte)heading;')
    code=once(code,'heading = LocalOpportunitySpawn && !firstRun ? 0 : HeadingAwayFromPlayer(head);',
        'heading = (EvalEncounterVariant == 13 ? LocalOpportunitySpawn && !firstRun : EvalEncounterVariant >= 3 && EvalEncounterVariant <= 12 && EvalEncounterVariant != 8 && !((EvalEncounterVariant >= 9) && maxTicks == 60 * TickRate)) ? 0 : HeadingAwayFromPlayer(head);')
    code=once(code,'''angle = LocalOpportunitySpawn && maxTicks > 60 * TickRate
                            ? unchecked((byte)((angle % 17) - 8))
                            : unchecked((byte)((angle % 65) - 32)); // seeded arc around the initial direction''',
        'angle = unchecked((byte)((EvalEncounterVariant == 13 ? LocalOpportunitySpawn && maxTicks > 60 * TickRate : EvalEncounterVariant >= 3 && EvalEncounterVariant <= 12 && EvalEncounterVariant != 8 && !((EvalEncounterVariant >= 9) && maxTicks == 60 * TickRate)) ? (angle % 17) - 8 : (angle % 65) - 32));')
    code=once(code,'radius += 5000;','radius += EvalEncounterVariant == 2 ? 1000 : 5000;')
    code=once(code, '                fighters[i] = new PveFixedFighter(i == 0 ? "you" : "bot-" + i,', '''                if ((EvalEncounterVariant == 14 || EvalEncounterVariant == 15 || EvalEncounterVariant == 16) && i >= 1 && i <= 4)
                {
                    byte axis = (byte)((i - 1) * 64);
                    byte initialHeading = EvalEncounterVariant >= 15 && axis == 128 ? (byte)64 : axis;
                    int x = fighters[0].motion.X + PveFixedMotion.DirectionX(axis) * 19000 / 10000;
                    int y = fighters[0].motion.Y + PveFixedMotion.DirectionY(axis) * 19000 / 10000;
                    var probe = new PveFixedMotion(x, y, initialHeading * 256, DailyMatch.CaptureStartingLength);
                    bool clear = Math.Abs(x) <= PveFixedMotion.Edge - 1000 && Math.Abs(y) <= PveFixedMotion.Edge - 1000;
                    foreach (var segment in probe.Segments)
                    {
                        if (Math.Abs(segment.x) > PveFixedMotion.Edge - 1000 || Math.Abs(segment.y) > PveFixedMotion.Edge - 1000) clear = false;
                        for (int other = 0; clear && other < i; other++)
                            foreach (var part in fighters[other].motion.Segments)
                            {
                                long dx = (long)segment.x - part.x, dy = (long)segment.y - part.y;
                                if (dx * dx + dy * dy < 2000L * 2000L) { clear = false; break; }
                            }
                        if (!clear) break;
                    }
                    if (clear) { head = new CapturePoint(x, y); heading = initialHeading; EvalMultiPlaced++; }
                    else EvalMultiRejected++;
                }
                if (EvalEncounterVariant == 16 && i >= 5)
                {
                    var originalHead = head; int originalHeading = heading; bool accepted = false;
                    for (int attempt = 0; attempt < 32; attempt++)
                    {
                        if (attempt > 0)
                        {
                            head = new CapturePoint(Next(72001) - 36000, Next(72001) - 36000);
                            heading = Next(256); EvalSafeRetries++;
                        }
                        var probe = new PveFixedMotion(head.x, head.y, heading * 256, DailyMatch.CaptureStartingLength);
                        bool clear = true;
                        foreach (var segment in probe.Segments)
                        {
                            if (Math.Abs(segment.x) > PveFixedMotion.Edge - 1000 || Math.Abs(segment.y) > PveFixedMotion.Edge - 1000) clear = false;
                            for (int other = 0; clear && other < i; other++)
                                foreach (var part in fighters[other].motion.Segments)
                                {
                                    long dx = (long)segment.x - part.x, dy = (long)segment.y - part.y;
                                    if (dx * dx + dy * dy < 2000L * 2000L) { clear = false; break; }
                                }
                            if (!clear) break;
                        }
                        if (clear) { accepted = true; break; }
                    }
                    if (!accepted) { head = originalHead; heading = originalHeading; EvalSafeFailures++; }
                }
                fighters[i] = new PveFixedFighter(i == 0 ? "you" : "bot-" + i,''')
    before='''fighter.motion.Step(i == 0 ? heading : BotHeading(i), i == 0 ? boost : botBoost[i],
                    i == 0 ? playerBonuses : new PveFixedBonuses(), freeBoost);'''
    after='''byte actualHeading = i == 0 ? heading : BotHeading(i);
                if (i == 1 && LocalOpeningBoost && Tick <= (maxTicks == 60 * TickRate ? 80 : 60) - (EvalEncounterVariant >= 4 ? 10 : 0))
                {
                    bool hold = EvalEncounterVariant == 1 || ((EvalEncounterVariant == 3 || EvalEncounterVariant == 4 || EvalEncounterVariant == 6) && fighter.motion.X < PveFixedMotion.Edge - 4000);
                    if ((EvalEncounterVariant == 5 || (EvalEncounterVariant >= 7 && EvalEncounterVariant <= 11)) && (!boost || EvalEncounterVariant != 5) && fighter.motion.X < PveFixedMotion.Edge - 4000)
                    {
                        int dx = fighter.motion.X - fighters[0].motion.X, dy = fighter.motion.Y - fighters[0].motion.Y;
                        int distance = PveFixedMotion.Distance(dx,dy); byte playerDirection=(byte)(fighters[0].motion.Angle >> 8);
                        long dot=(long)dx*PveFixedMotion.DirectionX(playerDirection)+(long)dy*PveFixedMotion.DirectionY(playerDirection);
                        bool clear=true;
                        for(int other=2;other<fighters.Length;other++)
                        {
                            if(!fighters[other].alive)continue;
                            long ox=(long)fighter.motion.X-fighters[other].motion.X,oy=(long)fighter.motion.Y-fighters[other].motion.Y;
                            if(ox*ox+oy*oy<6000L*6000L){clear=false;break;}
                        }
                        hold=distance>=3000 && distance<=16000 && Math.Abs(dy)<=3000 && dot>(long)distance*9238 && clear;
                    }
                    if(hold && EvalEncounterVariant==11)
                    {
                        byte desired=AvoidLethalHead(i,evalEncounterHeading);
                        int turn=Math.Abs((int)desired-(int)actualHeading); turn=Math.Min(turn,256-turn);
                        if(turn>=32 || botBoost[i] || Math.Abs(fighter.motion.X)>PveFixedMotion.Edge-4000 || Math.Abs(fighter.motion.Y)>PveFixedMotion.Edge-4000) hold=false;
                        foreach(var other in fighters)
                        {
                            if(!hold || other==fighter || !other.alive) continue;
                            for(int part=1;part<other.motion.Length;part++)
                            {
                                var point=other.motion.Segments[part];
                                long bx=(long)point.x-fighter.motion.X, by=(long)point.y-fighter.motion.Y;
                                if(bx*bx+by*by<5000L*5000L) { hold=false; break; }
                            }
                        }
                    }
                    if(hold)
                    {
                        EvalHoldSteps++;
                        byte desired=(EvalEncounterVariant==5 || EvalEncounterVariant>=6) ? AvoidLethalHead(i,evalEncounterHeading) : evalEncounterHeading;
                        if(desired != evalEncounterHeading) EvalAvoidChanges++;
                        if(EvalEncounterVariant==10)
                        {
                            int signed=((desired-actualHeading+384)%256)-128;
                            desired=unchecked((byte)(actualHeading+Math.Clamp(signed,-32,32)));
                            desired=AvoidLethalHead(i,desired);
                        }
                        int turn=Math.Abs((int)desired-(int)actualHeading); turn=Math.Min(turn,256-turn);
                        if(turn>=32) EvalLargeOverrides++; // at least 45 degrees
                        if(botBoost[i]) EvalBoostOverrides++;
                        if(Math.Abs(fighter.motion.X)>PveFixedMotion.Edge-4000 || Math.Abs(fighter.motion.Y)>PveFixedMotion.Edge-4000) EvalHoldNearEdge++;
                        bool bodyNear=false;
                        foreach(var other in fighters)
                        {
                            if(other==fighter || !other.alive) continue;
                            for(int part=1;part<other.motion.Length;part++)
                            {
                                var point=other.motion.Segments[part];
                                long bx=(long)point.x-fighter.motion.X, by=(long)point.y-fighter.motion.Y;
                                if(bx*bx+by*by<5000L*5000L) { bodyNear=true; break; }
                            }
                            if(bodyNear) break;
                        }
                        if(bodyNear) EvalHoldNearBody++;
                        actualHeading=desired; if(EvalEncounterVariant!=11) botBoost[i]=false;
                    }
                }
                fighter.motion.Step(actualHeading, i == 0 ? boost : botBoost[i],
                    i == 0 ? playerBonuses : new PveFixedBonuses(), freeBoost);'''
    code=once(code,before,after)
    core.write_text(code)
    combat = folder/'Core/StrengthBodyCombat.cs'
    combatCode = combat.read_text()
    combatCode = once(combatCode, 'allowProtectedPlayer && attacker.id == "you"',
        '(allowProtectedPlayer || PveFixedWorld.EvalAllowShieldBite) && attacker.id == "you"')
    combat.write_text(combatCode)
    (folder/'Program.cs').write_text(program)
    (folder/'Eval.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><Compile Include="Core/*.cs"/></ItemGroup></Project>')
    print(f'core_sha256={fingerprint.hexdigest()} seeds={args.seed_start}..{args.seed_start + args.seeds - 1} variants={args.variants} baseline={16 if args.current else 13} directions={args.directions}', flush=True)
    print('Isolated deterministic samples only; no human or mobile inference.',flush=True)
    raise SystemExit(subprocess.run(['dotnet','run','--project',str(folder/'Eval.csproj'),'-c','Release','--',str(args.seeds),','.join(map(str,variants)), '1' if args.current else '0',str(args.seed_start), '1' if args.directions else '0'],check=False).returncode)
