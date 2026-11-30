using System;
using SnakeClub.Core;

public static class BodyBoundsRegression
{
    private static StrengthInputs Power(int value) => new StrengthInputs { basePower = value, speed = 1000, baseSpeed = 1000, randomFactor = 1000, operationFactor = 1000 };
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void Run()
    {
        Check(BodyBoundsVector.Compute() == "hash=e636602af00822d7 hits=1799 blocked=2223",
            "10,000 sampled collision snapshots changed from the pre-optimization result");
        // Each head is separated from the target head, so only the exact body
        // contact radius and not the head-collision exclusion decides the hit.
        foreach (int sign in new[] { -1, 1 })
        foreach (int distance in new[] { 1115, 1116, 1117 })
        foreach (bool tail in new[] { false, true })
        {
            int x = tail ? -13500 - distance : -4500;
            int y = tail ? 0 : sign * distance;
            if (tail && sign < 0) continue; // Only the outward tail direction is isolated.
            var attacker = new PveFixedFighter("a", new PveFixedMotion(x, y, 0, 16));
            var target = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            var combat = new StrengthBodyCombat();
            var hits = combat.ResolveBuffered(0, new[] { attacker, target }, new[] { Power(300), Power(100) }, true, true);
            Check((hits.Count > 0) == (distance < 1116), "broad phase changed the strict body-radius boundary");
            if (distance < 1116) Check(hits[0].attacker == "a" && hits[0].defender == "you", "wrong actual body contact");
        }
        {
            var attacker = new PveFixedFighter("a", new PveFixedMotion(-4500, 1115, 0, 16));
            var target = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            var combat = new StrengthBodyCombat();
            var hits = combat.ResolveBuffered(0, new[] { attacker, target }, new[] { Power(10), Power(1000) }, true, true);
            Check(hits.Count == 0 && combat.AllBlockedContacts.Count == 1 && combat.AllBlockedContacts[0].attacker == "a", "broad phase hid an ineligible contact needed for bounce");
        }
    }
}
