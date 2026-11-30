using System;
using System.Text;
using SnakeClub.Core;

namespace SnakeClub.Tests
{
    // Diagnostic only: one controlled real contact and sampled complete matches.
    public static class BiteGuardVector
    {
        private static PveFixedWorld World(int seed) => new PveFixedWorld(seed, false, null, true,
            localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true,
            localSafeRecovery: true, localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
            localRecoveryPriority: true, localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
            localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true, localBiteGuard: true);
        private static PveFixedFighter Fighter(string id, int x, int y = 0, int angle = 0, int length = 16) =>
            new PveFixedFighter(id, new PveFixedMotion(x, y, angle, length));
        public static string Compute()
        {
            ulong hash = 14695981039346656037UL;
            void Add(int value) { unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } } }
            void Sample(PveFixedWorld w)
            {
                w.AppendReplayDiagnostics(Add);
                Add(w.Tick); Add(w.Finished ? 1 : 0); Add(w.BiteGuardRemaining);
                Add(w.LastPlayerAttackTick); Add(w.LastPlayerAttackCount); Add(w.LastPlayerDamageTick); Add(w.LastPlayerDamageCount);
                Add(w.PlayerSegmentsEaten); Add(w.PlayerSegmentsLostToBites);
                foreach (var fighter in w.Fighters)
                {
                    Add(fighter.alive ? 1 : 0); Add(fighter.shieldTicks); Add(fighter.kills);
                    Add(fighter.motion.Angle); Add(fighter.motion.Length);
                    foreach (var p in fighter.motion.Segments) { Add(p.x); Add(p.y); }
                }
                foreach (var fruit in w.Fruit) { Add(fruit.position.x); Add(fruit.position.y); Add(fruit.color); }
            }
            var controlled = World(1); var actors = (PveFixedFighter[])controlled.Fighters;
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", 12000);
            for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
            controlled.Step(0, false, true); Sample(controlled);
            if (controlled.LastBiteGuardAwardTick != controlled.Tick || controlled.BiteGuardRemaining != 60)
                throw new InvalidOperationException("Controlled actual attack did not award guard");
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", -4500, 400, 16384, 80);
            actors[2] = Fighter("bot-2", -11700, -400, 49152, 80);
            controlled.Step(0, false, true); Sample(controlled);
            if (controlled.LastPlayerDamageCount != 2 || controlled.LastBiteGuardConsumedTick != controlled.Tick || controlled.BiteGuardRemaining != 0)
                throw new InvalidOperationException("Controlled two-attacker contact did not consume guard and cap both losses");
            string fixture = hash.ToString("x16"); var matches = new StringBuilder();
            int awarded = 0, consumed = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                hash = 14695981039346656037UL; var w = World(seed);
                while (!w.Finished)
                {
                    byte heading = (byte)((w.Tick * 13 + seed) % 256);
                    w.Step(heading, w.Tick % 80 < 30, true); Sample(w);
                    if (w.LastBiteGuardAwardTick == w.Tick) awarded++;
                    if (w.LastBiteGuardConsumedTick == w.Tick) consumed++;
                }
                if (seed > 1) matches.Append(',');
                matches.Append(hash.ToString("x16"));
            }
            return "v17-fixture=" + fixture + ";v17-matches=" + matches + ";awarded=" + awarded + ";consumed=" + consumed;
        }
    }
}
