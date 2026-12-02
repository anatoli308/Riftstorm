using System.Collections.Generic;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Summen ueber die Modifikator-Effekte einer Aura-Liste. Jeder Effekt zaehlt mit
    /// <c>BaseValue + PerStackValue * (Stacks - 1)</c>; die Ergebnisse sind auf <c>int</c> begrenzt.
    /// </summary>
    public static class AuraModifierSums
    {
        /// <summary>Summe aller Effekte vom Typ <paramref name="auraType"/>.</summary>
        public static int OfType(IReadOnlyList<Aura> auras, AuraType auraType)
        {
            long sum = 0;
            for (int a = 0; a < auras.Count; a++)
            {
                Aura aura = auras[a];
                for (int e = 0; e < aura.Effects.Count; e++)
                {
                    if (aura.Effects[e].AuraType == auraType) { sum += aura.GetEffectValue(e); }
                }
            }
            return Clamp(sum);
        }

        /// <summary>
        /// Summe aller Effekte vom Typ <paramref name="auraType"/>, deren Schul-Maske
        /// (<see cref="AuraEffect.MiscValue"/>) <paramref name="school"/> abdeckt
        /// (<see cref="SpellSchools.MaskCovers"/>). Fuer <see cref="AuraType.ModifyDamageDealtPct"/>
        /// und <see cref="AuraType.ModifyDamageReceivedPct"/>.
        /// </summary>
        public static int OfTypeForSchool(IReadOnlyList<Aura> auras, AuraType auraType, SpellSchool school)
        {
            long sum = 0;
            for (int a = 0; a < auras.Count; a++)
            {
                Aura aura = auras[a];
                for (int e = 0; e < aura.Effects.Count; e++)
                {
                    AuraEffect effect = aura.Effects[e];
                    if (effect.AuraType == auraType && SpellSchools.MaskCovers(effect.MiscValue, school))
                    {
                        sum += aura.GetEffectValue(e);
                    }
                }
            }
            return Clamp(sum);
        }

        /// <summary>
        /// Summe der Stat-Modifikatoren, deren Maske (<see cref="AuraEffect.MiscValue"/>) ein Bit von
        /// <paramref name="statMask"/> (<c>1L &lt;&lt; (StatId - 1)</c>) traegt.
        /// </summary>
        /// <param name="auras">Aktive Auren.</param>
        /// <param name="statMask">Stat-Maske; 0 ergibt 0.</param>
        /// <param name="includeFlat">Zaehlt <see cref="AuraType.ModifyStat"/> (Punkte).</param>
        /// <param name="includePct">Zaehlt <see cref="AuraType.ModifyStatPct"/> (Prozent).</param>
        public static int OfStat(IReadOnlyList<Aura> auras, long statMask, bool includeFlat, bool includePct)
        {
            if (statMask == 0L) { return 0; }
            long sum = 0;
            for (int a = 0; a < auras.Count; a++)
            {
                Aura aura = auras[a];
                for (int e = 0; e < aura.Effects.Count; e++)
                {
                    AuraEffect effect = aura.Effects[e];
                    bool isStatMod = (includeFlat && effect.AuraType == AuraType.ModifyStat)
                        || (includePct && effect.AuraType == AuraType.ModifyStatPct);
                    if (isStatMod && (effect.MiscValue & statMask) != 0)
                    {
                        sum += aura.GetEffectValue(e);
                    }
                }
            }
            return Clamp(sum);
        }

        private static int Clamp(long sum)
        {
            if (sum > int.MaxValue) { return int.MaxValue; }
            if (sum < int.MinValue) { return int.MinValue; }
            return (int)sum;
        }
    }
}
