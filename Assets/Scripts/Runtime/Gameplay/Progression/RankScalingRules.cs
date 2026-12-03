using Riftstorm.Core.Configuration;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>
    /// Rank steps of abilities that carry no own <c>rank_*</c> key: group <c>rank_scaling</c> of
    /// <c>StreamingAssets/progression/rules.json</c>. Immutable; the defaults are the shipped values.
    /// </summary>
    public sealed class RankScalingRules
    {
        private const string Group = "rank_scaling";
        private const float LowestPercentPerRank = -100f;
        private const float HighestPercentPerRank = 1000f;
        private const float HighestTargetsPerRank = 100f;
        private const float HighestMinFactor = 1f;

        private readonly float[] m_PercentPerRank = new float[RankScaling.PropertyCount];

        internal RankScalingRules(TuningJson source)
        {
            ReadPercent(source, RankProperty.ManaCost, "mana_pct", 5f);
            ReadPercent(source, RankProperty.Cooldown, "cooldown_pct", -2f);
            ReadPercent(source, RankProperty.CastTime, "cast_time_pct", -2f);
            ReadPercent(source, RankProperty.Duration, "duration_pct", 0f);
            ReadPercent(source, RankProperty.Range, "range_pct", 0f);
            ReadPercent(source, RankProperty.Radius, "radius_pct", 0f);
            ReadPercent(source, RankProperty.ProcCooldown, "proc_cooldown_pct", 0f);
            MaxTargetsPerRank = source.Float(Group, "max_targets", 0f, 0f, HighestTargetsPerRank);
            MinFactor = source.PositiveFloat(Group, "min_factor", 0.25f, HighestMinFactor);
        }

        /// <summary>Additional targets per rank above the first.</summary>
        public float MaxTargetsPerRank { get; }

        /// <summary>Lowest factor a negative step can reach.</summary>
        public float MinFactor { get; }

        /// <summary>Percent per rank above the first for <paramref name="property"/>; negative = less.</summary>
        /// <param name="property">Property of the ability.</param>
        public float PercentPerRank(RankProperty property)
        {
            int index = (int)property;
            return (uint)index < (uint)m_PercentPerRank.Length ? m_PercentPerRank[index] : 0f;
        }

        private void ReadPercent(TuningJson source, RankProperty property, string key, float fallback)
        {
            m_PercentPerRank[(int)property] = source.Float(Group, key, fallback, LowestPercentPerRank, HighestPercentPerRank);
        }
    }
}
