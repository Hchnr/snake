using System;
using System.Collections.Generic;
using System.Text;
using SnakeClub.Core;

namespace SnakeClub.Tests
{
    // Mutable, non-authoritative prototype diagnostic, not a release ruleset.
    // Hashes observable state and selected hidden simulation state every step;
    // arbitrary seeds, inputs and platforms still need independent verification.
    public static class StrengthPveReplayVector
    {
        private static ulong hash;
        private static void Add(int value)
        {
            unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } }
        }
        private static void Add(string value)
        {
            if (value == null) { Add(-1); return; }
            Add(value.Length); foreach (char c in value) Add(c);
        }
        // Test helper for detecting changes in the diagnostic's hidden inputs.
        public static string HiddenFingerprint(PveFixedWorld world)
        {
            hash = 14695981039346656037UL;
            world.AppendReplayDiagnostics(Add);
            return hash.ToString("x16");
        }
        // Fingerprint of observable terminal state only, used by diagnostics.
        public static string Terminal(PveFixedWorld world) => StrengthStateDigest.Compute(world);
        public static string Compute()
        {
            var result = new StringBuilder("strength=");
            foreach (int seed in new[] { 1, 2, 73 })
            foreach (bool first in new[] { false, true })
            for (int pattern = 0; pattern < 3; pattern++)
            {
                hash = 14695981039346656037UL;
                // Include the clipped-normal corner case in both runtimes,
                // independently of whether these sampled matches reach a wall.
                foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                {
                    var corner = new CapturePoint(sx * PveFixedMotion.Edge, sy * PveFixedMotion.Edge);
                    var motion = new PveFixedMotion(corner.x, corner.y, 0, 16);
                    motion.SeparateFrom(corner, new CapturePoint(sx * 1800, sy * 1800));
                    Add(motion.X); Add(motion.Y); Add(motion.Angle);
                }
                var snapshot = pattern == 2 ? StrengthEvalStartConfig.Capture(new PlayerProgress { experience = 700, tutorialComplete = !first }) : null;
                var world = new PveFixedWorld(seed, first, null, strengthPreview: true, strengthSnapshot: snapshot);
                int flags = 0;
                while (!world.Finished)
                {
                    int tick = world.Tick;
                    byte heading = pattern == 0 ? (byte)0 : pattern == 1 ? (byte)(tick / 53 * 37 + seed) : (byte)(tick * 17);
                    bool boost = pattern == 1 ? tick % 120 >= 95 : pattern == 2 && tick % 30 < 15;
                    world.Step(heading, boost);
                    world.AppendReplayDiagnostics(Add);
                    Add(world.Tick); Add(world.Finished ? 1 : 0); Add(world.Winner);
                    Add(world.StrengthPickupVisible ? 1 : 0); Add(world.StrengthPickupPending ? 1 : 0); Add(world.StrengthPickupPendingTicks);
                    Add(world.StrengthPickupPosition.x); Add(world.StrengthPickupPosition.y);
                    Add(world.LastPlayerAttackTick); Add(world.LastPlayerAttackCount); Add(world.LastPlayerDamageTick); Add(world.LastPlayerDamageCount);
                    Add(world.LastPlayerBlockedTick); Add(world.LastPlayerHeadTieTick);
                    Add(world.LastPlayerLevelUpTick); Add(world.LastPlayerLevelUp);
                    Add(world.PlayerSegmentsEaten); Add(world.PlayerSegmentsLostToBites);
                    Add(world.LastPlayerAttackPoint.x); Add(world.LastPlayerAttackPoint.y);
                    Add(world.LastPlayerDamagePoint.x); Add(world.LastPlayerDamagePoint.y);
                    if (world.StrengthPickupVisible) flags |= 1;
                    if (world.LastPlayerAttackTick >= 0 || world.LastPlayerDamageTick >= 0) flags |= 2;
                    foreach (var fighter in world.Fighters)
                    {
                        Add(fighter.id); Add(fighter.alive ? 1 : 0); Add(fighter.shieldTicks); Add(fighter.kills);
                        Add(fighter.eliminatedBy); Add(fighter.eliminationReason); Add(fighter.motion.Angle);
                        Add(fighter.motion.Length); Add(fighter.motion.ReboundTicks); Add(fighter.motion.ReboundCooldown);
                        Add(fighter.motion.Boosting ? 1 : 0); Add(world.StrengthBuffTicks(fighter.id)); Add(world.StrengthLoopTicks(fighter.id));
                        bool hasLevel = world.TryGetStrengthLevelProgress(fighter.id, out int level, out int xp, out int required);
                        Add(hasLevel ? 1 : 0); Add(level); Add(xp); Add(required);
                        bool hasPower = world.TryGetStrength(fighter.id, out var power, out int tail);
                        Add(hasPower ? 1 : 0); Add(power.attack); Add(power.defense); Add(tail);
                        if (world.StrengthBuffTicks(fighter.id) > 0) flags |= 4;
                        if (world.StrengthLoopTicks(fighter.id) > 0) flags |= 8;
                        if (level > 0) flags |= 16;
                        foreach (var part in fighter.motion.Segments) { Add(part.x); Add(part.y); }
                    }
                    foreach (var fruit in world.Fruit) { Add(fruit.position.x); Add(fruit.position.y); Add(fruit.color); }
                }
                if (result.Length > 9) result.Append(',');
                result.Append(seed).Append(':').Append(first ? 1 : 0).Append(':').Append(pattern).Append(':')
                    .Append(world.Tick).Append(':').Append(flags).Append(':').Append(hash.ToString("x16"));
            }
            return result.ToString();
        }

        // Separate local-rule vectors preserve the existing server matrix.
        public static string ComputeRecovery() => ComputeRecovery(false);

        public static string ComputeSafeRecovery() => ComputeRecovery(true);

        public static string ComputeAlignedStart() => ComputeRecovery(true, true);

        public static string ComputeCappedStart() => ComputeRecovery(true, true, true);

        public static string ComputeStableBlocked() => ComputeRecovery(true, true, true, true) + "|" + StableBlockedFixture();

        public static string ComputeRecoveryPriority() => ComputeRecovery(true, true, true, true, true) + "|" + RecoveryPriorityFixture();

        public static string ComputeSqueezeEscape() => ComputeRecovery(true, true, true, true, true, true) + "|" + SqueezeEscapeFixture();

        public static string ComputeMultiBite() => ComputeRecovery(true, true, true, true, true, true, true) + "|" + MultiBiteFixture();

        public static string ComputeHeadTie() => ComputeRecovery(true, true, true, true, true, true, true, true) + "|" + HeadTieFixture();

        public static string ComputeCurrent() => ComputeRecovery(true, true, true, true, true, true, true, true, true);

        private static string ComputeRecovery(bool safe, bool aligned = false, bool capped = false, bool stableBlocked = false, bool recoveryPriority = false, bool squeezeEscape = false, bool multiBite = false, bool headTie = false, bool current = false)
        {
            string prefix = current ? "v16-matches=" : headTie ? "head-tie=" : multiBite ? "multi-bite=" : squeezeEscape ? "squeeze-escape=" : recoveryPriority ? "priority-recovery=" : stableBlocked ? "stable-blocked=" : capped ? "capped-start=" : aligned ? "aligned-start=" : safe ? "safe-recovery=" : "recovery=";
            var result = new StringBuilder(prefix);
            foreach (int seed in current ? new[] { 2, 35, 105 } : squeezeEscape ? new[] { 2, 9, 35, 68, 92, 105, 192 } : recoveryPriority ? new[] { 2, 9, 68, 92, 105, 192 } : aligned ? new[] { 2, 68, 92, 105, 192 } : safe ? new[] { 2, 68, 105, 192 } : new[] { 2, 68, 73, 105 })
            foreach (bool first in new[] { false, true })
            for (int pattern = 0; pattern < (recoveryPriority ? 8 : capped ? 7 : aligned ? 4 : safe ? 3 : 2); pattern++)
            {
                hash = 14695981039346656037UL;
                var world = new PveFixedWorld(seed, first, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: safe, localAlignedStart: aligned,
                    localCappedStart: capped, localStableBlocked: stableBlocked, localRecoveryPriority: recoveryPriority, localSqueezeEscape: squeezeEscape, localMultiBite: multiBite, localHeadTieAfterBite: headTie,
                    localOpeningBoost: current, localFreeBoost: current, localOpeningDefense: current, localOpeningFruit: current);
                int flags = 0; byte heading = pattern == 1 ? (byte)64 : (byte)0;
                while (!world.Finished)
                {
                    if (pattern == 3) heading = world.Tick < 10 ? (byte)0 : (byte)64;
                    if (capped && pattern == 4) heading = 128;
                    if (capped && pattern == 5) heading = world.Tick < 30 ? (byte)0 : (byte)128;
                    if (capped && pattern == 6) heading = world.Tick < 35 ? (byte)129 : (byte)32;
                    if ((pattern == 2 || pattern == 7) && world.Tick % 8 == 0)
                    {
                        var player = world.Fighters[0].motion;
                        long nearest = long.MaxValue; int dx = 0, dy = 0;
                        foreach (var opponent in world.Fighters)
                        {
                            if (opponent.id == "you" || !opponent.alive || opponent.motion.Length <= PveFixedMotion.MinimumLength) continue;
                            var tail = opponent.motion.Segments[opponent.motion.Length - 1];
                            int x = tail.x - player.X, y = tail.y - player.Y; long distance = (long)x * x + (long)y * y;
                            if (distance < nearest) { nearest = distance; dx = x; dy = y; }
                        }
                        if (nearest < long.MaxValue)
                        {
                            long best = long.MinValue;
                            for (int i = 0; i < 256; i++)
                            {
                                long dot = (long)dx * PveFixedMotion.DirectionX((byte)i) + (long)dy * PveFixedMotion.DirectionY((byte)i);
                                if (dot > best) { best = dot; heading = (byte)i; }
                            }
                        }
                    }
                    // v6 includes actual steering intent in the local tape;
                    // exercise no input, an immediate turn and a later turn.
                    bool steered = aligned && (pattern == 1 || pattern == 3 || pattern == 7 || (pattern == 2 && world.Tick >= 6) ||
                        (capped && (pattern == 4 || pattern == 6 || (pattern == 5 && world.Tick >= 30))));
                    bool boost = current && pattern >= 4 && world.Tick % 120 < 45;
                    world.Step(heading, boost, steered);
                    world.AppendReplayDiagnostics(Add);
                    Add(world.Tick); Add(world.Finished ? 1 : 0); Add(world.Winner);
                    Add(world.PlayerSegmentsEaten); Add(world.PlayerSegmentsLostToBites);
                    foreach (var actor in world.Fighters)
                    {
                        Add(actor.id); Add(actor.alive ? 1 : 0); Add(actor.shieldTicks); Add(actor.kills);
                        Add(actor.motion.Angle); Add(actor.motion.Length); Add(actor.motion.Boosting ? 1 : 0);
                        foreach (var segment in actor.motion.Segments) { Add(segment.x); Add(segment.y); }
                    }
                    foreach (var fruit in world.Fruit) { Add(fruit.position.x); Add(fruit.position.y); Add(fruit.color); }
                    if (world.RecoverySuppliesUsed > 0) flags |= 1;
                    if (world.RecoverySupplyCollectedByPlayer > 0) flags |= 2;
                    if (world.RecoverySupplyCollectedByOpponents > 0) flags |= 4;
                    if (world.RecoverySuppliesUsed > 1) flags |= 8;
                    if (capped && world.OpeningTurnAssistUsed) flags |= 16;
                    if (squeezeEscape && world.SqueezeEscapeUsed) flags |= 64;
                    if (squeezeEscape && world.SqueezeEscapeTicks > 0) flags |= 128;
                    if (squeezeEscape && world.SqueezeEscapeUsed && world.SqueezeEscapeTicks == 0) flags |= 256;
                    if (recoveryPriority) for (int i = 0; i < world.Fruit.Count; i++)
                        if (world.RecoveryPriorityTicks(i) > 0) { flags |= 32; break; }
                }
                if (result.Length > prefix.Length) result.Append(',');
                result.Append(seed).Append(':').Append(first ? 1 : 0).Append(':').Append(pattern).Append(':')
                    .Append(world.Tick).Append(':').Append(flags).Append(':').Append(hash.ToString("x16"));
            }
            return result.ToString();
        }

        private static string MultiBiteFixture()
        {
            hash = 14695981039346656037UL;
            // True world Step: two AIs contact distinct segments of the player in one tick.
            var world = new PveFixedWorld(1, false, null, true, localAdvantage:true, localOpeningFood:true, localOpeningEncounter:true,
                localRecoverySupply:true, localSafeRecovery:true, localAlignedStart:true, localCappedStart:true,
                localStableBlocked:true, localRecoveryPriority:true, localSqueezeEscape:true, localMultiBite:true);
            var actors = (PveFixedFighter[])world.Fighters;
            actors[0] = new PveFixedFighter("you", new PveFixedMotion(0,0,0,16));
            actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-4500,400,16384,80));
            actors[2] = new PveFixedFighter("bot-2", new PveFixedMotion(-11700,-400,49152,80));
            for(int i=3;i<actors.Length;i++) actors[i].alive=false;
            for (int step=0;step<24 && !world.Finished;step++) {
                world.Step((byte)(step*13),false,true);
                if (step==0 && (world.LastPlayerDamageTick!=1 || world.LastPlayerDamageCount!=6 || world.PlayerSegmentsLostToBites!=6 || !world.LastPlayerWasBitten || world.LastPlayerBiteCount!=6)) throw new InvalidOperationException("multi-damage fixture failed");
                world.AppendReplayDiagnostics(Add);Add(world.Tick);Add(world.LastPlayerDamageTick);Add(world.LastPlayerDamageCount);Add(world.LastPlayerBiteCount);Add(world.LastPlayerWasBitten?1:0);Add(world.PlayerSegmentsLostToBites);
                foreach(var fighter in world.Fighters) { Add(fighter.id);Add(fighter.alive?1:0);Add(fighter.motion.X);Add(fighter.motion.Y);Add(fighter.motion.Angle);Add(fighter.motion.Length);foreach(var part in fighter.motion.Segments){Add(part.x);Add(part.y);} }
            }
            // Resolve identical disjoint bites twice, reversing input array order.
            foreach(bool reverse in new[]{false,true}) {
                var a=new PveFixedFighter("a",new PveFixedMotion(-4500,800,16384,16));
                var b=new PveFixedFighter("b",new PveFixedMotion(-11700,-800,49152,16));
                var t=new PveFixedFighter("target",new PveFixedMotion(0,0,0,16));
                var fighters=reverse?new[]{t,b,a}:new[]{a,b,t};
                var inputs=new StrengthInputs[fighters.Length];
                for(int k=0;k<fighters.Length;k++) inputs[k]=new StrengthInputs {basePower=fighters[k].id=="target"?100:300,speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
                var bites=new StrengthBodyCombat().ResolveBuffered(0,fighters,inputs,false,true);
                if(bites.Count!=2 || t.motion.Length!=10) throw new InvalidOperationException("separate bites fixture failed");
                foreach(var bite in bites) {Add(bite.attacker);Add(bite.defender);Add(bite.segment);Add(bite.removed);}
                foreach(var fighter in new[]{a,b,t}) {Add(fighter.motion.Length);foreach(var part in fighter.motion.Segments){Add(part.x);Add(part.y);}}
            }
            // Mutual bites preserve both snapshot decisions and award each attacker.
            var ma=new PveFixedFighter("a",new PveFixedMotion(0,0,0,16));
            var mb=new PveFixedFighter("b",new PveFixedMotion(-11700,0,32768,16));
            var power=new StrengthInputs {basePower=100,speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
            var mutual=new StrengthBodyCombat().ResolveBuffered(0,new[]{ma,mb},new[]{power,power},false,true);
            if(mutual.Count!=2 || ma.motion.Length!=16 || mb.motion.Length!=16) throw new InvalidOperationException("mutual bite fixture failed");
            foreach(var bite in mutual){Add(bite.attacker);Add(bite.defender);Add(bite.segment);Add(bite.removed);}
            foreach(var fighter in new[]{ma,mb})foreach(var part in fighter.motion.Segments){Add(part.x);Add(part.y);}
            return "multi-fixture="+hash.ToString("x16");
        }


        private static string HeadTieFixture()
        {
            hash = 14695981039346656037UL;
            // True world Step: two AIs contact distinct segments of the player in one tick.
            var world = new PveFixedWorld(1, false, null, true, localAdvantage:true, localOpeningFood:true, localOpeningEncounter:true,
                localRecoverySupply:true, localSafeRecovery:true, localAlignedStart:true, localCappedStart:true,
                localStableBlocked:true, localRecoveryPriority:true, localSqueezeEscape:true, localMultiBite:true, localHeadTieAfterBite:true);
            var actors = (PveFixedFighter[])world.Fighters;
            actors[0] = new PveFixedFighter("you", new PveFixedMotion(0,0,0,16));
            actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-4500,400,16384,80));
            actors[2] = new PveFixedFighter("bot-2", new PveFixedMotion(-11700,-400,49152,80));
            for(int i=3;i<actors.Length;i++) actors[i].alive=false;
            for (int step=0;step<24 && !world.Finished;step++) {
                world.Step((byte)(step*13),false,true);
                if (step==0 && (world.LastPlayerDamageTick!=1 || world.LastPlayerDamageCount!=6 || world.PlayerSegmentsLostToBites!=6 || !world.LastPlayerWasBitten || world.LastPlayerBiteCount!=6)) throw new InvalidOperationException("multi-damage fixture failed");
                world.AppendReplayDiagnostics(Add);Add(world.Tick);Add(world.LastPlayerDamageTick);Add(world.LastPlayerDamageCount);Add(world.LastPlayerBiteCount);Add(world.LastPlayerWasBitten?1:0);Add(world.PlayerSegmentsLostToBites);
                foreach(var fighter in world.Fighters) { Add(fighter.id);Add(fighter.alive?1:0);Add(fighter.motion.X);Add(fighter.motion.Y);Add(fighter.motion.Angle);Add(fighter.motion.Length);foreach(var part in fighter.motion.Segments){Add(part.x);Add(part.y);} }
            }
            // Resolve identical disjoint bites twice, reversing input array order.
            foreach(bool reverse in new[]{false,true}) {
                var a=new PveFixedFighter("a",new PveFixedMotion(-4500,800,16384,16));
                var b=new PveFixedFighter("b",new PveFixedMotion(-11700,-800,49152,16));
                var t=new PveFixedFighter("target",new PveFixedMotion(0,0,0,16));
                var fighters=reverse?new[]{t,b,a}:new[]{a,b,t};
                var inputs=new StrengthInputs[fighters.Length];
                for(int k=0;k<fighters.Length;k++) inputs[k]=new StrengthInputs {basePower=fighters[k].id=="target"?100:300,speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
                var bites=new StrengthBodyCombat().ResolveBuffered(0,fighters,inputs,false,true);
                if(bites.Count!=2 || t.motion.Length!=10) throw new InvalidOperationException("separate bites fixture failed");
                foreach(var bite in bites) {Add(bite.attacker);Add(bite.defender);Add(bite.segment);Add(bite.removed);}
                foreach(var fighter in new[]{a,b,t}) {Add(fighter.motion.Length);foreach(var part in fighter.motion.Segments){Add(part.x);Add(part.y);}}
            }
            // Mutual bites preserve both snapshot decisions and award each attacker.
            var ma=new PveFixedFighter("a",new PveFixedMotion(0,0,0,16));
            var mb=new PveFixedFighter("b",new PveFixedMotion(-11700,0,32768,16));
            var power=new StrengthInputs {basePower=100,speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
            var mutual=new StrengthBodyCombat().ResolveBuffered(0,new[]{ma,mb},new[]{power,power},false,true);
            if(mutual.Count!=2 || ma.motion.Length!=16 || mb.motion.Length!=16) throw new InvalidOperationException("mutual bite fixture failed");
            foreach(var bite in mutual){Add(bite.attacker);Add(bite.defender);Add(bite.segment);Add(bite.removed);}
            foreach(var fighter in new[]{ma,mb})foreach(var part in fighter.motion.Segments){Add(part.x);Add(part.y);}
            // Actual body bite and equal head collision in the same snapshot.
            var ta=new PveFixedFighter("ta",new PveFixedMotion(0,0,0,16));
            var tb=new PveFixedFighter("tb",new PveFixedMotion(0,1000,0,16));
            var tc=new PveFixedFighter("tc",new PveFixedMotion(11700,0,0,16));
            var tf=new[]{ta,tb,tc}; var tp=new[]{power,power,power}; var headTies=new List<HeadTieContact>();
            StrengthHeadCombat.Resolve(tf,tp,true,headTies);
            var bodyBites=new StrengthBodyCombat().ResolveBuffered(1,tf,tp,true,true);
            var separation=StrengthHeadCombat.SeparateTies(tf,headTies,bodyBites,true);
            long hx=(long)ta.motion.X-tb.motion.X, hy=(long)ta.motion.Y-tb.motion.Y;
            if(bodyBites.Count!=1 || !separation[0] || !separation[1] || hx*hx+hy*hy<1440L*1440L) throw new InvalidOperationException("v12 head tie fixture failed");
            foreach(var actor in tf) {Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);Add(actor.motion.Length);foreach(var part in actor.motion.Segments){Add(part.x);Add(part.y);}}
            // A third non-contact head must not be pushed into by separation.
            var da=new PveFixedFighter("a",new PveFixedMotion(0,0,0,16));
            var db=new PveFixedFighter("b",new PveFixedMotion(0,1000,0,16));
            var dd=new PveFixedFighter("d",new PveFixedMotion(0,-1500,0,16));
            var df=new[]{da,db,dd}; var dt=new List<HeadTieContact>(); StrengthHeadCombat.Resolve(df,new[]{power,power,power},true,dt);
            var ds=StrengthHeadCombat.SeparateTies(df,dt,new List<BodyBite>{new BodyBite("a","other",1,1,100,60)},true);
            long dx=(long)da.motion.X-dd.motion.X,dy=(long)da.motion.Y-dd.motion.Y,ex=(long)db.motion.X-dd.motion.X,ey=(long)db.motion.Y-dd.motion.Y;
            if (ds[0] != ds[1] || dx*dx+dy*dy<1440L*1440L || ex*ex+ey*ey<1440L*1440L || (!ds[0] && (da.motion.X!=0 || da.motion.Y!=0 || db.motion.X!=0 || db.motion.Y!=1000))) throw new InvalidOperationException("v12 third-head avoidance failed");
            foreach(var actor in df) {Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);}
            var na=new PveFixedFighter("a",new PveFixedMotion(0,-10,0,16));
            var nb=new PveFixedFighter("b",new PveFixedMotion(0,10,0,16));
            var nf=new[]{na,nb,new PveFixedFighter("c",new PveFixedMotion(1500,0,0,16)),new PveFixedFighter("d",new PveFixedMotion(750,1299,0,16)),new PveFixedFighter("e",new PveFixedMotion(-750,1299,0,16)),new PveFixedFighter("f",new PveFixedMotion(-1500,0,0,16)),new PveFixedFighter("g",new PveFixedMotion(-750,-1299,0,16)),new PveFixedFighter("h",new PveFixedMotion(750,-1299,0,16))};
            var nt=new List<HeadTieContact>{new HeadTieContact(0,1,new CapturePoint(0,-10),new CapturePoint(0,10),400)};
            var ns=StrengthHeadCombat.SeparateTies(nf,nt,new List<BodyBite>{new BodyBite("a","other",1,1,100,60)},true);
            if(ns[0] || ns[1] || na.motion.X!=0 || na.motion.Y!=-10 || nb.motion.X!=0 || nb.motion.Y!=10) throw new InvalidOperationException("v12 no-safe-option failed");
            foreach(var actor in nf) {Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);}
            var ea=new PveFixedFighter("a",new PveFixedMotion(0,0,0,16));var eb=new PveFixedFighter("b",new PveFixedMotion(0,1000,0,16));var ed=new PveFixedFighter("d",new PveFixedMotion(0,-1200,0,16));
            var ef=new[]{ea,eb,ed};var et=new List<HeadTieContact>{new HeadTieContact(0,1,new CapturePoint(0,0),new CapturePoint(0,1000),1000000)};
            StrengthHeadCombat.SeparateTies(ef,et,new List<BodyBite>{new BodyBite("a","other",1,1,100,60)},true);
            long e1=(long)ea.motion.X-ed.motion.X,e2=(long)ea.motion.Y-ed.motion.Y;
            if(e1*e1+e2*e2<1200L*1200L) throw new InvalidOperationException("v12 existing overlap deepened");
            foreach(var actor in ef) {Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);}
            // Body positions must be predicted with exactly the same relaxation.
            var ba=new PveFixedFighter("a",new PveFixedMotion(0,0,0,16));
            var bb=new PveFixedFighter("b",new PveFixedMotion(0,1000,0,16));
            var bc=new PveFixedFighter("c",new PveFixedMotion(-3200,-1055,0,16));
            var bf=new[]{ba,bb,bc}; var bt=new List<HeadTieContact>();
            StrengthHeadCombat.Resolve(bf,new[]{power,power,power},true,bt);
            var bs=StrengthHeadCombat.SeparateTies(bf,bt,new List<BodyBite>{new BodyBite("a","other",1,1,100,60)},true);
            long nearest=long.MaxValue;
            for(int i=1;i<ba.motion.Length;i++){var point=ba.motion.Segments[i];long x=(long)bc.motion.X-point.x,y=(long)bc.motion.Y-point.y;nearest=Math.Min(nearest,x*x+y*y);}
            if(nearest<1116L*1116L) throw new InvalidOperationException("v12 moved body into third head");
            foreach(var actor in bf){Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);foreach(var point in actor.motion.Segments){Add(point.x);Add(point.y);}}
            foreach(bool used in bs) Add(used?1:0);
            // The two separated fighters must not create a new head/body contact with each other.
            var pa=new PveFixedFighter("a",new PveFixedMotion(0,0,35592,16));
            var pb=new PveFixedFighter("b",new PveFixedMotion(452,-172,17897,16));
            var pf=new[]{pa,pb}; var pt=new List<HeadTieContact>();
            long peerBefore=long.MaxValue; for(int i=1;i<pa.motion.Length;i++){var p=pa.motion.Segments[i];long x=(long)pb.motion.X-p.x,y=(long)pb.motion.Y-p.y;peerBefore=Math.Min(peerBefore,x*x+y*y);}
            StrengthHeadCombat.Resolve(pf,new[]{power,power},true,pt);
            var ps=StrengthHeadCombat.SeparateTies(pf,pt,new List<BodyBite>{new BodyBite("a","other",1,1,100,60)},true);
            long peerAfter=long.MaxValue; for(int i=1;i<pa.motion.Length;i++){var p=pa.motion.Segments[i];long x=(long)pb.motion.X-p.x,y=(long)pb.motion.Y-p.y;peerAfter=Math.Min(peerAfter,x*x+y*y);}
            if(peerBefore>=1116L*1116L && peerAfter<1116L*1116L) throw new InvalidOperationException("v12 created a new peer head/body contact");
            Add(unchecked((int)peerBefore));Add(unchecked((int)peerAfter));
            foreach(var actor in pf){Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);foreach(var point in actor.motion.Segments){Add(point.x);Add(point.y);}}
            foreach(bool used in ps) Add(used?1:0);
            // Wall contact remains inside the arena even with safety checks.
            foreach(int wall in new[]{PveFixedMotion.Edge-100,-PveFixedMotion.Edge+100}) {
                var wa=new PveFixedFighter("a",new PveFixedMotion(wall,0,0,16));var wb=new PveFixedFighter("b",new PveFixedMotion(wall+1,1000,0,16));
                var wf=new[]{wa,wb};var wt=new List<HeadTieContact>();StrengthHeadCombat.Resolve(wf,new[]{power,power},true,wt);
                var ws=StrengthHeadCombat.SeparateTies(wf,wt,new List<BodyBite>{new BodyBite("a","other",1,1,100,60)},true);
                long x=(long)wa.motion.X-wb.motion.X,y=(long)wa.motion.Y-wb.motion.Y;
                if(!ws[0] || !ws[1] || Math.Abs(wa.motion.X)>PveFixedMotion.Edge || Math.Abs(wb.motion.X)>PveFixedMotion.Edge || x*x+y*y<1440L*1440L) throw new InvalidOperationException("v12 wall separation failed");
                foreach(var actor in wf){Add(actor.motion.X);Add(actor.motion.Y);Add(actor.motion.Angle);foreach(var point in actor.motion.Segments){Add(point.x);Add(point.y);}}
            }
            return "headtie-fixture="+hash.ToString("x16");
        }



        // Real seed-35 match with a deterministic script. The one-shot
        // protection must trigger on real repeated blocks, expire, and not
        // allow the protected player to participate in body combat.
        private static string SqueezeEscapeFixture()
        {
            var world = new PveFixedWorld(35, true, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true,
                localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
                localRecoveryPriority: true, localSqueezeEscape: true);
            byte heading = 0; int previousRemaining = 0, activeTicks = 0, starts = 0;
            bool ended = false, expiryOverlap = false, reboundResumed = false; int expiryTick = -1; hash = 14695981039346656037UL;
            while (!world.Finished && world.Tick < 560)
            {
                if (world.Tick % 8 == 0)
                {
                    var player = world.Fighters[0].motion; long nearest = long.MaxValue; int dx = 0, dy = 0;
                    foreach (var enemy in world.Fighters)
                    {
                        if (enemy.id == "you" || !enemy.alive || enemy.motion.Length <= PveFixedMotion.MinimumLength) continue;
                        var tail = enemy.motion.Segments[enemy.motion.Length - 1];
                        int x = tail.x - player.X, y = tail.y - player.Y; long distance = (long)x * x + (long)y * y;
                        if (distance < nearest) { nearest = distance; dx = x; dy = y; }
                    }
                    if (nearest < long.MaxValue) heading = (byte)(((int)Math.Round(Math.Atan2(dy, dx) * 128 / Math.PI) + 256) & 255);
                }
                if (world.Tick >= 464) heading = 64;
                int previousTick = world.Tick, remainingBefore = world.SqueezeEscapeTicks;
                world.Step(heading, false, true);
                int remaining = world.SqueezeEscapeTicks;
                if (remaining > previousRemaining) starts++;
                if (remainingBefore > 0)
                {
                    activeTicks++;
                    if (!world.Fighters[0].alive || world.LastPlayerBlockedTick == world.Tick ||
                        world.LastPlayerAttackTick == world.Tick || world.LastPlayerDamageTick == world.Tick)
                        throw new InvalidOperationException("Squeeze protection did not prevent head loss or body combat");
                    if (remaining != remainingBefore - 1 && world.Fighters[0].alive)
                        throw new InvalidOperationException("Squeeze countdown changed unexpectedly");
                }
                var projection = world.RenderState();
                var playerProjection = projection.snakes[0];
                if (remaining > 0)
                {
                    if (playerProjection.shield <= 0 || !string.IsNullOrEmpty(projection.strengthHeadThreat))
                        throw new InvalidOperationException("Protected state or head threat was projected incorrectly");
                    foreach (var snake in projection.snakes)
                    {
                        foreach (bool marked in snake.strengthWeakSegments) if (marked) throw new InvalidOperationException("Protected player saw an edible-body marker");
                        foreach (bool marked in snake.strengthThreatSegments) if (marked) throw new InvalidOperationException("Protected player saw a body-threat marker");
                    }
                }
                if (remainingBefore > 0 && remaining == 0 && world.Fighters[0].alive)
                {
                    long nearest = long.MaxValue; var own = world.Fighters[0].motion;
                    foreach (var foe in world.Fighters) if (foe.id != "you" && foe.alive)
                        for (int i = 1; i < foe.motion.Length; i++)
                        { long dx = (long)own.X - foe.motion.Segments[i].x, dy = (long)own.Y - foe.motion.Segments[i].y; nearest = Math.Min(nearest, dx * dx + dy * dy); }
                    expiryOverlap = nearest < 1116L * 1116L; expiryTick = world.Tick;
                }
                if (world.SqueezeEscapeUsed && remaining == 0 && world.Fighters[0].alive) ended = true;
                if (expiryTick >= 0 && world.Tick == expiryTick + 1 && remainingBefore == 0 && world.LastPlayerBlockedTick == world.Tick) reboundResumed = true;
                Add(expiryOverlap ? 1 : 0); Add(reboundResumed ? 1 : 0);
                Add((int)(playerProjection.shield * 1000)); Add(projection.strengthHeadThreat);
                world.AppendReplayDiagnostics(Add); Add(previousTick); Add(heading); Add(world.Tick); Add(remaining);
                Add(world.LastPlayerBlockedTick); Add(world.LastPlayerAttackTick); Add(world.LastPlayerDamageTick);
                Add(world.PlayerSegmentsEaten); Add(world.PlayerSegmentsLostToBites);
                foreach (var fighter in world.Fighters)
                { Add(fighter.alive ? 1 : 0); Add(fighter.motion.Angle); foreach (var part in fighter.motion.Segments) { Add(part.x); Add(part.y); } }
                previousRemaining = remaining;
            }
            if (starts != 1 || !world.SqueezeEscapeUsed || activeTicks != PveFixedWorld.SqueezeEscapeDurationTicks || !ended || !expiryOverlap || !reboundResumed)
                throw new InvalidOperationException("Seed 35 failed squeeze lifecycle, overlap at expiry or resumed rebound: starts=" + starts + " active=" + activeTicks + " ended=" + ended + " overlap=" + expiryOverlap + " rebound=" + reboundResumed);
            return "squeeze-fixture=" + hash.ToString("x16");
        }

        // The spawned food comes from a real bite; repeated controlled AI
        // contacts exercise the priority boundary in both runtimes.
        private static string RecoveryPriorityFixture()
        {
            var world = new PveFixedWorld(42, false, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true,
                localAlignedStart: true, localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true);
            var actors = (PveFixedFighter[])world.Fighters;
            actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-11700, 0, 0, 16));
            for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
            var fruits = (List<PveFixedFruit>)world.Fruit;
            for (int i = 0; i < fruits.Count; i++) fruits[i] = new PveFixedFruit(new CapturePoint(90000, 90000), i % 4);
            world.Step(0, false);
            if (world.LastPlayerDamageTick != 1 || world.RecoverySuppliesUsed != 1)
                throw new InvalidOperationException("Priority fixture did not spawn from a real bite");
            int index = -1;
            for (int i = 0; i < fruits.Count; i++) if (world.IsRecoveryFruit(i)) { index = i; break; }
            if (index < 0) throw new InvalidOperationException("Priority fixture has no recovery fruit");
            var point = fruits[index].position;
            actors[0] = new PveFixedFighter("you", new PveFixedMotion(-50000, -50000, 0, 16)) { shieldTicks = 2000 };
            hash = 14695981039346656037UL;
            while (world.Tick < 1 + PveFixedWorld.RecoveryPriorityDurationTicks)
            {
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(point.x, point.y, 0, 16)) { shieldTicks = 2000 };
                world.Step(0, false);
                world.AppendReplayDiagnostics(Add);
                Add(world.Tick); Add(world.RecoveryPriorityTicks(index)); Add(world.IsRecoveryFruit(index) ? 1 : 0);
                Add(world.RecoverySupplyCollectedByOpponents);
                if (world.Tick < 1 + PveFixedWorld.RecoveryPriorityDurationTicks &&
                    (!world.IsRecoveryFruit(index) || world.RecoverySupplyCollectedByOpponents != 0))
                    throw new InvalidOperationException("AI collected during recovery priority");
            }
            if (world.IsRecoveryFruit(index) || world.RecoverySupplyCollectedByOpponents < 1)
                throw new InvalidOperationException("AI could not collect recovery fruit after priority expired: tick=" + world.Tick + " marked=" + world.IsRecoveryFruit(index) + " collected=" + world.RecoverySupplyCollectedByOpponents);
            return "priority-fixture=" + hash.ToString("x16");
        }

        // Controlled same-frame bite + blocked contact: random match samples
        // alone do not guarantee exercising this v8-specific branch.
        private static string StableBlockedFixture()
        {
            var world = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true,
                localAlignedStart: true, localCappedStart: true, localStableBlocked: true);
            var fighters = (PveFixedFighter[])world.Fighters;
            fighters[0] = new PveFixedFighter("you", new PveFixedMotion(-300, 0, 0, 16));
            fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 1800, 16384, 80));
            fighters[2] = new PveFixedFighter("bot-2", new PveFixedMotion(13500, 0, 0, 16));
            for (int i = 3; i < fighters.Length; i++) fighters[i].alive = false;
            world.Step(0, false);
            if (world.LastPlayerAttackTick != 1 || world.LastPlayerAttackCount != 1 || world.LastPlayerBlockedTick != 1)
                throw new InvalidOperationException("Stable blocked fixture did not exercise both actual outcomes");
            hash = 14695981039346656037UL;
            world.AppendReplayDiagnostics(Add);
            Add(world.LastPlayerAttackTick); Add(world.LastPlayerAttackCount); Add(world.LastPlayerBlockedTick);
            foreach (var fighter in world.Fighters)
            {
                Add(fighter.id); Add(fighter.alive ? 1 : 0); Add(fighter.motion.Angle);
                foreach (var part in fighter.motion.Segments) { Add(part.x); Add(part.y); }
            }
            return "stable-fixture=" + hash.ToString("x16");
        }
    }
}
