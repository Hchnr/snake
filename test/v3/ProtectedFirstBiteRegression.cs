using System;
using System.Collections.Generic;
using System.Reflection;
using SnakeClub.Core;

public static class ProtectedFirstBiteRegression
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static PveFixedWorld World(int seed, bool first, int level = 1, bool candidate = true, bool reserve = false) => new(seed, first, null, true,
        localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true,
        localSafeRecovery: true, localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
        localRecoveryPriority: true, localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
        localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true,
        localGrowthLevel: level, localMultiOpening: true, localProtectedBite: candidate, localBoostReserve: reserve);
    public static void Run()
    {
        foreach (bool allow in new[] { false, true }) foreach (bool protectedTarget in new[] { false, true })
        foreach (bool player in new[] { false, true }) foreach (bool squeeze in new[] { false, true })
        {
            var a = new PveFixedFighter(player ? "you" : "bot-a", new PveFixedMotion(-11700, 0, 0, 16)) { shieldTicks = 1, squeezeEscapeTicks = squeeze ? 1 : 0 };
            var d = new PveFixedFighter("target", new PveFixedMotion(0, 0, 0, 16)) { shieldTicks = protectedTarget ? 1 : 0 };
            var power = new StrengthInputs { basePower = 100, speed = 1000, baseSpeed = 1000, randomFactor = 1000, operationFactor = 1000 };
            var bites = new StrengthBodyCombat().ResolveBuffered(0, new[] { a, d }, new[] { power, power }, allowProtectedPlayer: allow);
            Check((bites.Count == 1) == (allow && player && !protectedTarget && !squeeze), "shield contact eligibility");
            if (bites.Count == 1) Check(bites[0].removed == 3 && a.motion.Length == 19 && d.motion.Length == 13, "protected bite did not apply real body transfer");
        }
        var headA = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16)) { shieldTicks = 1 };
        var headB = new PveFixedFighter("bot", new PveFixedMotion(300, 0, 0, 16));
        var headPower = new StrengthInputs { basePower = 100, speed = 1000, baseSpeed = 1000, randomFactor = 1000, operationFactor = 1000, length = 16 };
        StrengthHeadCombat.Resolve(new[] { headA, headB }, new[] { headPower, headPower });
        Check(headA.alive && headB.alive, "protected head contact changed");
        var world = World(52, true);
        var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
        fighters[0] = new PveFixedFighter("you", new PveFixedMotion(-11700, 0, 0, 16)) { shieldTicks = 10 };
        fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 16));
        for (int i = 2; i < fighters.Length; i++) fighters[i].alive = false;
        var state = world.RenderState();
        Check(world.BirthProtectedBiteActive && state.snakes[1].strengthWeakSegments.Contains(true), "valid target was not marked while protected");
        Check(!state.snakes[0].strengthThreatSegments.Contains(true), "protected player's body incorrectly marked threatened");
        var notice = new StrengthProtectionNotice(); notice.Observe(world, state, "you");
        Check(notice.Text(world, state, "you", false).Contains("金点可尝试吞食"), "unprotected-opponent cue disagrees with candidate");
        fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, PveFixedMotion.MinimumLength));
        state = world.RenderState();
        Check(!state.snakes[1].strengthWeakSegments.Contains(true) && notice.Text(world, state, "you", false).Contains("暂无可吃弱点"),
            "unprotected minimum-length opponent advertised a nonexistent weak point");
        fighters[1].alive = false; state = world.RenderState();
        Check(notice.Text(world, state, "you", false).Contains("暂无可吃弱点"), "no opponents incorrectly reported protected opponents");
        fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 16));
        state = world.RenderState();
        Check(notice.Text(world, state, "you", false).Contains("金点可尝试吞食"), "eligible weak point did not restore guidance");
        fighters[1].shieldTicks = 1; state = world.RenderState();
        Check(!state.snakes[1].strengthWeakSegments.Contains(true), "protected defender marked edible");
        Check(notice.Text(world, state, "you", false).Contains("对手也有保护"), "protected-opponent cue incorrectly suggested a bite");
        fighters[1].shieldTicks = 0; fighters[0].squeezeEscapeTicks = 1; state = world.RenderState();
        Check(!world.BirthProtectedBiteActive && !state.snakes[1].strengthWeakSegments.Contains(true), "squeeze protection allowed protected bite");
        fighters[0].squeezeEscapeTicks = 0; fighters[0].shieldTicks = 0; state = world.RenderState();
        Check(!world.BirthProtectedBiteActive && state.snakes[1].strengthWeakSegments.Contains(true), "normal bite cue did not resume after protection");
        var played = World(52, true);
        var realFighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(played);
        realFighters[0] = new PveFixedFighter("you", new PveFixedMotion(-11700, 0, 0, 16)) { shieldTicks = 10 };
        realFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 16));
        for (int i = 2; i < realFighters.Length; i++) realFighters[i].alive = false;
        played.Step(0, false, true);
        Check(played.PlayerSegmentsEaten > 0 && played.LastPlayerAttackTick == played.Tick && realFighters[0].shieldTicks > 0 && played.LastPlayerDamageTick < 0,
            "world step did not grant protected body bite without damage");
        var bank = new StrengthBoostReserve();
        bank.Award(1, false, false, true); bank.Award(1, true, true, true); bank.Award(1, true, false, false);
        Check(bank.Granted == 0 && bank.Banked == 0, "invalid or simultaneous damage earned boost");
        bank.Award(1, true, false, true); bank.Award(300, true, false, true);
        Check(bank.Granted == 20 && bank.Banked == 20, "boost grant or cooldown was wrong");
        bank.Award(301, true, false, true); bank.Award(601, true, false, true); bank.Award(901, true, false, true); bank.Award(1201, true, false, true);
        Check(bank.Granted == 80 && bank.Banked == 80 && bank.LastAwardTick == 901, "boost cap was exceeded");
        bank.Release(160); Check(bank.Banked == 80, "full allowance consumed reserve");
        bank.Release(155); Check(bank.Banked == 75, "reserve did not fill available allowance");
        bank.Release(0); Check(bank.Banked == 0, "reserve failed to empty into allowance");
        var bonusWorld = World(52, true, reserve: true);
        var bonusFighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(bonusWorld);
        bonusFighters[0] = new PveFixedFighter("you", new PveFixedMotion(-11700, 0, 0, 16)) { shieldTicks = 10 };
        bonusFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 16));
        for (int i = 2; i < bonusFighters.Length; i++) bonusFighters[i].alive = false;
        bonusWorld.Step(0, false, true);
        Check(bonusWorld.LastPlayerAttackTick == bonusWorld.Tick && bonusWorld.BoostReserveBanked == 20 && bonusWorld.FreeBoostRemaining == 160 &&
            bonusWorld.RulesVersion == PveFixedRecording.LocalStrengthBoostReserveRules, "real protected bite failed to award banked boost");
        bonusWorld.Step(0, true, true);
        Check(bonusWorld.FreeBoostTicksUsed == 1 && bonusWorld.BoostReserveBanked == 19 && bonusWorld.FreeBoostRemaining == 160,
            "boost use did not draw one tick from the bank");
        var exhausted = World(52, false, reserve: true);
        var bankField = typeof(PveFixedWorld).GetField("boostReserve", BindingFlags.Instance | BindingFlags.NonPublic);
        var exhaustedBank = (StrengthBoostReserve)bankField.GetValue(exhausted);
        exhaustedBank.Award(0, true, false, true);
        typeof(PveFixedWorld).GetProperty("FreeBoostTicksUsed").SetValue(exhausted, PveFixedWorld.FreeBoostDurationTicks);
        exhausted.Step(0, true, true);
        Check(exhausted.FreeBoostTicksUsed == PveFixedWorld.FreeBoostDurationTicks + 1 && exhausted.BoostReserveBanked == 0 &&
            exhausted.FreeBoostRemaining == 19, "depleted allowance charged the body before releasing saved boost");
        Check(!World(52, false).BirthProtectedBiteActive, "ordinary round gained first-run shield benefit");
        bool rejected = false;
        try { _ = new PveFixedWorld(1, true, null, true, localProtectedBite: true); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "candidate accepted outside isolated combined preview");
        foreach (bool first in new[] { true, false }) foreach (int level in new[] { 1, 41 }) for (int seed = 1; seed <= 4; seed++)
        {
            var bankWorld = World(seed, first, level, reserve: true); var bankTape = new List<byte>();
            while (!bankWorld.Finished)
            {
                byte h = (byte)(bankWorld.Tick * 13 + seed); bool b = bankWorld.Tick % 120 >= 95;
                bankTape.Add(h); bankTape.Add((byte)(2 | (b ? 1 : 0))); bankWorld.Step(h, b, true);
            }
            Check(PveFixedRecording.TryReplayLocalGrowth(bankWorld.RulesVersion, seed, first, level, bankTape.ToArray(), out var bankReplay) &&
                StrengthStateDigest.Compute(bankWorld) == StrengthStateDigest.Compute(bankReplay) && StrengthStateDigest.ComputeV2(bankWorld) == StrengthStateDigest.ComputeV2(bankReplay),
                "banked boost replay divergence");
            Check(!PveFixedRecording.TryReplayLocalStrength(bankWorld.RulesVersion, seed, first, bankTape.ToArray(), out _), "bank replay accepted without level");
            var w = World(seed, first, level); var tape = new List<byte>();
            Check(w.RulesVersion == PveFixedRecording.LocalStrengthProtectedBiteRules, "candidate rules marker");
            while (!w.Finished)
            {
                byte heading = (byte)(w.Tick * 13 + seed); bool boost = w.Tick % 120 >= 95;
                tape.Add(heading); tape.Add((byte)(2 | (boost ? 1 : 0))); w.Step(heading, boost, true);
            }
            Check(PveFixedRecording.TryReplayLocalGrowth(w.RulesVersion, seed, first, level, tape.ToArray(), out var replay) &&
                StrengthStateDigest.Compute(w) == StrengthStateDigest.Compute(replay) && StrengthStateDigest.ComputeV2(w) == StrengthStateDigest.ComputeV2(replay), "candidate replay divergence");
            Check(!PveFixedRecording.TryReplayLocalStrength(w.RulesVersion, seed, first, tape.ToArray(), out _), "candidate accepted without level");
            bool oldValid = PveFixedRecording.TryReplayLocalGrowth(PveFixedRecording.LocalStrengthMultiGrowthRules, seed, first, level, tape.ToArray(), out var old);
            Check(!oldValid || StrengthStateDigest.Compute(w) != StrengthStateDigest.Compute(old), "candidate replay not isolated from old rules");
        }
    }
}
