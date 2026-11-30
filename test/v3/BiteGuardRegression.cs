using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SnakeClub.Core;

public static class BiteGuardRegression
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static PveFixedFighter Fighter(string id, int x, int y = 0, int angle = 0, int length = 16) => new(id, new PveFixedMotion(x, y, angle, length));
    static StrengthInputs Power(int power) => new() { basePower = power, speed = 1000, baseSpeed = 1000, randomFactor = 1000, operationFactor = 1000 };
    static PveFixedWorld World(int seed = 1) => new(seed, false, null, true, localAdvantage: true, localOpeningFood: true,
        localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
        localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
        localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
        localOpeningDefense: true, localOpeningFruit: true, localBiteGuard: true);
    static void Set(PveFixedWorld world, string name, int value) => typeof(PveFixedWorld).GetProperty(name).GetSetMethod(true).Invoke(world, new object[] { value });
    public static void Run()
    {
        foreach (bool guard in new[] { false, true })
        {
            var a = Fighter("a", -4500, 800, 16384); var b = Fighter("b", -11700, -800, 49152); var target = Fighter("you", 0);
            var bites = new StrengthBodyCombat().ResolveBuffered(0, new[] { a, b, target }, new[] { Power(300), Power(300), Power(100) }, true, true, guard ? "you" : null);
            Check(bites.Count == 2 && bites.All(x => x.removed == (guard ? 1 : 3)), "guard must cap each real eligible simultaneous bite");
            Check(target.motion.Length == (guard ? 14 : 10) && a.motion.Length == (guard ? 17 : 19) && b.motion.Length == (guard ? 17 : 19), "damage and attacker growth must agree");
        }
        {
            var a = Fighter("a", -4500, 800, 16384); var target = Fighter("you", 0);
            var bites = new StrengthBodyCombat().ResolveBuffered(0, new[] { a, target }, new[] { Power(10), Power(1000) }, true, true, "you");
            Check(bites.Count == 0, "guard must not change eligibility");
        }
        {
            var w = World(); var actors = (PveFixedFighter[])w.Fighters;
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", 12000); for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
            w.Step(0, false, true);
            Check(w.LastPlayerAttackTick == w.Tick && w.LastPlayerDamageTick != w.Tick && w.LastBiteGuardAwardTick == w.Tick && w.BiteGuardRemaining == 60, "actual bite must award a three-second guard");
        }
        {
            var w = World(); var actors = (PveFixedFighter[])w.Fighters;
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", -4500, 400, 16384, 80); actors[2] = Fighter("bot-2", -11700, -400, 49152, 80); for (int i = 3; i < actors.Length; i++) actors[i].alive = false;
            Set(w, "LastBiteGuardAwardTick", 0); Set(w, "BiteGuardUntilTick", 60);
            w.Step(0, false, true);
            Check(w.LastPlayerDamageTick == w.Tick && w.LastPlayerDamageCount == 2 && w.LastBiteGuardConsumedTick == w.Tick && w.BiteGuardRemaining == 0, "guard must consume after all same-step damage");
            Check(StrengthContactNotice.Text(w, w.Tick, out bool warning) == "护尾生效 · 失 2 节" && warning,
                "actual guard consumption must report real aggregate loss");
            Check(StrengthContactNotice.Text(w, w.Tick + 19, out warning) == "护尾生效 · 失 2 节" && warning &&
                StrengthContactNotice.Text(w, w.Tick + 20, out _) == "", "guard notice duration");
            Set(w, "LastPlayerAttackTick", w.Tick); Set(w, "LastPlayerAttackCount", 3);
            Set(w, "LastPlayerBlockedTick", w.Tick); Set(w, "LastPlayerHeadTieTick", w.Tick);
            Check(StrengthContactNotice.Text(w, w.Tick, out warning) == "护尾生效 · 互吃 +3/-2 · 遇强弹开 · 正面弹开" && warning,
                "guard notice must retain simultaneous actual outcomes");
            Set(w, "LastPlayerAttackTick", w.Tick + 1);
            Check(StrengthContactNotice.Text(w, w.Tick + 1, out warning) == "吃掉身体 3 节！" && !warning,
                "an older guard event must not override newer combat");
        }
        {
            var w = World(); var actors = (PveFixedFighter[])w.Fighters;
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", -4500, 400, 16384, 80); actors[2] = Fighter("bot-2", -11700, -400, 49152, 80);
            actors[3] = Fighter("bot-3", 12000); for (int i = 4; i < actors.Length; i++) actors[i].alive = false;
            w.Step(0, false, true);
            Check(w.LastPlayerAttackTick == w.Tick && w.LastPlayerDamageTick == w.Tick && w.LastBiteGuardAwardTick == -1,
                "mutual damage must not award guard on the same step");
        }
        foreach (int start in new[] { 59, 60 })
        {
            var w = World(); var actors = (PveFixedFighter[])w.Fighters;
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", -4500, 400, 16384, 80); for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
            Set(w, "Tick", start); Set(w, "LastBiteGuardAwardTick", 0); Set(w, "BiteGuardUntilTick", 60);
            w.Step(0, false, true);
            Check(w.LastPlayerDamageCount == (start == 59 ? 1 : 3) && (w.LastBiteGuardConsumedTick == w.Tick) == (start == 59), "guard duration boundary");
        }
        foreach (int start in new[] { 299, 300 })
        {
            var w = World(); var actors = (PveFixedFighter[])w.Fighters;
            actors[0] = Fighter("you", 0); actors[1] = Fighter("bot-1", 12000); for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
            Set(w, "Tick", start); Set(w, "LastBiteGuardAwardTick", 1);
            w.Step(0, false, true);
            Check(w.LastPlayerAttackTick == w.Tick && w.LastBiteGuardAwardTick == (start == 299 ? 1 : w.Tick), "guard cooldown boundary");
        }
        for (int seed = 1; seed <= 8; seed++)
        {
            var w = World(seed); var tape = new List<byte>();
            while (!w.Finished) { byte h = (byte)((w.Tick * 13 + seed) % 256); tape.Add(h); tape.Add(2); w.Step(h, false, true); }
            Check(w.RulesVersion == PveFixedRecording.LocalStrengthBiteGuardRules && PveFixedRecording.TryReplayLocalStrength(w.RulesVersion, seed, false, tape.ToArray(), out var replay) && StrengthStateDigest.Compute(w) == StrengthStateDigest.Compute(replay) && StrengthStateDigest.ComputeV2(w) == StrengthStateDigest.ComputeV2(replay), "v17 deterministic replay");
        }
    }
}
