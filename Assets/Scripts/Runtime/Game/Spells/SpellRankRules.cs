using System;
using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Rang eines Spells (Formel-Token <c>splvl</c>). Ein frisch gelernter Spell hat Rang 1:
    /// Kidney Shot <c>195+(splvl*5)</c> steht im Tooltip als 200 %, Mark Target <c>9+splvl</c> als 10 %.
    /// </summary>
    public static class SpellRankRules
    {
        /// <summary>Rang eines gelernten Spells ohne Steigerung; auch der Rang aller NPC-Spells.</summary>
        public const int DefaultRank = 1;

        /// <summary>
        /// Technische Obergrenze jedes Rangs. Wie hoch ein einzelner Spell steigt, legen sein
        /// <c>max_rank</c> und die Progression fest (<see cref="CharacterProgress.HighestRank"/>).
        /// </summary>
        public const int MaxRank = ProgressionRules.HighestSupportedSpellRank;

        // Rang-Vorrang einer laufenden Ausfuehrung (OverrideRank); ohne Vorrang ist der Caster null.
        private static ICombatUnit s_OverrideCaster;
        private static int s_OverrideSpellEntry;
        private static int s_OverrideRank;

        /// <summary>Begrenzt <paramref name="rank"/> auf <see cref="DefaultRank"/>..<see cref="MaxRank"/>.</summary>
        public static int Clamp(int rank) => Mathf.Clamp(rank, DefaultRank, MaxRank);

        /// <summary>
        /// Rang von <paramref name="caster"/> in Spell <paramref name="spellEntry"/>; ohne Caster
        /// <see cref="DefaultRank"/>. Innerhalb von <see cref="OverrideRank"/> gilt fuer genau diesen
        /// Caster und Spell der dort genannte Rang.
        /// </summary>
        public static int RankOf(ICombatUnit caster, int spellEntry)
        {
            if (s_OverrideSpellEntry == spellEntry && s_OverrideCaster != null && ReferenceEquals(s_OverrideCaster, caster))
            {
                return s_OverrideRank;
            }
            return caster != null ? Clamp(caster.GetSpellRank(spellEntry)) : DefaultRank;
        }

        /// <summary>
        /// Server: laesst <see cref="RankOf"/> fuer <paramref name="caster"/> und <paramref name="spellEntry"/>
        /// den Rang <paramref name="rank"/> (begrenzt auf <see cref="DefaultRank"/>..<see cref="MaxRank"/>) liefern,
        /// bis der Rueckgabewert verworfen wird. Fuer einen Spell, den ein Proc auf dem Rang seiner Aura wirkt;
        /// nur in einem <c>using</c> verwenden, damit der Rang die Ausfuehrung nicht ueberlebt.
        /// </summary>
        /// <param name="caster">Einheit, die den Spell wirkt.</param>
        /// <param name="spellEntry">Entry des gewirkten Spells.</param>
        /// <param name="rank">Rang fuer diese Ausfuehrung.</param>
        public static RankOverrideScope OverrideRank(ICombatUnit caster, int spellEntry, int rank)
        {
            RankOverrideScope previous = new(s_OverrideCaster, s_OverrideSpellEntry, s_OverrideRank);
            s_OverrideCaster = caster;
            s_OverrideSpellEntry = spellEntry;
            s_OverrideRank = Clamp(rank);
            return previous;
        }

        /// <summary>Laufender Rang-Vorrang von <see cref="OverrideRank"/>; <see cref="Dispose"/> stellt den Zustand davor wieder her.</summary>
        public readonly struct RankOverrideScope : IDisposable
        {
            private readonly ICombatUnit m_PreviousCaster;
            private readonly int m_PreviousSpellEntry;
            private readonly int m_PreviousRank;

            internal RankOverrideScope(ICombatUnit previousCaster, int previousSpellEntry, int previousRank)
            {
                m_PreviousCaster = previousCaster;
                m_PreviousSpellEntry = previousSpellEntry;
                m_PreviousRank = previousRank;
            }

            /// <summary>Beendet den Vorrang.</summary>
            public void Dispose()
            {
                s_OverrideCaster = m_PreviousCaster;
                s_OverrideSpellEntry = m_PreviousSpellEntry;
                s_OverrideRank = m_PreviousRank;
            }
        }
    }
}
