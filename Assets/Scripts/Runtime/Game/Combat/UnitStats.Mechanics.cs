using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        private bool m_ServerWasStealthed;

        /// <inheritdoc/>
        int ICombatUnit.MechanicMask => m_Auras.MechanicMask;

        /// <inheritdoc/>
        int ICombatUnit.GetSpellRank(int spellEntry)
        {
            return m_PlayerCombat != null ? m_PlayerCombat.GetSpellRank(spellEntry) : SpellRankRules.DefaultRank;
        }

        /// <inheritdoc/>
        bool ICombatUnit.IsFreeBasicAttack(int spellEntry)
        {
            return m_NpcController != null && m_NpcController.ServerIsBasicAttackCast(spellEntry);
        }

        /// <summary>
        /// Server-autoritative Sicht auf Pacify (keine Auto-Attacks). Auf Clients stets
        /// <c>false</c>.
        /// </summary>
        public bool IsPacified => IsServer && m_Auras.IsPacified;

        /// <summary>
        /// Stealth aktiv: NPCs nehmen die Einheit nicht ueber Naehe ins Ziel. Auf dem Server
        /// live aus dem <see cref="AuraManager"/>, auf Clients aus <see cref="m_CcFlags"/>.
        /// </summary>
        public bool IsStealthed =>
            IsServer ? m_Auras.IsStealthed : (m_CcFlags.Value & k_CcFlagStealthed) != 0;

        /// <summary>
        /// Server-only: meldet, dass diese Einheit <paramref name="spell"/> zu casten beginnt.
        /// Entfernt Auren, die ein Cast bricht (Stealth), ausser denen des Spells selbst.
        /// </summary>
        /// <param name="spell">Spell, dessen Cast beginnt.</param>
        public void ServerNotifyCastStarted(SpellTemplate spell)
        {
            if (!IsServer || spell == null)
            {
                return;
            }
            m_Auras.RemoveInterruptedBy(AuraInterruptCause.CastStart, spell.Entry);
        }

        /// <summary>
        /// Server-only: meldet eine Bewegung aus eigener Kraft (kein Impuls). Entfernt Auren,
        /// die Bewegung bricht.
        /// </summary>
        public void ServerNotifyMoved()
        {
            if (IsServer)
            {
                m_Auras.RemoveInterruptedBy(AuraInterruptCause.Movement);
            }
        }

        /// <summary>
        /// Server: wendet die Folgen eines gelandeten Treffers auf Auren und Cast dieser
        /// Einheit an und entfernt beim Angreifer Auren, die ausgeteilter Schaden bricht.
        /// </summary>
        /// <param name="attacker">Angreifer oder <c>null</c>.</param>
        /// <param name="periodic">True fuer den Tick einer periodischen Aura.</param>
        private void ServerHandleDamageInterrupts(UnitStats attacker, bool periodic)
        {
            m_Auras.RemoveInterruptedBy(
                periodic ? AuraInterruptCause.PeriodicDamageTaken : AuraInterruptCause.DirectDamageTaken);

            SpellTemplate castSpell = ServerCurrentCastSpell;
            if (castSpell != null && CastInterruptRules.InterruptedByDamage(castSpell, periodic))
            {
                ServerInterruptCast(CastResult.Interrupted);
            }

            if (attacker != null && attacker != this)
            {
                attacker.m_Auras.RemoveInterruptedBy(AuraInterruptCause.DamageDealt);
            }
        }

        /// <summary>
        /// Server: reagiert auf geaenderte Mechaniken. Bricht einen Cast ab, den eine neue
        /// Mechanik verhindert, und entfernt die Einheit beim Eintritt in Stealth einmalig
        /// aus den Threat-Tabellen aller NPCs.
        /// </summary>
        private void ServerApplyMechanicChanges()
        {
            SpellTemplate castSpell = ServerCurrentCastSpell;
            if (castSpell != null)
            {
                CastResult reason = CastInterruptRules.InterruptedByMechanics(castSpell, m_Auras.MechanicMask);
                if (reason != CastResult.Success)
                {
                    ServerInterruptCast(reason);
                }
            }

            bool stealthed = m_Auras.IsStealthed;
            if (stealthed && !m_ServerWasStealthed)
            {
                NpcThreatDirectory.DropThreat(NetworkObjectId);
            }
            m_ServerWasStealthed = stealthed;
        }

        /// <summary>Server: Spell des laufenden, noch unterbrechbaren Casts oder <c>null</c>.</summary>
        private SpellTemplate ServerCurrentCastSpell
        {
            get
            {
                if (m_PlayerCombat != null) { return m_PlayerCombat.CurrentCastSpell; }
                return m_NpcController != null ? m_NpcController.ServerCurrentCastSpell : null;
            }
        }

        /// <summary>Server: bricht den laufenden Cast ab; ein Spieler erfaehrt den Grund als Toast.</summary>
        private void ServerInterruptCast(CastResult reason)
        {
            if (m_PlayerCombat != null)
            {
                m_PlayerCombat.ServerInterruptCast(reason);
                return;
            }
            if (m_NpcController != null)
            {
                m_NpcController.ServerInterruptCast();
            }
        }
    }
}
