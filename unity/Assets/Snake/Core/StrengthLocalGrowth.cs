using System;

namespace SnakeClub.Core
{
    // A device-only preview candidate. Never treat this as account XP, a
    // server reward, a ranking value, or proof that the player used a device.
    public static class StrengthLocalGrowth
    {
        public const int MaxLevel = 41, ExperiencePerLevel = 50, MaxExperience = (MaxLevel - 1) * ExperiencePerLevel;
        public static int ClampExperience(int experience) => Math.Max(0, Math.Min(MaxExperience, experience));
        public static int Level(int experience) => 1 + ClampExperience(experience) / ExperiencePerLevel;
        public static bool ValidLevel(int level) => level >= 1 && level <= MaxLevel;
        public static int BasePower(int level)
        {
            if (!ValidLevel(level)) throw new ArgumentOutOfRangeException(nameof(level));
            return 120 + (level - 1) / 4;
        }
        public static int Hardness(int level)
        {
            if (!ValidLevel(level)) throw new ArgumentOutOfRangeException(nameof(level));
            return 80 + level - 1;
        }
        // Calculated from an actually finished isolated match. Control count
        // is only a basic abandoned-game check, not anti-cheat verification.
        public static int EarnedExperience(bool finished, int controlActions, int ticks, int eaten, int kills)
        {
            if (!finished || controlActions <= 0 || ticks <= 0) return 0;
            return 5 + Math.Min(20, Math.Max(0, eaten)) + Math.Min(5, Math.Min(3, Math.Max(0, kills)) * 2) +
                Math.Min(10, ticks / 180);
        }
        public static int AddExperience(int current, int earned)
            => Math.Min(MaxExperience, ClampExperience(current) + Math.Max(0, Math.Min(40, earned)));
    }
}
