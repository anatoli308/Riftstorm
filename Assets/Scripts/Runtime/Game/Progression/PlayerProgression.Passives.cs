using Riftstorm.Game.Spells;

namespace Riftstorm.Game.Progression
{
    public sealed partial class PlayerProgression
    {
        /// <summary>
        /// Server: keeps the aura of every known passive ability on the character (spawn, level-up).
        /// The auras survive death (<see cref="AuraDeathRules"/>), so a respawn needs no call.
        /// </summary>
        private void ServerSyncPassives()
        {
            if (IsServer && m_Progress != null)
            {
                PassiveAbilities.Sync(m_Stats, m_Progress.SpellRanks);
            }
        }

        /// <summary>Server: applies the aura of <paramref name="spellEntry"/> at its current rank when it is a passive ability.</summary>
        private void ServerApplyPassive(int spellEntry)
        {
            if (!IsServer)
            {
                return;
            }
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            if (spell != null && spell.IsPassive)
            {
                PassiveAbilities.Apply(m_Stats, spell);
            }
        }
    }
}
