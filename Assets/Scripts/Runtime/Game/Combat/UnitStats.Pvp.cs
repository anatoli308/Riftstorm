using Riftstorm.Game.Pvp;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        private PlayerPvp m_Pvp;

        /// <summary>PvP state of a player; <c>null</c> for NPCs.</summary>
        public PlayerPvp Pvp => m_Pvp;

        /// <inheritdoc/>
        bool ICombatUnit.IsPvpFlagged => m_Pvp != null && m_Pvp.IsFlagged;

        /// <inheritdoc/>
        void ICombatUnit.ServerNotePvpAction()
        {
            if (m_Pvp != null)
            {
                m_Pvp.ServerNotePvpAction();
            }
        }

        /// <summary>Called by the <see cref="PlayerPvp"/> on the same object, so that combat code reaches it without a lookup.</summary>
        /// <param name="pvp">PvP component of this player.</param>
        internal void AttachPvp(PlayerPvp pvp)
        {
            m_Pvp = pvp;
        }

        /// <summary>
        /// Server: damage (also avoided, absorbed or periodic) that a player deals to a flagged
        /// player is a PvP action of the attacker.
        /// </summary>
        /// <param name="attacker">Unit that dealt the damage.</param>
        private void ServerNotePvpHarmBy(UnitStats attacker)
        {
            if (m_Pvp != null && attacker.m_Pvp != null && m_Pvp.IsFlagged)
            {
                attacker.m_Pvp.ServerNotePvpAction();
            }
        }
    }
}
