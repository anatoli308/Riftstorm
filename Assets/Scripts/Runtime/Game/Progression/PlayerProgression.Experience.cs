using Riftstorm.Gameplay.Progression;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Progression
{
    public sealed partial class PlayerProgression
    {
        private static readonly Color s_ExperienceTextColor = new(0.78f, 0.6f, 1f, 1f);
        private static readonly Color s_LevelUpTextColor = new(0.4f, 0.9f, 1f, 1f);

        /// <summary>
        /// Server: adds experience, levels up as often as it suffices (points, new base values,
        /// full health and mana) and tells the owner and the bystanders. Nothing at the highest level.
        /// </summary>
        /// <param name="amount">Experience to add; values below 1 are ignored.</param>
        public void ServerAddExperience(int amount)
        {
            if (!IsServer || m_Progress == null || amount <= 0 || m_Progress.IsMaxLevel)
            {
                return;
            }
            int levelsGained = m_Progress.AddExperience(amount);
            ServerPublish();
            ExperienceGainedClientRpc(amount, m_OwnerRpcParams);
            if (levelsGained > 0)
            {
                ServerAnnounceLevelUp();
            }
        }

        /// <summary>Server: experience of this player for a killed NPC shared between <paramref name="recipientCount"/> players.</summary>
        internal void ServerAwardKill(int npcLevel, bool isElite, bool isBoss, int recipientCount)
        {
            if (m_Progress == null)
            {
                return;
            }
            int experience = ExperienceRules.KillExperience(
                ProgressionTables.Current, ProgressionRules.Current, npcLevel, isElite, isBoss, m_Progress.Level, recipientCount);
            ServerAddExperience(ExperienceRules.WithBonus(experience, m_Stats != null ? m_Stats.ExperienceBonus : 0));
        }

        private void ServerAnnounceLevelUp()
        {
            ServerSyncPassives();
            ServerRestoreVitals();
            LevelUpClientRpc((byte)m_Progress.Level);
        }

        [ClientRpc]
        private void ExperienceGainedClientRpc(int amount, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner)
            {
                return;
            }
            if (m_FloatingText != null)
            {
                m_FloatingText.ShowLabel($"+{amount} XP", s_ExperienceTextColor);
            }
            ExperienceGained?.Invoke(amount);
        }

        [ClientRpc]
        private void LevelUpClientRpc(byte level)
        {
            if (m_FloatingText != null)
            {
                m_FloatingText.ShowLabel($"Level {level}", s_LevelUpTextColor);
            }
            LeveledUp?.Invoke(level);
        }
    }
}
