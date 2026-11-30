using System;
using System.Collections.Generic;
using SnakeClub.Core;

public static class OpportunitySpawnRegression
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static PveFixedWorld World(int seed, bool first, bool opportunity) => new(seed, first, null, true,
        localAdvantage: true, localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true,
        localSafeRecovery: true, localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
        localRecoveryPriority: true, localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true,
        localOpeningBoost: true, localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true,
        localOpportunitySpawn: opportunity);
    public static void Run()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var original = World(seed, true, false); var first = World(seed, true, true);
            for (int i = 0; i < original.Fighters.Count; i++)
                Check(original.Fighters[i].motion.X == first.Fighters[i].motion.X && original.Fighters[i].motion.Y == first.Fighters[i].motion.Y && original.Fighters[i].motion.Angle == first.Fighters[i].motion.Angle, "first practice start changed");
            foreach (bool tutorial in new[] { false, true })
            {
                var world = World(seed, tutorial, true); var tape = new List<byte>();
                if (!tutorial) Check(world.Fighters[1].motion.Angle == 0, "ordinary opponent heading must match candidate");
                while (!world.Finished)
                {
                    byte heading = (byte)(world.Tick * 13 + seed); bool boost = world.Tick % 120 >= 95;
                    tape.Add(heading); tape.Add((byte)(2 | (boost ? 1 : 0))); world.Step(heading, boost, true);
                }
                Check(world.RulesVersion == PveFixedRecording.LocalStrengthOpportunityRules, "candidate rules marker");
                Check(PveFixedRecording.TryReplayLocalStrength(world.RulesVersion, seed, tutorial, tape.ToArray(), out var replay) &&
                    StrengthStateDigest.Compute(world) == StrengthStateDigest.Compute(replay) && StrengthStateDigest.ComputeV2(world) == StrengthStateDigest.ComputeV2(replay), "candidate replay divergence");
            }
        }
        bool threw = false;
        try { _ = new PveFixedWorld(1, false, null, true, localOpportunitySpawn: true); } catch (ArgumentException) { threw = true; }
        Check(threw, "candidate accepted without its baseline");
    }
}
