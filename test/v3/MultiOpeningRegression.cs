using System;
using System.Collections.Generic;
using SnakeClub.Core;

public static class MultiOpeningRegression
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static PveFixedWorld World(int seed, bool first) => new(seed, first, null, true,
        localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true,
        localSafeRecovery: true, localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
        localRecoveryPriority: true, localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
        localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true,
        localMultiOpening: true);

    public static void Run()
    {
        for (int seed = 1; seed <= 256; seed++)
        foreach (bool first in new[] { false, true })
        {
            var world = World(seed, first);
            Check(world.RulesVersion == PveFixedRecording.LocalStrengthMultiOpeningRules, "wrong candidate rule");
            for (int i = 1; i < world.Fighters.Count; i++)
                Check(OpeningSpawnGeometry.IsClear(world.Fighters[i].motion, world.Fighters, i), "candidate spawned overlapping or outside margin");
            if (seed > 8) continue;
            var tape = new List<byte>();
            while (!world.Finished)
            {
                byte direction = (byte)(world.Tick * 13 + seed);
                bool boost = world.Tick % 120 >= 95;
                tape.Add(direction); tape.Add((byte)(2 | (boost ? 1 : 0)));
                world.Step(direction, boost, true);
            }
            Check(PveFixedRecording.TryReplayLocalStrength(world.RulesVersion, seed, first, tape.ToArray(), out var replay) &&
                StrengthStateDigest.Compute(world) == StrengthStateDigest.Compute(replay) &&
                StrengthStateDigest.ComputeV2(world) == StrengthStateDigest.ComputeV2(replay), "candidate replay mismatch");
            Check(!PveFixedRecording.TryReplayLocalStrength("strength-local-multi-opening-unknown", seed, first, tape.ToArray(), out _),
                "unknown candidate rule accepted");
        }
        bool threw = false;
        try { _ = new PveFixedWorld(1, false, null, true, localMultiOpening: true); } catch (ArgumentException) { threw = true; }
        Check(threw, "candidate without baseline accepted");
        Check(!PveFixedRecording.TryReplayStrength(1, false, new byte[] { 0, 2 }, out _,
            localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true,
            localSafeRecovery: true, localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
            localRecoveryPriority: true, localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
            localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true,
            localOpportunitySpawn: true, localMultiOpening: true), "candidate combined with earlier opportunity replay");
    }
}
