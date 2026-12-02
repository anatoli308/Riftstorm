using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Movement;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Anbindung der Spawn-Daten (<see cref="NpcSpawnSettings"/>): Respawn, Umherwandern,
    /// Hilferuf sowie die Leichnam-Anzeige. Die Regeln stehen in <see cref="NpcRespawnTimer"/>,
    /// <see cref="NpcWander"/>, <see cref="NpcThreatRules"/> und <see cref="NpcCorpseView"/>.
    /// </summary>
    public sealed partial class NpcController
    {
        // Naeher als so (Welt-Units) am Ziel gilt ein Wander-Schritt als angekommen.
        private const float k_WanderArrivalDistance = 0.05f;

        // Ein Host zeigt sich seine NPCs nicht ueber das Netz; fuer ihn zaehlt die Naehe seines Spielers.
        private const float k_HostObserveDistance = 30f;

        // Client-Anzeige des Leichnams; lazy, weil ein NPC ohne Tod keine braucht.
        private NpcCorpseView m_Corpse;
        private bool m_ShownDead;

        // Karte des NPCs; Wander-Ziele ausserhalb werden verworfen.
        private WorldMap m_Map;

        /// <summary>Stats dieses NPCs (Server-Verzeichnis, Zielwahl von Friendly-Spells).</summary>
        internal UnitStats Stats => m_Stats;

        // -------------------------------------------------------------------
        // Respawn (Server)
        // -------------------------------------------------------------------

        /// <summary>
        /// Laesst den toten NPC an seiner Home-Position neu erscheinen: ohne Auren, mit vollem
        /// Leben und Mana. Threat, Timer und AI-State setzt <see cref="ServerHandleExternalRevive"/> zurueck.
        /// </summary>
        private void ServerRespawn()
        {
            m_Respawn.Cancel();
            transform.position = m_HomePosition;
            // Auren zuerst: das Leben soll gegen die unmodifizierten Caps aufgefuellt werden.
            ((ICombatUnit)m_Stats).Auras.ClearAll(includePersistent: true);
            m_Stats.ServerRevive(m_Stats.MaxHp, m_Stats.MaxMana);
        }

        // -------------------------------------------------------------------
        // Umherwandern (Server)
        // -------------------------------------------------------------------

        /// <summary>
        /// Idle-Bewegung eines NPCs mit Wander-Distanz: zu einem zufaelligen Punkt um die
        /// Home-Position gehen, pausieren, wiederholen. Ein neuer Weg beginnt nur, solange
        /// jemand den NPC sieht und der Punkt in gerader Linie erreichbar ist.
        /// </summary>
        private void UpdateWander(float now, float dt)
        {
            float wanderCells = m_Spawn.WanderCells;
            if (wanderCells <= 0f || !m_HomeInitialized)
            {
                return;
            }

            float speed = m_Stats.WalkSpeed * m_Stats.MoveSpeedMultiplier;
            if (m_Wander.IsWalking)
            {
                if (!m_Stats.IsImmobilized)
                {
                    MoveTowardsPoint(m_Wander.Destination, dt, speed);
                }
                Vector2 remaining = m_Wander.Destination - transform.position;
                if (remaining.sqrMagnitude <= k_WanderArrivalDistance * k_WanderArrivalDistance || m_Wander.ShouldGiveUp(now))
                {
                    m_Wander.Rest(now);
                }
                return;
            }

            if (!m_Wander.IsStepDue(now))
            {
                return;
            }
            // Ein verworfener Schritt wartet die naechste Pause ab, statt jeden Frame neu zu wuerfeln.
            if (speed <= 0f || !IsObserved())
            {
                m_Wander.Rest(now);
                return;
            }
            Vector3 destination = m_Wander.NextDestination(m_HomePosition, wanderCells);
            if (!IsWanderDestinationFree(destination))
            {
                m_Wander.Rest(now);
                return;
            }
            float travelSeconds = Vector2.Distance(transform.position, destination) / speed;
            m_Wander.Begin(destination, now, travelSeconds);
        }

        /// <summary>True, wenn der Punkt auf der Karte liegt und ohne Hindernis in gerader Linie erreichbar ist.</summary>
        private bool IsWanderDestinationFree(Vector3 destination)
        {
            if (m_Map != null && !m_Map.Contains(destination))
            {
                return false;
            }
            return WorldCollision2D.IsPathClear(transform.position, destination, WorldCollision2D.DefaultFootRadius);
        }

        /// <summary>
        /// True, wenn mindestens ein Client den NPC sieht. NPCs auf leeren Karten wandern nicht.
        /// </summary>
        private bool IsObserved()
        {
            HashSet<ulong>.Enumerator observers = NetworkObject.GetObservers();
            if (observers.MoveNext())
            {
                return true;
            }
            if (!IsHost || NetworkManager.LocalClient == null)
            {
                return false;
            }
            NetworkObject player = NetworkManager.LocalClient.PlayerObject;
            return player != null
                && ((Vector2)(player.transform.position - transform.position)).sqrMagnitude
                    <= k_HostObserveDistance * k_HostObserveDistance;
        }

        // -------------------------------------------------------------------
        // Hilferuf und Heil-Threat (Server)
        // -------------------------------------------------------------------

        /// <summary>
        /// Server-only: Antwort auf den Hilferuf eines Verbuendeten. Ein untaetiger NPC derselben
        /// Fraktion in Reichweite bekommt Threat auf <paramref name="attacker"/> und tritt in den
        /// Kampf ein, ohne selbst weitere Helfer zu rufen.
        /// </summary>
        /// <param name="caller">NPC, der um Hilfe ruft.</param>
        /// <param name="attacker">Einheit, gegen die der Rufer kaempft.</param>
        internal void ServerAnswerCallForHelp(NpcController caller, UnitStats attacker)
        {
            if (!IsServer || !isActiveAndEnabled || m_ServerDead || attacker == null || attacker.IsDead)
            {
                return;
            }
            float distanceCells = CellMapSpace.CellDistance(caller.transform.position - transform.position);
            if (!NpcThreatRules.AnswersCallForHelp(m_State, caller.m_Spawn.CallForHelp, m_Spawn.CallForHelp,
                caller.m_Faction == m_Faction, distanceCells))
            {
                return;
            }
            m_Threat.AddThreat(attacker.NetworkObjectId, 1);
            MirrorThreatToSource(attacker.NetworkObjectId);
            m_CurrentTarget = attacker;
            EnterCombat(attacker, calledByAlly: true);
        }

        /// <summary>
        /// Server-only: legt Threat auf einen Heiler an, wenn dieser NPC gegen die geheilte
        /// Einheit kaempft (<see cref="NpcThreatRules.HealAddsThreat"/>).
        /// </summary>
        /// <param name="healedId"><c>NetworkObjectId</c> der geheilten Einheit.</param>
        /// <param name="healerId"><c>NetworkObjectId</c> des Heilers.</param>
        /// <param name="healerIsNpc">True, wenn ein NPC geheilt hat.</param>
        /// <param name="threat">Threat aus <see cref="NpcThreatRules.HealThreat"/>.</param>
        /// <returns><c>true</c>, wenn der Heiler Threat bekommen hat.</returns>
        internal bool ServerAddHealThreat(ulong healedId, ulong healerId, bool healerIsNpc, int threat)
        {
            if (!IsServer || threat <= 0
                || !NpcThreatRules.HealAddsThreat(m_State, m_Threat.HasEntry(healedId), healerIsNpc))
            {
                return false;
            }
            m_Threat.AddThreat(healerId, threat);
            MirrorThreatToSource(healerId);
            return true;
        }

        // -------------------------------------------------------------------
        // Leichnam (alle Peers)
        // -------------------------------------------------------------------

        /// <summary>
        /// Gleicht die Anzeige beim Netcode-Spawn mit dem replizierten Leben ab. Ein Client, dem
        /// der NPC erst jetzt gezeigt wird, hat Tod oder Respawn nicht miterlebt: ein toter NPC
        /// erscheint ohne Leichnam, ein lebender ohne den alten Todes-Zustand.
        /// </summary>
        private void SyncLifeVisuals()
        {
            m_Map = GetComponentInParent<WorldMap>();
            bool dead = IsServer ? m_ServerDead : m_Stats.IsDead;
            m_ShownDead = dead;
            if (dead)
            {
                if (m_Visuals != null) { m_Visuals.PlayDie(); }
                EnsureCorpseView().HideCorpse();
                return;
            }
            ShowAlive();
        }

        /// <summary>Folgt dem replizierten Leben: beim Tod laeuft die Leichnam-Zeit an, beim Wiederaufleben wird alles sichtbar.</summary>
        private void HandleHpChanged(int current, int max)
        {
            bool dead = current <= 0;
            if (dead == m_ShownDead)
            {
                return;
            }
            m_ShownDead = dead;
            if (dead)
            {
                // Auf dem Server ohne Art liefert der Charakter keine Dauer; dann zaehlt nur die Leichnam-Zeit.
                float deathSeconds = m_Character != null ? m_Character.CurrentDurationSeconds : 0f;
                EnsureCorpseView().ShowCorpse(Time.time, deathSeconds);
                return;
            }
            ShowAlive();
        }

        /// <summary>Zeigt den NPC wieder lebendig: Leichnam-Anzeige aufheben, Todes-Zustand der Animation loesen.</summary>
        private void ShowAlive()
        {
            m_Corpse?.ShowAlive();
            if (m_Visuals != null)
            {
                m_Visuals.ResetForRespawn();
            }
        }

        /// <summary>Liefert die Leichnam-Anzeige und legt sie beim ersten Tod an.</summary>
        private NpcCorpseView EnsureCorpseView()
        {
            return m_Corpse ??= new NpcCorpseView(gameObject);
        }
    }
}
