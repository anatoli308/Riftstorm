using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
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
        /// Port von <c>NpcAI::findAggroTarget</c>: closest hostile player im
        /// Aggro-Radius. Source nutzt eine Entity-Map; wir scannen per
        /// <c>Physics2D.OverlapCircle</c>, was funktional
        /// aequivalent ist, solange Players Collider haben.
        /// </summary>
        private UnitStats FindAggroTarget()
        {
            ContactFilter2D filter = new();
            filter.SetLayerMask(m_TargetLayerMask);
            filter.useTriggers = m_IncludeTriggers;
            // The overlap only collects candidates; the range itself is measured between the feet, in cells.
            float aggroRange = AggroRange;
            int hits = Physics2D.OverlapCircle(
                transform.position,
                CellMapSpace.EnclosingWorldRadius(aggroRange),
                filter,
                s_OverlapBuffer);
            CandidateBufferWarning.ReportIfFull("NPC aggro scan", hits, s_OverlapBuffer.Length);

            UnitStats closest = null;
            float closestCells = float.PositiveInfinity;
            Vector3 myPos = transform.position;

            for (int i = 0; i < hits; i++)
            {
                Collider2D col = s_OverlapBuffer[i];
                s_OverlapBuffer[i] = null;
                if (col == null)
                {
                    continue;
                }

                UnitStats stats = col.GetComponentInParent<UnitStats>();
                if (!IsValidTarget(stats))
                {
                    continue;
                }
                if (stats == m_Stats)
                {
                    continue;
                }
                if (!IsHostileTo(stats))
                {
                    continue;
                }
                if (stats.IsStealthed)
                {
                    continue;
                }

                float cells = CellMapSpace.CellDistance(stats.transform.position - myPos);
                if (cells <= aggroRange && cells < closestCells)
                {
                    closestCells = cells;
                    closest = stats;
                }
            }

            return closest;
        }

        /// <summary>
        /// Port von <c>Entity::isInRange</c> + <c>NpcAI::isInMeleeRange</c>:
        /// rein skalare Distanz zwischen den Fusspunkten, gemessen in Kartenzellen
        /// wie im Original.
        /// </summary>
        private bool IsInMeleeRange(UnitStats target)
        {
            return target != null
                && CellMapSpace.CellDistance(target.transform.position - transform.position) <= MeleeRange;
        }

        /// <summary>
        /// Port von <c>NpcAI::moveTowardsEntity</c>: einen Schritt Richtung
        /// Target, aber kurz vor Melee-Reichweite stoppen, damit der NPC nicht
        /// ueber den Spieler hinwegrutscht und im naechsten Tick zurueckdreht.
        /// </summary>
        private void MoveTowardsEntity(UnitStats target, float dt, float speed)
        {
            Vector3 selfPos = transform.position;
            Vector3 targetPos = target.transform.position;
            Vector3 diff = targetPos - selfPos;
            diff.z = 0f;
            float dist = diff.magnitude;
            if (dist <= 0.001f)
            {
                return;
            }

            // Stop a little inside melee range, so the NPC does not jitter at the edge. The range is
            // in cells; along one direction cells and world units differ by a constant factor.
            float cellsPerUnit = CellMapSpace.CellDistance(diff) / dist;
            float stopDistance = Mathf.Max(0.1f, (MeleeRange - NpcTuning.Current.ChaseStopMarginCells) / cellsPerUnit);
            float step = Mathf.Max(0f, speed) * dt;
            float moveDist = Mathf.Min(step, Mathf.Max(0f, dist - stopDistance));
            if (moveDist <= 0f)
            {
                return;
            }

            Vector3 dirNorm = diff / dist;
            transform.position = Riftstorm.Game.Movement.WorldCollision2D.Move(selfPos, dirNorm * moveDist, Riftstorm.Game.Movement.WorldCollision2D.DefaultFootRadius);
            // Source-Parity: orientation wird NUR gesetzt, wenn der NPC tatsaechlich
            // einen Schritt gemacht hat (NpcAI.cpp Z.640-642 in moveTowards). Damit
            // friert die Blickrichtung im Melee-Stand korrekt ein und dreht sich nicht,
            // wenn der Spieler um den NPC herumlaeuft.
            m_ServerFacingVec = diff;
        }

        /// <summary>
        /// Port von <c>NpcAI::returnHome</c>: gerader Lauf Richtung
        /// Home-Position ohne Stop-Distance.
        /// </summary>
        private void MoveTowardsPoint(Vector3 point, float dt, float speed)
        {
            Vector3 selfPos = transform.position;
            Vector3 diff = point - selfPos;
            diff.z = 0f;
            float dist = diff.magnitude;
            if (dist <= 0.001f)
            {
                return;
            }
            float step = Mathf.Min(Mathf.Max(0f, speed) * dt, dist);
            if (step <= 0f)
            {
                return;
            }
            transform.position = Riftstorm.Game.Movement.WorldCollision2D.Move(selfPos, (diff / dist) * step, Riftstorm.Game.Movement.WorldCollision2D.DefaultFootRadius);
            // Source-Parity: orientation nur bei tatsaechlicher Bewegung. Verhindert
            // dass das Sprite am Home-Punkt (Evade-Ende) noch zappelt.
            m_ServerFacingVec = diff;
        }

        /// <summary>Port von <c>NpcAI::shouldLeash</c>: nur Distanz vom Home.</summary>
        private bool ShouldLeash()
        {
            float leashRange = LeashRange;
            if (!m_HomeInitialized || leashRange <= 0f)
            {
                return false;
            }
            return CellMapSpace.CellDistance(transform.position - m_HomePosition) > leashRange;
        }

        /// <summary>Port von <c>NpcAI::isValidTarget</c>: nicht null, nicht tot.</summary>
        private bool IsValidTarget(UnitStats target)
        {
            return target != null && !target.IsDead;
        }

        /// <summary>
        /// Port der <c>UnitDefines::Faction</c>-Logik: Hostile aggrot alles
        /// ausser sich selbst, Neutral/Friendly nur Retaliation. NPC-NPC-
        /// Friendly-Fire ist vorerst aus (analog Source-Default).
        /// </summary>
        /// TODO: Faction Enum usw. implementieren und hier nutzen, statt hardcoded.
        private bool IsHostileTo(UnitStats other)
        {
            if (other == null)
            {
                return false;
            }
            if (other.GetComponent<NpcController>() != null)
            {
                return false;
            }
            return IsHostileFaction(m_Faction);
        }

        private static bool IsHostileFaction(int faction)
        {
            return faction == (int)UnitFaction.Hostile;
        }

        // -------------------------------------------------------------------
        // Attack
        // -------------------------------------------------------------------

        /// <summary>
        /// NPC-Melee-Auto-Attack. Cooldown ueber <see cref="MeleeCooldownSec"/>,
        /// danach werden die Effekte von Spell 81 ("Melee Swing") ueber
        /// <see cref="SpellExecutor.ApplyAllEffectsAtImpact"/> angewendet. Der
        /// Schaden laeuft dadurch durch <see cref="SpellExecutor"/>/<see cref="CombatFormulas"/>
        /// (100%-Waffenschaden, Armor + Dodge/Parry/Block sowie School-Immunity
        /// wie Focused Evasion) — exakt wie der Spieler-Auto-Attack.
        /// <para>
        /// Bewusst <b>kein</b> <see cref="SpellCaster.Validate"/>: Die NPC-AI hat
        /// die Reichweite bereits ueber <see cref="IsInMeleeRange"/> (NPC-eigene
        /// <see cref="MeleeRange"/>) gegated; die Reichweite von Spell 81
        /// (130 px, knapp 2.9 Zellen) wuerde den Auto-Attack sonst am Rand der
        /// NPC-Reichweite blocken. Der eigene Attack-Timer bleibt unabhaengig vom
        /// Spell-GCD, genau wie die Auto-Attack-Cadence des Spielers. Das Gate
        /// liest nur Server-Zeitstempel, damit Host und Dedicated Server gleich ticken.
        /// </para>
        /// </summary>
        private void TryMeleeAttack(UnitStats target, float now)
        {
            if (now - m_LastAttackTime < MeleeCooldownSec || now < m_AttackLockUntil)
            {
                return;
            }
            if (m_Stats == null
                || !SpellCatalogLoader.TryGetTemplate(k_MeleeAutoAttackSpellId, out SpellTemplate spell)
                || spell == null)
            {
                return;
            }

            SpellExecutor.ApplyAllEffectsAtImpact(m_Stats, spell, target, CastDestination.None);
            m_LastAttackTime = now;
            PlaySwingClientRpc(default);
        }

        /// <summary>
        /// Grundangriff aus der Distanz: startet den Fernangriffs-Spell des NPCs
        /// (<see cref="NpcRangedAttack"/>) ueber den normalen Cast-Pfad — Cast-Zeit, Projektil
        /// und Interrupts wie bei jedem NPC-Spell, aber ohne Mana-Kosten
        /// (<see cref="ServerIsBasicAttackCast"/>). Der Takt laeuft ab dem Start des
        /// Angriffs, auch wenn der Cast nicht zustande kommt.
        /// </summary>
        private void TryRangedAttack(UnitStats target, float now)
        {
            if (!m_Ranged.IsDue(now) || now < m_AttackLockUntil)
            {
                return;
            }
            m_Ranged.MarkStarted(now);
            BeginCast(m_Ranged.Spell, target, k_NoSpellSlot);
        }

        // -------------------------------------------------------------------
        // Damage / Threat
        // -------------------------------------------------------------------

    }
}
