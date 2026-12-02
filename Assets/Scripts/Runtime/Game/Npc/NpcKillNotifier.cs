using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Server-seitige Meldestelle fuer NPC-Tode. <see cref="NpcController"/> meldet jeden
    /// Tod genau einmal, bevor seine Threat-Tabelle geleert wird; Systeme wie Erfahrung
    /// und Loot abonnieren <see cref="Killed"/> und melden sich symmetrisch wieder ab.
    /// </summary>
    public static class NpcKillNotifier
    {
        /// <summary>Feuert auf dem Server fuer jeden NPC-Tod.</summary>
        public static event Action<NpcKill> Killed;

        /// <summary>True, wenn mindestens ein Abonnent registriert ist.</summary>
        public static bool HasSubscribers => Killed != null;

        /// <summary>Meldet einen NPC-Tod an alle Abonnenten.</summary>
        /// <param name="kill">Daten des Todes.</param>
        public static void Raise(in NpcKill kill)
        {
            try
            {
                Killed?.Invoke(kill);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        /// <summary>
        /// Nimmt <paramref name="unit"/> in die Beteiligten auf, wenn es ein Spieler ist,
        /// der noch nicht gelistet ist.
        /// </summary>
        /// <param name="participants">Bisher gesammelte Beteiligte.</param>
        /// <param name="unit">Kandidat; <c>null</c> und NPCs werden uebergangen.</param>
        public static void AddPlayerParticipant(List<ICombatUnit> participants, ICombatUnit unit)
        {
            if (unit == null || !unit.IsPlayer || participants.Contains(unit))
            {
                return;
            }
            participants.Add(unit);
        }

        // Ohne Domain-Reload ueberleben statische Abonnenten sonst den Play-Mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSubscribers()
        {
            Killed = null;
        }
    }
}
