using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Einzige Stelle, die beantwortet, wie stark der Rang eine Eigenschaft eines Spells aendert:
    /// der eigene <c>rank_*</c>-Schritt des Spells (<see cref="SpellRankSteps"/>), sonst bei Spells
    /// mit Raengen (<c>can_level_up</c>) der Standard aus <see cref="RankScalingRules"/>. Server,
    /// Cooldown-Anzeige und Tooltip lesen dieselbe Regel (<see cref="SpellTimings"/>, <see cref="SpellUtils"/>).
    /// </summary>
    public static class SpellRankScaling
    {
        /// <summary>
        /// Faktor von <paramref name="property"/> fuer <paramref name="spell"/> auf <paramref name="rank"/>
        /// (<see cref="RankScaling.Factor"/>); 1 auf Rang 1 und fuer Spells ohne Schritt.
        /// </summary>
        public static float Factor(SpellTemplate spell, RankProperty property, int rank)
        {
            return TryGetPercent(spell, property, rank, out float percent)
                ? RankScaling.Factor(percent, rank, ProgressionRules.Current.RankScaling.MinFactor)
                : 1f;
        }

        /// <summary>
        /// <paramref name="value"/> (Mana, Millisekunden) auf <paramref name="rank"/>, gerundet
        /// (<see cref="RankScaling.Scale"/>): 0 bleibt 0, ein positiver Wert bleibt mindestens 1.
        /// </summary>
        public static int Scale(SpellTemplate spell, RankProperty property, int rank, int value)
        {
            return TryGetPercent(spell, property, rank, out float percent)
                ? RankScaling.Scale(value, percent, rank, ProgressionRules.Current.RankScaling.MinFactor)
                : value;
        }

        /// <summary>Zusaetzliche Ziele von <paramref name="spell"/> auf <paramref name="rank"/> (<see cref="RankScaling.AdditionalTargets"/>).</summary>
        public static int AdditionalTargets(SpellTemplate spell, int rank)
        {
            if (spell == null || rank <= RankScaling.FirstRank)
            {
                return 0;
            }
            if (!spell.RankSteps.TryGetMaxTargets(out float targetsPerRank))
            {
                if (!spell.IsLevelUpAble)
                {
                    return 0;
                }
                targetsPerRank = ProgressionRules.Current.RankScaling.MaxTargetsPerRank;
            }
            return RankScaling.AdditionalTargets(targetsPerRank, rank);
        }

        private static bool TryGetPercent(SpellTemplate spell, RankProperty property, int rank, out float percent)
        {
            percent = 0f;
            if (spell == null || rank <= RankScaling.FirstRank)
            {
                return false;
            }
            if (spell.RankSteps.TryGetPercent(property, out percent))
            {
                return true;
            }
            if (!spell.IsLevelUpAble)
            {
                return false;
            }
            percent = ProgressionRules.Current.RankScaling.PercentPerRank(property);
            return true;
        }
    }
}
