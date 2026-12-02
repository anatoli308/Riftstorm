using System;
using Riftstorm.Game.Spells;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        private Func<int, int> m_SpellRankSource;

        /// <summary>
        /// Owner: Entry des Spells, dessen Cast der Server zuletzt abgelehnt hat (0 = unbekannt).
        /// Gesetzt, bevor <see cref="OwnerCastFailed"/> feuert.
        /// </summary>
        public int LastFailedCastSpellEntry { get; private set; }

        /// <summary>
        /// Legt fest, woher die Spell-Raenge dieses Spielers kommen (Progression). Ohne Quelle hat
        /// jeder Spell <see cref="SpellRankRules.DefaultRank"/>. Server und Owner brauchen dieselbe
        /// Quelle, damit Tooltip und Server-Werte uebereinstimmen.
        /// </summary>
        /// <param name="source">Liefert den Rang zu einem Spell-Entry, oder <c>null</c> fuer den Default.</param>
        public void SetSpellRankSource(Func<int, int> source)
        {
            m_SpellRankSource = source;
        }

        /// <summary>Rang des Spielers in Spell <paramref name="spellEntry"/> (Formel-Token <c>splvl</c>).</summary>
        /// <param name="spellEntry">Entry des Spells.</param>
        public int GetSpellRank(int spellEntry)
        {
            return m_SpellRankSource != null
                ? SpellRankRules.Clamp(m_SpellRankSource(spellEntry))
                : SpellRankRules.DefaultRank;
        }
    }
}
