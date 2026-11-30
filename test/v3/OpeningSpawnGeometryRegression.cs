using System;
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
        Check(!OpeningSpawnGeometry.IsClear(new PveFixedMotion(PveFixedMotion.Edge - 999, 0, 0, 16), placed, 0),
            "head outside the allowed edge margin");
        Check(!OpeningSpawnGeometry.IsClear(new PveFixedMotion(-PveFixedMotion.Edge + 1000, 0, 0, 16), placed, 0),
            "tail outside the allowed edge margin");
        Check(OpeningSpawnGeometry.IsClear(new PveFixedMotion(0, 0, 0, 16), placed, 0),
            "unplaced fighters must not be considered");
        bool invalid = false;
        try { OpeningSpawnGeometry.IsClear(placed[0].motion, placed, 2); } catch (ArgumentOutOfRangeException) { invalid = true; }
        Check(invalid, "invalid placed count accepted");
    }
}
