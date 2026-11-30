using System;
using System.Collections.Generic;

namespace SnakeClub.Core
{
    // Initial placement only. Segment centers are kept far enough apart that
    // the lines between adjacent, 900-unit-spaced centers also have clearance.
    public static class OpeningSpawnGeometry
    {
        public const int CenterClearance = 2200, EdgeMargin = 1000;

        // Matches the initial points constructed by PveFixedMotion, without
        // allocating a temporary motion and its body list for each attempt.
        internal static bool IsClearAt(int x, int y, byte heading, IReadOnlyList<PveFixedFighter> placed, int count)
        {
            if (placed == null) throw new ArgumentNullException(nameof(placed));
            if (count < 0 || count > placed.Count) throw new ArgumentOutOfRangeException(nameof(count));
            x = Math.Max(-PveFixedMotion.Edge, Math.Min(PveFixedMotion.Edge, x));
            y = Math.Max(-PveFixedMotion.Edge, Math.Min(PveFixedMotion.Edge, y));
            int vx = PveFixedMotion.DirectionX(heading), vy = PveFixedMotion.DirectionY(heading);
            for (int part = 0; part < DailyMatch.CaptureStartingLength; part++)
            {
                int px = x - (int)((long)vx * part * PveFixedMotion.Spacing / 10000);
                int py = y - (int)((long)vy * part * PveFixedMotion.Spacing / 10000);
                if (Math.Abs((long)px) > PveFixedMotion.Edge - EdgeMargin || Math.Abs((long)py) > PveFixedMotion.Edge - EdgeMargin) return false;
                for (int i = 0; i < count; i++)
                {
                    if (placed[i] == null) throw new ArgumentException("Placed fighters must be contiguous", nameof(placed));
                    var segments = placed[i].motion.Segments;
                    for (int j = 0; j < segments.Count; j++)
                    {
                        var other = segments[j];
                        long dx = (long)px - other.x, dy = (long)py - other.y;
                        if (dx * dx + dy * dy < (long)CenterClearance * CenterClearance) return false;
                    }
                }
            }
            return true;
        }

        public static bool IsClear(PveFixedMotion candidate, IReadOnlyList<PveFixedFighter> placed, int count)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            if (placed == null) throw new ArgumentNullException(nameof(placed));
            if (count < 0 || count > placed.Count) throw new ArgumentOutOfRangeException(nameof(count));
            foreach (var point in candidate.Segments)
            {
                if (Math.Abs((long)point.x) > PveFixedMotion.Edge - EdgeMargin ||
                    Math.Abs((long)point.y) > PveFixedMotion.Edge - EdgeMargin) return false;
                for (int i = 0; i < count; i++)
                {
                    if (placed[i] == null) throw new ArgumentException("Placed fighters must be contiguous", nameof(placed));
                    foreach (var other in placed[i].motion.Segments)
                    {
                        long dx = (long)point.x - other.x, dy = (long)point.y - other.y;
                        if (dx * dx + dy * dy < (long)CenterClearance * CenterClearance) return false;
                    }
                }
            }
            return true;
        }

        // Fixed search order keeps the fallback deterministic across replays.
        internal static bool TryFindGrid(IReadOnlyList<PveFixedFighter> placed, int count, out CapturePoint head)
        {
            for (int y = -80000; y <= 80000; y += 20000)
                for (int x = -80000; x <= 80000; x += 20000)
                {
                    if (IsClearAt(x, y, 0, placed, count)) { head = new CapturePoint(x, y); return true; }
                }
            head = default;
            return false;
        }
    }
}
