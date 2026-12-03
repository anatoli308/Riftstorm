using System;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>Property of an ability that changes by a fixed percentage with every rank above the first.</summary>
    public enum RankProperty
    {
        /// <summary>Mana cost.</summary>
        ManaCost = 0,
        /// <summary>Cooldown.</summary>
        Cooldown = 1,
        /// <summary>Cast time.</summary>
        CastTime = 2,
        /// <summary>Duration of the auras and ground effects.</summary>
        Duration = 3,
        /// <summary>Cast range.</summary>
        Range = 4,
        /// <summary>Effect radius.</summary>
        Radius = 5,
        /// <summary>Inner cooldown of a proc.</summary>
        ProcCooldown = 6,
    }

    /// <summary>
    /// Rule of the rank steps: every rank above the first changes a property by a fixed percentage
    /// of its rank 1 value. Pure; the percentages come from the spell data or from
    /// <see cref="RankScalingRules"/>.
    /// </summary>
    public static class RankScaling
    {
        /// <summary>Rank at which every property has its data value.</summary>
        public const int FirstRank = 1;

        /// <summary>Number of <see cref="RankProperty"/> values.</summary>
        public const int PropertyCount = 7;

        private const double PercentScale = 100d;
        // Absorbs the float error of steps such as 0.1 before rounding down.
        private const double WholeTargetTolerance = 0.0001d;

        /// <summary>
        /// Factor of a property at <paramref name="rank"/>:
        /// <c>max(minFactor, 1 + percentPerRank / 100 x (rank - 1))</c>; exactly 1 at rank 1 and below.
        /// </summary>
        /// <param name="percentPerRank">Percent per rank above the first; negative = less.</param>
        /// <param name="rank">Rank of the ability.</param>
        /// <param name="minFactor">Lowest factor a negative step can reach.</param>
        public static float Factor(float percentPerRank, int rank, float minFactor)
        {
            return (float)ExactFactor(percentPerRank, rank, minFactor);
        }

        /// <summary>
        /// <paramref name="value"/> times the factor of <see cref="Factor"/>, rounded. A value of 0 or
        /// below is returned unchanged (0 = none / permanent) and a positive value stays at least 1.
        /// </summary>
        /// <param name="value">Rank 1 value, e.g. milliseconds or mana.</param>
        /// <param name="percentPerRank">Percent per rank above the first; negative = less.</param>
        /// <param name="rank">Rank of the ability.</param>
        /// <param name="minFactor">Lowest factor a negative step can reach.</param>
        public static int Scale(int value, float percentPerRank, int rank, float minFactor)
        {
            if (value <= 0 || rank <= FirstRank || percentPerRank == 0f)
            {
                return value;
            }
            double scaled = Math.Round(value * ExactFactor(percentPerRank, rank, minFactor), MidpointRounding.AwayFromZero);
            return (int)Math.Clamp(scaled, 1d, int.MaxValue);
        }

        /// <summary>Whole additional targets at <paramref name="rank"/>: <c>targetsPerRank x (rank - 1)</c>, rounded down, never negative.</summary>
        /// <param name="targetsPerRank">Additional targets per rank above the first.</param>
        /// <param name="rank">Rank of the ability.</param>
        public static int AdditionalTargets(float targetsPerRank, int rank)
        {
            if (rank <= FirstRank || targetsPerRank <= 0f)
            {
                return 0;
            }
            return (int)Math.Floor((double)targetsPerRank * (rank - FirstRank) + WholeTargetTolerance);
        }

        private static double ExactFactor(float percentPerRank, int rank, float minFactor)
        {
            if (rank <= FirstRank)
            {
                return 1d;
            }
            return Math.Max(minFactor, 1d + percentPerRank / PercentScale * (rank - FirstRank));
        }
    }
}
