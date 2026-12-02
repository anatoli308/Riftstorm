using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Progression
{
    /// <summary>
    /// Server: hands the experience of every NPC kill to the players that earned it. Listens to
    /// <see cref="NpcKillNotifier.Killed"/> while at least one player is registered.
    /// </summary>
    internal static class KillExperienceService
    {
        private static readonly List<PlayerProgression> s_Players = new();
        private static readonly List<PlayerProgression> s_Recipients = new();

        /// <summary>Registers a spawned player; the first one subscribes to the kill event.</summary>
        /// <param name="player">Progression of the player.</param>
        public static void Register(PlayerProgression player)
        {
            if (s_Players.Contains(player))
            {
                return;
            }
            if (s_Players.Count == 0)
            {
                NpcKillNotifier.Killed += OnNpcKilled;
            }
            s_Players.Add(player);
        }

        /// <summary>Removes a despawned player; the last one unsubscribes from the kill event.</summary>
        /// <param name="player">Progression of the player.</param>
        public static void Unregister(PlayerProgression player)
        {
            if (s_Players.Remove(player) && s_Players.Count == 0)
            {
                NpcKillNotifier.Killed -= OnNpcKilled;
            }
        }

        /// <summary>
        /// Recipients are the participants that are alive and within the share range of the NPC;
        /// without participants the killer alone. Each gets its own share by level difference.
        /// </summary>
        private static void OnNpcKilled(NpcKill kill)
        {
            if (kill.Npc == null)
            {
                return;
            }
            CollectRecipients(kill, ProgressionRules.Current.ShareRangeCells);
            int npcLevel = kill.Npc.Level;
            bool isElite = kill.Npc.IsElite;
            bool isBoss = kill.Npc.IsBoss;
            for (int index = 0; index < s_Recipients.Count; index++)
            {
                s_Recipients[index].ServerAwardKill(npcLevel, isElite, isBoss, s_Recipients.Count);
            }
            s_Recipients.Clear();
        }

        private static void CollectRecipients(NpcKill kill, float shareRangeCells)
        {
            s_Recipients.Clear();
            IReadOnlyList<ICombatUnit> participants = kill.Participants;
            if (participants == null || participants.Count == 0)
            {
                AddRecipient(kill.Killer);
                return;
            }
            Vector3 npcPosition = kill.Npc.transform.position;
            for (int index = 0; index < participants.Count; index++)
            {
                ICombatUnit participant = participants[index];
                if (participant != null
                    && participant.Health > 0
                    && CellMapSpace.CellDistance(participant.Position - npcPosition) <= shareRangeCells)
                {
                    AddRecipient(participant);
                }
            }
        }

        private static void AddRecipient(ICombatUnit unit)
        {
            for (int index = 0; index < s_Players.Count; index++)
            {
                PlayerProgression player = s_Players[index];
                if (ReferenceEquals(player.Stats, unit) && !s_Recipients.Contains(player))
                {
                    s_Recipients.Add(player);
                    return;
                }
            }
        }

        // Ohne Domain-Reload ueberleben statische Listen sonst den Play-Mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            s_Players.Clear();
            s_Recipients.Clear();
        }
    }
}
