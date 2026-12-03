using System.Collections.Generic;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Progression
{
    public sealed partial class PlayerProgression
    {
        private static readonly List<int> s_PreviousSpells = new();

        /// <summary>Server: writes level, experience, points and known abilities into <paramref name="snapshot"/>.</summary>
        /// <param name="snapshot">Snapshot to fill.</param>
        public void ServerCaptureProgress(CharacterSnapshot snapshot)
        {
            if (IsServer && m_Progress != null)
            {
                SnapshotProgress.Capture(m_Progress, snapshot);
            }
        }

        /// <summary>
        /// Server: replaces the progress by the saved one (<see cref="SnapshotProgress.Restore"/>),
        /// replicates it, recomputes the base values and brings the passive auras in line with the
        /// known abilities. Health and mana are not refilled.
        /// </summary>
        /// <param name="snapshot">Saved character.</param>
        /// <param name="warnings">Receives one message per repaired entry; may be <c>null</c>.</param>
        public void ServerRestoreProgress(CharacterSnapshot snapshot, ICollection<string> warnings)
        {
            if (!IsServer || m_Progress == null)
            {
                return;
            }
            s_PreviousSpells.Clear();
            s_PreviousSpells.AddRange(m_Progress.SpellRanks.Keys);
            SnapshotProgress.Restore(snapshot, m_Progress, ProgressionRules.Current.AlwaysKnownSpells, ServerHighestRankOf, warnings);
            ServerRemoveForgottenPassives(s_PreviousSpells);
            s_PreviousSpells.Clear();
            ServerPublishAllSpells();
            ServerPublish();
            ServerSyncPassives();
        }

        private int ServerHighestRankOf(int spellEntry)
        {
            return SpellCatalogLoader.GetTemplateOrNull(spellEntry) != null ? GetMaxSpellRank(spellEntry) : 0;
        }

        private void ServerRemoveForgottenPassives(List<int> previousSpells)
        {
            for (int index = 0; index < previousSpells.Count; index++)
            {
                int spellEntry = previousSpells[index];
                SpellTemplate spell = m_Progress.IsSpellKnown(spellEntry) ? null : SpellCatalogLoader.GetTemplateOrNull(spellEntry);
                if (spell != null && spell.IsPassive)
                {
                    PassiveAbilities.Remove(m_Stats, spellEntry);
                }
            }
        }
    }
}
