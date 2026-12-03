using System;
using System.Collections.Generic;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        /// <inheritdoc/>
        public void ApplyDamage(in DamageInfo info)
        {
            // Convenience-Overload ohne Attacker — fuer Quellen ohne Caster-Ref
            // (Environment-Damage, Self-Damage, alte Aufrufpfade). Threat wird
            // dann nicht aufgebaut.
            ApplyDamage(null, in info);
        }

        /// <summary>
        /// Variante mit Attacker-Ref. Wird vom Caster-Pfad (Spell/Melee)
        /// genutzt, damit der <see cref="ThreatManager"/>
        /// die Quelle des Schadens zuordnen und Threat aufbauen kann.
        /// </summary>
        /// <param name="attacker">
        /// Angreifer-Unit oder <c>null</c> (Environment / DoT-ohne-Caster).
        /// </param>
        /// <param name="info">Vom <see cref="CombatFormulas"/> vorbereiteter Schaden.</param>
        public void ApplyDamage(UnitStats attacker, in DamageInfo info)
        {
            if (!IsServer)
            {
                return;
            }
            // Auch ausgewichene oder absorbierte Angriffe sind Kampfhandlungen.
            if (!IsDead)
            {
                ServerMarkCombatWith(attacker);
            }
            if (IsDead || info.FinalDamage <= 0)
            {
                if (!IsDead)
                {
                    ProcEvents.AttackResolved(this, attacker, in info, 0);
                }
                // Trotzdem den Client-Fanout schicken, damit Miss/Dodge/Block-FX laufen können.
                BroadcastDamageClientRpc(info.FinalDamage, (byte)info.HitResult, (byte)info.Kind);
                return;
            }

            // Zentrales SchoolImmunity-Gate: greift fuer JEDEN Schadenspfad
            // (Melee, Spell, DoT-Tick, Environment) — damit auch periodische
            // Auren gegen eine Immunitaet (z. B. Divine Protection) verpuffen.
            // <see cref="DamageInfo.School"/> traegt den Schul-Index; 0 gilt als physisch.
            SpellSchool school = SpellSchools.FromIndex(info.School);
            if (m_Auras != null && m_Auras.HasSchoolImmunity(school))
            {
                ProcEvents.AttackAbsorbedByImmunity(this, attacker);
                BroadcastDamageClientRpc(0, (byte)HitResult.Immune, (byte)info.Kind);
                return;
            }

            // AbsorbDamage-Auren (Bubble, Power Word Shield) ziehen Schaden ab,
            // bevor er auf die HP geht. Schild wird live im AuraManager
            // gedraint und entfernt sich, sobald komplett verbraucht.
            int incomingDamage = info.FinalDamage;
            int absorbed = 0;
            if (m_Auras != null && incomingDamage > 0)
            {
                absorbed = m_Auras.ConsumeAbsorbShield(incomingDamage, school);
                if (absorbed > 0)
                {
                    incomingDamage -= absorbed;
                }
            }
            if (incomingDamage <= 0)
            {
                // Komplett absorbiert — kein HP-Verlust, aber FX/Threat trotzdem
                // mit dem absorbierten Betrag fanouten (Standard-MOBA-Verhalten).
                BroadcastDamageClientRpc(0, (byte)info.HitResult, (byte)info.Kind);
                return;
            }

            int previousHp = m_CurrentHp.Value;
            int newHp = Mathf.Max(0, previousHp - incomingDamage);
            m_CurrentHp.Value = newHp;

            // Vor dem Death-Pfad, damit auch ein toedlicher Treffer Auren und Cast
            // konsistent beendet.
            ServerHandleDamageInterrupts(attacker, info.IsPeriodic);

            BroadcastDamageClientRpc(incomingDamage, (byte)info.HitResult, (byte)info.Kind);

            try
            {
                OnServerDamaged?.Invoke(attacker, incomingDamage, info.HitResult);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
            }

            // Bei einem toedlichen Treffer ist das Opfer hier schon tot: es wirkt keinen Proc und ist kein Ziel mehr.
            ProcEvents.AttackResolved(this, attacker, in info, incomingDamage);

            if (newHp == 0)
            {
                ServerHandleDeath(attacker);
            }
        }

        /// <summary>
        /// Server-only: meldet den Tod, beendet den Kampf-Zustand und entfernt alle
        /// Auren bis auf die aus <see cref="AuraDeathRules.SurvivesDeath"/>. Erst danach
        /// darf Reincarnation den Tod aufheben.
        /// </summary>
        /// <param name="killer">Einheit mit dem toedlichen Treffer oder <c>null</c>.</param>
        private void ServerHandleDeath(UnitStats killer)
        {
            try
            {
                OnServerDied?.Invoke(killer);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
            }

            ServerLeaveCombat();
            m_Auras.ClearAll();
            ProcEvents.UnitKilled(killer, this);
            TryTriggerReincarnationRevive();
        }

        // -------------------------------------------------------------------------
        // Konfiguration (vor Netcode-Spawn)
        // -------------------------------------------------------------------------

    }
}
