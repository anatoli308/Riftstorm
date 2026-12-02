using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Sprites;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using Riftstorm.Management.SoundManagement;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    public sealed partial class NpcController
    {
        /// <summary>
        /// Server-Hook: speist den <see cref="ThreatManager"/> mit jedem auf
        /// uns angewendeten Schaden und löst bei Neutral/Friendly-NPCs die
        /// Retaliation aus (Idle → Combat). Source-Pendant: NpcAI::onDamaged
        /// + ThreatManager::addThreat.
        /// </summary>
        private void HandleServerDamaged(UnitStats attacker, int damage, HitResult result)
        {
            if (attacker == null || damage <= 0 || attacker == m_Stats)
            {
                return;
            }
            // Ein evadierender NPC laeuft unbeirrt nach Hause; Schaden zieht ihn nicht zurueck.
            if (!NpcThreatRules.AcceptsThreat(m_State))
            {
                return;
            }
            m_Threat.AddThreat(attacker.NetworkObjectId, damage);
            MirrorThreatToSource(attacker.NetworkObjectId);

            // Retaliation: Neutral/Friendly wechseln aus Idle in Combat,
            // sobald sie zum ersten Mal Schaden bekommen. Hostile-NPCs sind
            // entweder schon in Combat (durch Aggro-Scan) oder folgen hier
            // ebenfalls dem Wechsel — letzteres ist günstig für Pull-aus-
            // Aggro-Range-Szenarien (z. B. Bogenschuss von ausserhalb).
            if (m_State == NpcAIState.Idle && !m_ServerDead)
            {
                EnterCombat(attacker, calledByAlly: false);
            }
        }

        // -------------------------------------------------------------------
        // Death
        // -------------------------------------------------------------------

        private NpcTemplate m_Template;

        /// <summary>
        /// Template aus <see cref="BindTemplate"/> (Entry, Elite/Boss, Loot-Felder);
        /// <c>null</c> fuer NPCs ohne FLARE-Template.
        /// </summary>
        public NpcTemplate Template => m_Template;

        /// <summary>Gerolltes Level dieses NPCs (aus <see cref="UnitStats.Level"/>).</summary>
        public int Level => m_Stats != null ? m_Stats.Level : 0;

        private void HandleServerDied(UnitStats killer)
        {
            m_ServerDead = true;
            m_CurrentTarget = null;
            ServerRaiseKill(killer);
            ClearThreatAndNotify();
            ResetSpellRuntimeTimers();
            m_State = NpcAIState.Dead;
            m_Respawn.Start(Time.time, m_Spawn.RespawnSeconds);
            PlayDieClientRpc();
        }

        /// <summary>
        /// Meldet den Tod an <see cref="NpcKillNotifier"/>, solange die Threat-Tabelle
        /// die beteiligten Spieler noch kennt.
        /// </summary>
        /// <param name="killer">Einheit mit dem toedlichen Treffer oder <c>null</c>.</param>
        private void ServerRaiseKill(UnitStats killer)
        {
            if (!NpcKillNotifier.HasSubscribers)
            {
                return;
            }

            m_Threat.CopyUnitIds(m_ThreatUnitIdsBuffer);
            List<ICombatUnit> participants = new(m_ThreatUnitIdsBuffer.Count + 1);
            for (int i = 0; i < m_ThreatUnitIdsBuffer.Count; i++)
            {
                if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(m_ThreatUnitIdsBuffer[i], out NetworkObject source)
                    && source != null
                    && source.TryGetComponent(out UnitStats unit))
                {
                    NpcKillNotifier.AddPlayerParticipant(participants, unit);
                }
            }
            m_ThreatUnitIdsBuffer.Clear();
            NpcKillNotifier.AddPlayerParticipant(participants, killer);

            NpcKillNotifier.Raise(new NpcKill(this, killer, participants));
        }

        /// <summary>
        /// Server-only: hebt den Dead-State eines NPCs an seiner aktuellen Position auf.
        /// Wird von spellbasierten Wiederbelebungen und vom Respawn (<see cref="ServerRespawn"/>,
        /// der den NPC vorher nach Hause setzt) genutzt.
        /// </summary>
        public void ServerHandleExternalRevive()
        {
            if (!IsServer)
            {
                return;
            }

            m_ServerDead = false;
            m_CurrentTarget = null;
            ClearThreatAndNotify();
            ResetSpellRuntimeTimers();
            m_Respawn.Cancel();
            m_Wander.Stagger(Time.time);
            m_State = NpcAIState.Idle;
            m_ServerPosition.Value = transform.position;
            m_ServerMoving.Value = false;
            m_ImpulseSecondsRemaining = 0f;
            m_ImpulseVelocity = Vector3.zero;
            PlayRespawnClientRpc();
        }

        private void ClearThreatAndNotify()
        {
            if (!IsServer)
            {
                m_Threat.Clear();
                return;
            }

            m_Threat.CopyUnitIds(m_ThreatUnitIdsBuffer);
            m_Threat.Clear();

            for (int i = 0; i < m_ThreatUnitIdsBuffer.Count; i++)
            {
                SendThreatToSource(m_ThreatUnitIdsBuffer[i], 0);
            }

            m_ThreatUnitIdsBuffer.Clear();
        }

        /// <summary>
        /// Server-only: vergisst die Einheit <paramref name="unitId"/> (Stealth). Entfernt ihren
        /// Threat, bricht einen Cast auf sie ab und gibt sie als Ziel frei; ohne weiteren
        /// Threat evadiert <see cref="UpdateCombat"/> nach Hause.
        /// </summary>
        /// <param name="unitId"><c>NetworkObjectId</c> der Einheit.</param>
        internal void ServerDropThreat(ulong unitId)
        {
            if (!IsServer)
            {
                return;
            }
            if (m_Threat.RemoveThreat(unitId))
            {
                SendThreatToSource(unitId, 0);
            }
            if (m_CastInProgress && m_CastTarget != null && m_CastTarget.NetworkObjectId == unitId)
            {
                CancelActiveCast();
            }
            if (m_CurrentTarget != null && m_CurrentTarget.NetworkObjectId == unitId)
            {
                m_CurrentTarget = null;
            }
        }

        private void MirrorThreatToSource(ulong sourceGuid)
        {
            SendThreatToSource(sourceGuid, m_Threat.GetThreat(sourceGuid));
        }

        private void SendThreatToSource(ulong sourceGuid, int threatValue)
        {
            if (!IsServer || sourceGuid == 0UL || NetworkManager == null || NetworkManager.SpawnManager == null)
            {
                return;
            }

            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(sourceGuid, out NetworkObject sourceObject)
                || sourceObject == null)
            {
                return;
            }
            if (!sourceObject.IsPlayerObject)
            {
                return;
            }

            m_TargetClientIds[0] = sourceObject.OwnerClientId;
            ClientRpcParams clientRpcParams = new()
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = m_TargetClientIds,
                },
            };
            SyncLocalThreatClientRpc(threatValue, clientRpcParams);
        }

        // -------------------------------------------------------------------
        // Externe Bewegung (Teleport / Impulse) &#8212; vom SpellExecutor genutzt
        // -------------------------------------------------------------------

        /// <summary>
        /// Server-only: harte Reposition der NPC-Unit. Synchronisiert ueber
        /// <see cref="m_ServerPosition"/>. Bricht zusaetzlich einen laufenden
        /// Impulse ab, weil ein Teleport semantisch dominanter ist (z. B.
        /// Blink-to-Caster ueberschreibt einen vorherigen KnockBack).
        /// </summary>
        public void ServerTeleportTo(Vector3 position)
        {
            if (!IsServer)
            {
                return;
            }
            transform.position = position;
            m_ServerPosition.Value = position;
            m_ImpulseSecondsRemaining = 0f;
            m_ImpulseVelocity = Vector3.zero;
        }

        /// <summary>
        /// Server-only: forcierte Bewegung ueber <paramref name="durationSec"/>
        /// Sekunden mit <c>direction.normalized * meters / durationSec</c> m/s.
        /// Waehrend der Dauer pausiert die AI-Bewegung in <see cref="TickServer"/>;
        /// Combat-Logik (Threat, Spell-Cooldowns) laeuft weiter und greift wieder,
        /// sobald die Dauer abgelaufen ist.
        /// </summary>
        public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec)
        {
            if (!IsServer)
            {
                return;
            }
            if (durationSec <= 0f || meters == 0f)
            {
                return;
            }
            Vector3 dir = direction;
            dir.z = 0f;
            float sqr = dir.sqrMagnitude;
            if (sqr < 1e-6f)
            {
                return;
            }
            dir /= Mathf.Sqrt(sqr);
            m_ImpulseVelocity = dir * (meters / durationSec);
            m_ImpulseSecondsRemaining = durationSec;
        }

        /// <summary>
        /// Server-only: registriert einen einmaligen Callback fuer das Ende des
        /// aktuell laufenden Impulses (Impact/Landung). Ohne aktiven Impuls ein
        /// No-Op. Wird vom <see cref="SpellExecutor"/> fuer Impact-getimtes CC
        /// (Charge-Stun) genutzt.
        /// </summary>
        /// <param name="onComplete">Beim Impuls-Ende ausgefuehrte Aktion.</param>
        public void RegisterImpulseCompletion(Action onComplete)
        {
            if (!IsServer || onComplete == null || !IsImpulseActive)
            {
                return;
            }
            m_OnImpulseComplete += onComplete;
        }

    }
}
