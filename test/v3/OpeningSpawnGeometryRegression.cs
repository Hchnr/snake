using System;
using System.Collections.Generic;
using SnakeClub.Core;

public static class OpeningSpawnGeometryRegression
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        var placed = new[] { new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16)) };
        Check(!OpeningSpawnGeometry.IsClear(new PveFixedMotion(-19000, 0, 128 * 256, 16), placed, 1),
            "rear opponent body intersects the player tail");
        Check(OpeningSpawnGeometry.IsClear(new PveFixedMotion(-19000, 0, 64 * 256, 16), placed, 1),
            "sideways rear opponent should clear the player");
        Check(!OpeningSpawnGeometry.IsClear(new PveFixedMotion(0, 2199, 0, 16), placed, 1) &&
            OpeningSpawnGeometry.IsClear(new PveFixedMotion(0, 2200, 0, 16), placed, 1),
            "segment clearance threshold is inconsistent");
        Check(!OpeningSpawnGeometry.IsClearAt(0, 2199, 0, placed, 1) && OpeningSpawnGeometry.IsClearAt(0, 2200, 0, placed, 1),
            "allocation-free clearance threshold is inconsistent");
        Check(!OpeningSpawnGeometry.IsClear(new PveFixedMotion(PveFixedMotion.Edge - 999, 0, 0, 16), placed, 0),
            "head outside the allowed edge margin");
        Check(!OpeningSpawnGeometry.IsClear(new PveFixedMotion(-PveFixedMotion.Edge + 1000, 0, 0, 16), placed, 0),
            "tail outside the allowed edge margin");
        Check(OpeningSpawnGeometry.IsClear(new PveFixedMotion(0, 0, 0, 16), placed, 0),
            "unplaced fighters must not be considered");
        bool invalid = false;
        try { OpeningSpawnGeometry.IsClear(placed[0].motion, placed, 2); } catch (ArgumentOutOfRangeException) { invalid = true; }
        Check(invalid, "invalid placed count accepted");

        var blocked = new List<PveFixedFighter>
        {
            new PveFixedFighter("block-first", new PveFixedMotion(-80000, -80000, 0, 16))
        };
        Check(OpeningSpawnGeometry.TryFindGrid(blocked, blocked.Count, out var grid) && grid.x == -60000 && grid.y == -80000,
            "fallback did not skip the blocked first position in fixed order");
        Check(OpeningSpawnGeometry.TryFindGrid(blocked, blocked.Count, out var repeat) && grid.x == repeat.x && grid.y == repeat.y &&
            OpeningSpawnGeometry.IsClear(new PveFixedMotion(grid.x, grid.y, 0, 16), blocked, blocked.Count),
            "fallback is nondeterministic or overlaps existing bodies");
        blocked.Clear();
        for (int y = -80000; y <= 80000; y += 20000)
            for (int x = -80000; x <= 80000; x += 20000)
                blocked.Add(new PveFixedFighter("block-" + blocked.Count, new PveFixedMotion(x, y, 0, 16)));
        Check(!OpeningSpawnGeometry.TryFindGrid(blocked, blocked.Count, out _),
            "fully blocked fallback fabricated a valid position");

        var opponents = new[]
        {
            new PveFixedFighter("a", new PveFixedMotion(0, 0, 0, 16)),
            new PveFixedFighter("b", new PveFixedMotion(19000, 19000, 64 * 256, 16)),
            new PveFixedFighter("c", new PveFixedMotion(-19000, -19000, 173 * 256, 16))
        };
        var random = new Random(4711);
        for (int i = 0; i < 10000; i++)
        {
            int x = random.Next(-120000, 120001), y = random.Next(-120000, 120001);
            byte direction = (byte)random.Next(256); int count = random.Next(opponents.Length + 1);
            bool expected = OpeningSpawnGeometry.IsClear(new PveFixedMotion(x, y, direction * 256, DailyMatch.CaptureStartingLength), opponents, count);
            Check(OpeningSpawnGeometry.IsClearAt(x, y, direction, opponents, count) == expected,
                "allocation-free placement differs from constructed motion");
        }
    }
}
