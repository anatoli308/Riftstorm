using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Optionale Rang-Schritte eines Spells: <c>rank_mana_pct</c>, <c>rank_cooldown_pct</c>,
    /// <c>rank_cast_time_pct</c>, <c>rank_duration_pct</c>, <c>rank_range_pct</c>,
    /// <c>rank_radius_pct</c>, <c>rank_proc_cooldown_pct</c> (Prozent je Rang ueber dem ersten,
    /// negativ = weniger) und <c>rank_max_targets</c> (zusaetzliche Ziele je Rang). Ein fehlendes
    /// Feld ueberlaesst den Schritt den <see cref="RankScalingRules"/>; ausgewertet in
    /// <see cref="SpellRankScaling"/>.
    /// </summary>
    public sealed class SpellRankSteps
    {
        private const string MaxTargetsKey = "rank_max_targets";

        // Index = RankProperty.
        private static readonly string[] s_PercentKeys =
        {
            "rank_mana_pct",
            "rank_cooldown_pct",
            "rank_cast_time_pct",
            "rank_duration_pct",
            "rank_range_pct",
            "rank_radius_pct",
            "rank_proc_cooldown_pct",
        };

        /// <summary>Schritte eines Spells ohne <c>rank_*</c>-Felder.</summary>
        public static readonly SpellRankSteps None = new();

        private readonly float[] m_PercentPerRank = new float[RankScaling.PropertyCount];
        private readonly bool[] m_HasPercent = new bool[RankScaling.PropertyCount];
        private float m_MaxTargetsPerRank;
        private bool m_HasMaxTargets;

        private SpellRankSteps()
        {
        }

        /// <summary>Eigener Prozent-Schritt des Spells fuer <paramref name="property"/>; <c>false</c> ohne das Feld.</summary>
        public bool TryGetPercent(RankProperty property, out float percentPerRank)
        {
            int index = (int)property;
            if ((uint)index < (uint)m_HasPercent.Length && m_HasPercent[index])
            {
                percentPerRank = m_PercentPerRank[index];
                return true;
            }
            percentPerRank = 0f;
            return false;
        }

        /// <summary>Eigene zusaetzliche Ziele je Rang (<c>rank_max_targets</c>); <c>false</c> ohne das Feld.</summary>
        public bool TryGetMaxTargets(out float targetsPerRank)
        {
            targetsPerRank = m_MaxTargetsPerRank;
            return m_HasMaxTargets;
        }

        /// <summary>Liest die <c>rank_*</c>-Felder von <paramref name="spell"/>; <see cref="None"/>, wenn keines gesetzt ist.</summary>
        internal static SpellRankSteps Read(SpellTemplate spell)
        {
            SpellRankSteps steps = null;
            for (int index = 0; index < s_PercentKeys.Length; index++)
            {
                if (!spell.TryReadExtraFloat(s_PercentKeys[index], out float percent))
                {
                    continue;
                }
                steps ??= new SpellRankSteps();
                steps.m_PercentPerRank[index] = percent;
                steps.m_HasPercent[index] = true;
            }
            if (spell.TryReadExtraFloat(MaxTargetsKey, out float targets))
            {
                steps ??= new SpellRankSteps();
                steps.m_MaxTargetsPerRank = targets;
                steps.m_HasMaxTargets = true;
            }
            return steps ?? None;
        }
    }
}
