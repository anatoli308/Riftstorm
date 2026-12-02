using System.Collections.Generic;
using Riftstorm.Game.Combat;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Server-seitiges Verzeichnis der gespawnten NPCs. Damit laesst sich eine Einheit
    /// einmalig aus allen Threat-Tabellen entfernen (Stealth), ohne dass NPCs pro Frame
    /// nach ihr suchen; ausserdem finden NPCs darueber Verbuendete (Friendly-Spells,
    /// Hilferuf) und Heilungen die NPCs, die sie betreffen.
    /// </summary>
    public static class NpcThreatDirectory
    {
        private static readonly HashSet<NpcController> s_Npcs = new();

        /// <summary>Anzahl registrierter NPCs.</summary>
        public static int Count => s_Npcs.Count;

        /// <summary>Nimmt einen auf dem Server gespawnten NPC auf.</summary>
        public static void Register(NpcController npc)
        {
            if (npc != null)
            {
                s_Npcs.Add(npc);
            }
        }

        /// <summary>Entfernt einen NPC beim Despawn.</summary>
        public static void Unregister(NpcController npc)
        {
            s_Npcs.Remove(npc);
        }

        /// <summary>
        /// Laesst jeden NPC die Einheit <paramref name="unitId"/> als Ziel und aus seiner
        /// Threat-Tabelle fallen.
        /// </summary>
        /// <param name="unitId"><c>NetworkObjectId</c> der Einheit.</param>
        public static void DropThreat(ulong unitId)
        {
            foreach (NpcController npc in s_Npcs)
            {
                npc.ServerDropThreat(unitId);
            }
        }

        /// <summary>
        /// Sammelt die lebenden NPCs der Fraktion <paramref name="factionId"/> als Kandidaten
        /// fuer Friendly-Spells. Ein Durchlauf ueber alle NPCs; nur aufrufen, wenn ein Slot zuendet.
        /// </summary>
        /// <param name="factionId">Fraktion des Casters.</param>
        /// <param name="destination">Wird geleert und mit den Kandidaten gefuellt.</param>
        public static void CollectLivingOfFaction(int factionId, List<ICombatUnit> destination)
        {
            destination.Clear();
            foreach (NpcController npc in s_Npcs)
            {
                ICombatUnit unit = npc.Stats;
                if (unit != null && !unit.IsDead && unit.FactionId == factionId)
                {
                    destination.Add(unit);
                }
            }
        }

        /// <summary>
        /// Ruft die untaetigen Verbuendeten von <paramref name="caller"/> gegen
        /// <paramref name="attacker"/> zu Hilfe. Ein Durchlauf ueber alle NPCs beim Kampfeintritt.
        /// </summary>
        /// <param name="caller">NPC, der gerade in den Kampf eingetreten ist.</param>
        /// <param name="attacker">Einheit, gegen die die Helfer kaempfen sollen.</param>
        public static void CallForHelp(NpcController caller, UnitStats attacker)
        {
            foreach (NpcController npc in s_Npcs)
            {
                if (npc != caller)
                {
                    npc.ServerAnswerCallForHelp(caller, attacker);
                }
            }
        }

        /// <summary>
        /// Meldet eine Heilung an alle NPCs; wer gegen die geheilte Einheit kaempft, bekommt
        /// Threat auf den Heiler (<see cref="NpcThreatRules.HealAddsThreat"/>).
        /// </summary>
        /// <param name="healedId"><c>NetworkObjectId</c> der geheilten Einheit.</param>
        /// <param name="healerId"><c>NetworkObjectId</c> des Heilers.</param>
        /// <param name="healerIsNpc">True, wenn ein NPC geheilt hat.</param>
        /// <param name="threat">Threat aus <see cref="NpcThreatRules.HealThreat"/>.</param>
        /// <returns><c>true</c>, wenn mindestens ein NPC Threat auf den Heiler bekommen hat.</returns>
        public static bool AddHealThreat(ulong healedId, ulong healerId, bool healerIsNpc, int threat)
        {
            bool any = false;
            foreach (NpcController npc in s_Npcs)
            {
                any |= npc.ServerAddHealThreat(healedId, healerId, healerIsNpc, threat);
            }
            return any;
        }

        // Ohne Domain-Reload ueberleben statische Eintraege sonst den Play-Mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDirectory()
        {
            s_Npcs.Clear();
        }
    }
}
