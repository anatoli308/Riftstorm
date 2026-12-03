using Riftstorm.Game.Npc;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        private CombatStateTimer m_CombatTimer;

        /// <summary>
        /// Server: ein Spieler ist im Kampf, solange seine letzte Kampfhandlung
        /// (Angriff ausgeteilt/erhalten, Threat auf einem NPC) hoechstens
        /// <see cref="CombatStateTimer.CombatDurationSeconds"/> zurueckliegt; ein NPC,
        /// solange seine AI im Combat-State ist. Clients kennen nur den Zustand ihres
        /// eigenen Spielers, fuer alle anderen Einheiten ist der Wert dort <c>false</c>.
        /// </summary>
        public bool IsInCombat
        {
            get
            {
                if (!IsServer)
                {
                    return m_OwnerInCombat.Value;
                }
                if (m_NpcController != null)
                {
                    return m_NpcController.State == NpcAIState.Combat;
                }
                return m_CombatTimer.IsActive(Time.time);
            }
        }

        /// <summary>
        /// Server-only: haelt einen lebenden Spieler fuer die volle Kampfdauer im Kampf.
        /// Fuer NPCs wirkungslos, deren Zustand folgt der AI.
        /// </summary>
        public void ServerMarkInCombat()
        {
            if (!IsServer || !IsSpawned || m_NpcController != null || IsDead)
            {
                return;
            }
            m_CombatTimer.Touch(Time.time);
            ServerPublishCombatState(true);
        }

        /// <summary>Server-only: setzt diese Einheit und ihren Angreifer in den Kampf.</summary>
        /// <param name="attacker">Angreifer oder <c>null</c> (Umgebung, Selbstschaden).</param>
        private void ServerMarkCombatWith(UnitStats attacker)
        {
            if (attacker == null || attacker == this)
            {
                return;
            }
            ServerMarkInCombat();
            attacker.ServerMarkInCombat();
            ServerNotePvpHarmBy(attacker);
        }

        /// <summary>Server-only: beendet den Kampf-Zustand sofort (Tod).</summary>
        private void ServerLeaveCombat()
        {
            m_CombatTimer.Reset();
            ServerPublishCombatState(false);
        }

        /// <summary>
        /// Server-only: eine wirksame Heilung macht NPCs, die gegen diese Einheit kaempfen, auf
        /// den Heiler aufmerksam (<see cref="NpcThreatRules"/>) und setzt ihn in den Kampf.
        /// </summary>
        /// <param name="healer">Heilende Einheit oder <c>null</c> (Heilung ohne Quelle).</param>
        /// <param name="effectiveHeal">Tatsaechlich wiederhergestelltes Leben.</param>
        private void ServerRaiseHealThreat(UnitStats healer, int effectiveHeal)
        {
            if (healer == null || !IsSpawned || !healer.IsSpawned)
            {
                return;
            }
            int threat = NpcThreatRules.HealThreat(effectiveHeal);
            bool healerIsNpc = healer.m_NpcController != null;
            if (threat > 0 && NpcThreatDirectory.AddHealThreat(NetworkObjectId, healer.NetworkObjectId, healerIsNpc, threat))
            {
                healer.ServerMarkInCombat();
            }
        }

        /// <summary>Server-Tick: meldet dem Owner das Ablaufen des Kampf-Fensters.</summary>
        private void ServerTickCombatState()
        {
            if (m_NpcController != null)
            {
                return;
            }
            ServerPublishCombatState(m_CombatTimer.IsActive(Time.time));
        }

        private void ServerPublishCombatState(bool inCombat)
        {
            if (m_OwnerInCombat.Value != inCombat)
            {
                m_OwnerInCombat.Value = inCombat;
            }
        }
    }
}
