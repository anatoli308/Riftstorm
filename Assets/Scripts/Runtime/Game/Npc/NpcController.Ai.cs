using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Spells.Projectiles;
using Riftstorm.Game.Sprites;
using Riftstorm.Game.World;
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
        /// Port von <c>NpcAI::updateIdle</c>: nur Hostile-Faction sucht aktiv
        /// nach Targets. Neutral/Friendly bleiben Idle, bis sie per
        /// Retaliation in <see cref="HandleServerDamaged"/> Threat auf den
        /// Angreifer aufbauen und damit nach Combat wechseln. Ohne Ziel wandert
        /// ein NPC mit Wander-Distanz um seine Home-Position.
        /// </summary>
        /// <remarks>
        /// Der Aggro-Scan setzt nicht mehr direkt <see cref="m_CurrentTarget"/>,
        /// sondern speist den gefundenen Spieler in den
        /// <see cref="ThreatManager"/> ein (initialer Threat = 1). Damit läuft
        /// das Target-Picking in <see cref="UpdateCombat"/> einheitlich über
        /// die Threat-Tabelle — und späterer Schaden anderer Spieler kann den
        /// Aggro-Pull ohne Sonderpfad überholen.
        /// </remarks>
        private void UpdateIdle(float dt)
        {
            if (IsHostileFaction(m_Faction))
            {
                UnitStats target = FindAggroTarget();
                if (target != null)
                {
                    m_Threat.AddThreat(target.NetworkObjectId, 1);
                    MirrorThreatToSource(target.NetworkObjectId);
                    m_CurrentTarget = target;
                    EnterCombat(target, calledByAlly: false);
                    PlayAggroClientRpc();
                    return;
                }
            }

            UpdateWander(Time.time, dt);
        }

        /// <summary>
        /// Port von <c>NpcAI::updateCombat</c>: Ziel aus der Threat-Tabelle, Evade bei Leash
        /// oder ohne Ziel, laufenden Cast ticken, dann Slot-Spells vor dem Grundangriff.
        /// </summary>
        /// <remarks>
        /// Target-Picking läuft über <see cref="ThreatManager"/>: das Top-Threat-Target wird
        /// pro Tick angefragt. Ist niemand mehr uebrig (tot, weg, in Stealth), kehrt der NPC
        /// per Evade nach Hause zurueck, statt auf der Stelle untaetig zu werden.
        /// </remarks>
        private void UpdateCombat(float dt)
        {
            float now = Time.time;
            UnitStats top = m_Threat.GetHighestThreat(NetworkManager.Singleton);
            if (top != null)
            {
                m_CurrentTarget = top;
            }
            if (NpcThreatRules.ShouldEvade(IsValidTarget(m_CurrentTarget), ShouldLeash()))
            {
                BeginEvade();
                return;
            }

            if (now >= m_NextCombatMarkAt)
            {
                // Haelt auch ein Ziel im Kampf, das der NPC gerade nur verfolgt.
                m_NextCombatMarkAt = now + k_CombatMarkIntervalSec;
                m_CurrentTarget.ServerMarkInCombat();
            }

            // Riftstorm-Erweiterung gegenueber Source-Parity: solange ein
            // gueltiges Combat-Target existiert, schaut der NPC IMMER zum
            // Target — auch im Melee-Stand und waehrend eines Spell-Casts.
            Vector3 toTarget = m_CurrentTarget.transform.position - transform.position;
            toTarget.z = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                m_ServerFacingVec = toTarget;
            }

            // CC-Gates: ein gestunnter, schlafender oder sonst handlungsunfaehiger NPC
            // macht in diesem Tick gar nichts; ein nur gerooteter / immobilisierter NPC
            // darf weiter attackieren und casten, kann sich aber nicht bewegen.
            bool stunned = m_Stats.IsStunned;

            // Aktiver Cast-Time-Spell hat Vorrang: der NPC steht still und attackt
            // nicht (wie der Spieler im CastingState). Ein Stun bricht den Cast ab.
            if (m_CastInProgress)
            {
                if (stunned)
                {
                    CancelActiveCast();
                }
                else
                {
                    TickActiveCast();
                    return;
                }
            }
            if (stunned)
            {
                return;
            }

            TryCastScheduledSlot(now);
            if (!m_CastInProgress)
            {
                UpdateAttack(m_CurrentTarget, now, dt);
            }
        }

        /// <summary>
        /// Grundangriff eines Ticks: Fernkaempfer halten Abstand und greifen mit ihrem
        /// Fernangriffs-Spell an, alle anderen verfolgen das Ziel in den Nahkampf. Die
        /// Entscheidung trifft <see cref="NpcAttackStanceRules"/>; Snare/Haste wirken auf das Tempo.
        /// </summary>
        private void UpdateAttack(UnitStats target, float now, float dt)
        {
            NpcAttackStance stance = ResolveAttackStance(target, now);
            if (stance == NpcAttackStance.RangedHold)
            {
                TryRangedAttack(target, now);
                return;
            }
            // Pacify verbietet nur die Auto-Attacks; Verfolgen und Casten bleiben moeglich.
            if (stance == NpcAttackStance.Melee && IsInMeleeRange(target) && !m_Stats.IsPacified)
            {
                TryMeleeAttack(target, now);
            }
            // Auch in Reichweite weiter bis zur Stop-Distanz: sonst steht der NPC ausserhalb der Nahkampf-Reichweite des Spielers.
            if (!m_Stats.IsImmobilized)
            {
                MoveTowardsEntity(target, dt, m_Stats.WalkSpeed * m_Stats.MoveSpeedMultiplier);
            }
        }

        /// <summary>Sammelt die Eingaben fuer <see cref="NpcRangedAttack.Decide"/>; die Sichtlinie nur, wenn sie zaehlt.</summary>
        private NpcAttackStance ResolveAttackStance(UnitStats target, float now)
        {
            if (m_Ranged.Spell == null)
            {
                return NpcAttackStance.Melee;
            }
            if (m_Ranged.NeedsCastableCheck(now))
            {
                m_Ranged.SetCastable(SpellCaster.ValidateCaster(m_Stats, m_Ranged.Spell) == CastResult.Success, now);
            }
            Vector3 targetPosition = target.transform.position;
            float distanceCells = CellMapSpace.CellDistance(targetPosition - transform.position);
            bool lineFree = m_Ranged.IsCastable && distanceCells <= m_Ranged.RangeCells
                && IsLineOfFireFree(m_Ranged.Spell, transform.position, targetPosition);
            return m_Ranged.Decide(distanceCells, MeleeRange, lineFree);
        }

        /// <summary>
        /// True, wenn <paramref name="spell"/> das Ziel auf gerader Linie erreicht. Ein Projektil
        /// wird mit seiner eigenen Wand-Regel geprueft, damit der NPC nur schiesst, was ankommt;
        /// ein Spell ohne Flug mit dem Fuss-Kreis.
        /// </summary>
        private static bool IsLineOfFireFree(SpellTemplate spell, Vector3 from, Vector3 to)
        {
            return spell.Speed > 0f
                ? ServerProjectile.IsFlightPathClear(from, to)
                : WorldCollision2D.IsPathClear(from, to, WorldCollision2D.DefaultFootRadius);
        }

        /// <summary>
        /// Verlaesst den Kampf: Threat-Tabelle leeren (damit der alte Angreifer den NPC nicht
        /// sofort wieder pullt), Cast beenden und nach Hause laufen.
        /// </summary>
        private void BeginEvade()
        {
            ClearThreatAndNotify();
            CancelActiveCast();
            m_CurrentTarget = null;
            m_Ranged.Reset();
            m_State = NpcAIState.Evading;
        }

        /// <summary>
        /// Wechselt in den Kampf gegen <paramref name="attacker"/>: Spell-Takt neu starten,
        /// Umherwandern beenden und untaetige Verbuendete zu Hilfe rufen.
        /// </summary>
        /// <param name="attacker">Einheit, die den Kampf ausgeloest hat.</param>
        /// <param name="calledByAlly">True fuer einen gerufenen Helfer; er ruft selbst niemanden.</param>
        private void EnterCombat(UnitStats attacker, bool calledByAlly)
        {
            float now = Time.time;
            m_State = NpcAIState.Combat;
            m_Wander.Rest(now);
            m_Ranged.Reset();
            m_SpellSchedule.Restart(now);
            m_NextCombatMarkAt = now;
            if (!calledByAlly && attacker != null && m_Spawn.CallForHelp)
            {
                NpcThreatDirectory.CallForHelp(this, attacker);
            }
        }

        /// <summary>
        /// Port von <c>NpcAI::updateEvading</c>: mit doppelter Speed zum
        /// <see cref="m_HomePosition"/>, bei Ankunft alle Auren entfernen, Full-HP-Reset
        /// und zurueck in den Idle-State.
        /// </summary>
        private void UpdateEvading(float dt)
        {
            // Stun/Root verhindern auch die Rueckkehr zum Home-Punkt.
            // Snare/Haste skalieren die Evade-Speed.
            if (m_Stats.IsImmobilized)
            {
                return;
            }
            float speed = m_Stats.WalkSpeed * NpcTuning.Current.EvadeSpeedMultiplier * m_Stats.MoveSpeedMultiplier;
            MoveTowardsPoint(m_HomePosition, dt, speed);

            if (Vector3.Distance(transform.position, m_HomePosition) <= m_HomeArrivalDistance)
            {
                transform.position = m_HomePosition;
                // Auren zuerst: der HP/Mana-Reset soll gegen die unmodifizierten Caps laufen.
                ((ICombatUnit)m_Stats).Auras.ClearAll(includePersistent: true);
                m_Stats.ServerResetHp();
                m_Stats.ServerResetMana();
                ResetSpellRuntimeTimers();
                m_Wander.Rest(Time.time);
                m_State = NpcAIState.Idle;
            }
        }

        /// <summary>
        /// Fear-Verhalten ("Fleeing in terror", z. B. <c>Satanic Madness</c>):
        /// solange eine <see cref="Mechanic.Fear"/>-Aura aktiv ist, laeuft der
        /// NPC vom Verursacher weg statt zu attackieren oder zu casten. Ein
        /// laufender Cast wird abgebrochen. Ein zusaetzlicher Stun/Root friert
        /// die Flucht ein; Snare/Haste skalieren das Fluchttempo. Der
        /// Combat-/Threat-State bleibt unangetastet, damit der NPC nach Ablauf
        /// des Fears den Kampf normal fortsetzt.
        /// </summary>
        private void UpdateFeared(float dt)
        {
            // Ein gefuerchteter NPC channelt nicht — laufenden Cast abbrechen.
            if (m_CastInProgress)
            {
                CancelActiveCast();
            }

            // Gefuerchtet, aber bewegungsunfaehig (Stun/Root): steht still.
            if (m_Stats.IsStunned || m_Stats.IsImmobilized)
            {
                return;
            }

            // Fluchtrichtung = weg vom Fear-Verursacher. Ist der Caster nicht
            // mehr aufloesbar, behaelt der NPC die zuletzt bekannte Richtung.
            if (m_Stats.TryGetFearSourcePosition(out Vector3 sourcePos))
            {
                Vector3 away = transform.position - sourcePos;
                away.z = 0f;
                if (away.sqrMagnitude > 0.0001f)
                {
                    m_FleeDirection = away.normalized;
                }
            }

            if (m_FleeDirection.sqrMagnitude < 0.0001f)
            {
                return;
            }

            float speed = m_Stats.WalkSpeed * m_Stats.MoveSpeedMultiplier;
            // Fluchtpunkt weit voraus, damit MoveTowardsPoint kontinuierlich
            // einen vollen Schritt pro Tick liefert (kein Stop-and-Go).
            Vector3 fleePoint = transform.position + m_FleeDirection * k_FleeLookaheadMeters;
            MoveTowardsPoint(fleePoint, dt, speed);
        }

    }
}
