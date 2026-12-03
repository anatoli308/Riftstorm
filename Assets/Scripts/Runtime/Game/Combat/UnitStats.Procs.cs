using Riftstorm.Game.Spells;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        /// <inheritdoc/>
        void ICombatUnit.ServerShowTriggeredSpell(SpellTemplate spell, ICombatUnit target)
        {
            if (!IsServer || !IsSpawned || spell == null)
            {
                return;
            }
            UnitStats targetStats = target as UnitStats;
            if (m_PlayerCombat != null)
            {
                m_PlayerCombat.ServerShowTriggeredSpell(spell.Entry, targetStats);
                return;
            }
            if (m_NpcController != null)
            {
                m_NpcController.ServerShowTriggeredSpell(spell, targetStats);
            }
        }
    }
}
