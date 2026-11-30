using System;
using System.Collections.Generic;

namespace SnakeClub.Core
{
    // Initial placement only. Segment centers are kept far enough apart that
    // the lines between adjacent, 900-unit-spaced centers also have clearance.
    public static class OpeningSpawnGeometry
    {
        public const int CenterClearance = 2200, EdgeMargin = 1000;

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
    }
}
