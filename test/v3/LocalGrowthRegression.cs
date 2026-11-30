using System;
using System.Collections.Generic;
using SnakeClub.Core;

public static class LocalGrowthRegression
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static PveFixedWorld World(int seed, bool first, int level, bool guard = false, bool opportunity = false, bool multi = false) => new(seed, first, null, true,
        localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true,
        localSafeRecovery: true, localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
        localRecoveryPriority: true, localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
        localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true,
        localBiteGuard: guard, localOpportunitySpawn: opportunity, localGrowthLevel: level, localMultiOpening: multi);
    public static void Run()
    {
        Check(StrengthLocalGrowth.Level(-1) == 1 && StrengthLocalGrowth.Level(49) == 1 && StrengthLocalGrowth.Level(50) == 2 &&
            StrengthLocalGrowth.Level(int.MaxValue) == 41, "local level boundaries");
        Check(StrengthLocalGrowth.BasePower(1) == 120 && StrengthLocalGrowth.Hardness(1) == 80 &&
            StrengthLocalGrowth.BasePower(41) == 130 && StrengthLocalGrowth.Hardness(41) == 120, "local growth endpoints");
        for (int level = 2; level <= 41; level++)
            Check(StrengthLocalGrowth.BasePower(level) >= StrengthLocalGrowth.BasePower(level - 1) &&
                StrengthLocalGrowth.Hardness(level) > StrengthLocalGrowth.Hardness(level - 1), "growth must be monotonic");
        var novice = World(1, false, 1); var veteran = World(1, false, 41);
        var tickSetter = typeof(PveFixedWorld).GetProperty("Tick").GetSetMethod(true);
        foreach (int tick in new[] { 240, 270, 300, 301 })
        {
            tickSetter.Invoke(novice, new object[] { tick }); tickSetter.Invoke(veteran, new object[] { tick });
            bool hasLow = novice.TryGetStrength("you", out var low, out _);
            bool hasHigh = veteran.TryGetStrength("you", out var high, out _);
            Check(hasLow && hasHigh, "growth strength unavailable");
            if (tick == 240) Check(novice.CurrentPlayerHardness == 250 && veteran.CurrentPlayerHardness == 250 && low.attack == high.attack, "opening must preserve its fixed boost");
            if (tick == 270) Check(novice.CurrentPlayerHardness == 165 && veteran.CurrentPlayerHardness == 185, "growth must affect the gradual defense taper");
            if (tick == 300) Check(novice.CurrentPlayerHardness == 80 && veteran.CurrentPlayerHardness == 120 && low.attack == high.attack, "opening taper endpoint");
            if (tick == 301) Check(low.attack == 120 && high.attack == 130, "growth power must apply after the opening boost");
        }
        var player = new StrengthInputs { basePower = 130, hardness = 120, length = 16, speed = 300, baseSpeed = 300, randomFactor = 1000, operationFactor = 1000 };
        Check(BodyStrength.FirstEdibleBodySegment(player, 100) == 13, "maximum local growth must retain a weak tail against a starting opponent");
        Check(StrengthLocalGrowth.EarnedExperience(false, 1, 500, 4, 1) == 0 &&
            StrengthLocalGrowth.EarnedExperience(true, 0, 500, 4, 1) == 0 &&
            StrengthLocalGrowth.EarnedExperience(true, 1, 1, 0, 0) == 5 &&
            StrengthLocalGrowth.EarnedExperience(true, 1, int.MaxValue, int.MaxValue, int.MaxValue) == 40 &&
            StrengthLocalGrowth.AddExperience(int.MaxValue, int.MaxValue) == StrengthLocalGrowth.MaxExperience,
            "local XP must be earned only on completion and remain bounded");
        foreach (bool first in new[] { false, true })
        {
            var original = World(713, first, 0); var levelOne = World(713, first, 1);
            while (!original.Finished && !levelOne.Finished)
            {
                byte h = (byte)(original.Tick * 7); bool boost = original.Tick % 100 >= 80;
                original.Step(h, boost, true); levelOne.Step(h, boost, true);
                Check(original.Tick == levelOne.Tick && original.Winner == levelOne.Winner && original.Finished == levelOne.Finished, "level one changed baseline outcomes");
                for (int i = 0; i < original.Fighters.Count; i++)
                {
                    var a = original.Fighters[i]; var b = levelOne.Fighters[i];
                    Check(a.alive == b.alive && a.motion.X == b.motion.X && a.motion.Y == b.motion.Y && a.motion.Angle == b.motion.Angle && a.motion.Length == b.motion.Length && a.kills == b.kills, "level one changed baseline motion");
                }
                for (int i = 0; i < original.Fruit.Count; i++)
                    Check(original.Fruit[i].position.x == levelOne.Fruit[i].position.x && original.Fruit[i].position.y == levelOne.Fruit[i].position.y, "level one changed baseline fruit");
            }
            Check(original.Finished && levelOne.Finished && StrengthStateDigest.Compute(original) != StrengthStateDigest.Compute(levelOne), "level one version isolation");
        }
        foreach (bool multi in new[] { false, true }) foreach (bool first in new[] { false, true }) foreach (int level in new[] { 1, 21, 41 }) for (int seed = 1; seed <= 4; seed++)
        {
            var w = World(seed, first, level, multi: multi); var tape = new List<byte>();
            Check(w.RulesVersion == (multi ? PveFixedRecording.LocalStrengthMultiGrowthRules : PveFixedRecording.LocalStrengthGrowthRules) && w.LocalGrowthLevel == level, "growth rules identity");
            while (!w.Finished)
            {
                byte heading = (byte)(w.Tick * 13 + seed); bool boost = w.Tick % 120 >= 95;
                tape.Add(heading); tape.Add((byte)(2 | (boost ? 1 : 0))); w.Step(heading, boost, true);
            }
            Check(PveFixedRecording.TryReplayLocalGrowth(w.RulesVersion, seed, first, level, tape.ToArray(), out var replay) &&
                StrengthStateDigest.Compute(w) == StrengthStateDigest.Compute(replay) && StrengthStateDigest.ComputeV2(w) == StrengthStateDigest.ComputeV2(replay), "growth replay diverged");
            var alternate = multi ? PveFixedRecording.LocalStrengthGrowthRules : PveFixedRecording.LocalStrengthMultiGrowthRules;
            bool alternateValid = PveFixedRecording.TryReplayLocalGrowth(alternate, seed, first, level, tape.ToArray(), out var alternateReplay);
            Check(!alternateValid || StrengthStateDigest.Compute(w) != StrengthStateDigest.Compute(alternateReplay), "combined and standalone rules were not isolated");
            Check(!PveFixedRecording.TryReplayLocalStrength(w.RulesVersion, seed, first, tape.ToArray(), out _), "growth recording accepted without its level");
            int different = level == 41 ? 1 : 41;
            bool otherValid = PveFixedRecording.TryReplayLocalGrowth(w.RulesVersion, seed, first, different, tape.ToArray(), out var other);
            Check(!otherValid || StrengthStateDigest.Compute(w) != StrengthStateDigest.Compute(other), "growth snapshot did not bind level");
        }
        for (int seed = 1; seed <= 128; seed++) foreach (int level in new[] { 1, 41 })
        {
            var world = World(seed, false, level, multi: true);
            for (int i = 1; i < world.Fighters.Count; i++)
                Check(OpeningSpawnGeometry.IsClear(world.Fighters[i].motion, world.Fighters, i), "combined opening spawned overlapping or outside margin");
        }
        foreach (bool guard in new[] { false, true })
        {
            bool rejected = false;
            try { _ = World(1, false, 41, guard: guard, opportunity: !guard); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "growth accepted an incompatible candidate");
        }
        Check(!PveFixedRecording.TryReplayLocalGrowth(PveFixedRecording.LocalStrengthOpeningFruitRules, 1, false, 1, Array.Empty<byte>(), out _),
            "growth accepted an old rules marker");
        foreach (int invalid in new[] { -1, 42, int.MaxValue })
        {
            bool rejected = false; try { _ = World(1, false, invalid); } catch (ArgumentException) { rejected = true; }
            Check(rejected && !PveFixedRecording.TryReplayLocalGrowth(PveFixedRecording.LocalStrengthGrowthRules, 1, false, invalid, Array.Empty<byte>(), out _), "invalid level accepted");
        }
    }
}
