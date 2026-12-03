using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Uebersetzt Kampf-Ereignisse des Servers in <see cref="ProcFlags"/> und meldet sie der
    /// <see cref="ProcEngine"/>. Aufrufer sind die Stellen, an denen ein Angriff entschieden ist
    /// (<c>UnitStats.ApplyDamage</c>), eine Einheit stirbt und eine Heilung landet.
    /// </summary>
    /// <remarks>
    /// Ticks periodischer Auren melden weder erlittenen noch ausgeteilten Schaden; ein Tod durch
    /// einen Tick zaehlt als Kill.
    /// </remarks>
    public static class ProcEvents
    {
        /// <summary>Ereignisse fuer das Opfer eines entschiedenen Angriffs.</summary>
        /// <param name="info">Der Treffer.</param>
        /// <param name="damageLanded">Leben, das der Treffer nach Schilden abgezogen hat.</param>
        public static ProcFlags OfVictim(in DamageInfo info, int damageLanded)
        {
            if (info.IsPeriodic)
            {
                return ProcFlags.None;
            }
            ProcFlags flags = ProcFlags.None;
            switch (info.HitResult)
            {
                case HitResult.Dodge:
                    flags |= ProcFlags.HolderDodged;
                    break;
                case HitResult.Parry:
                    flags |= ProcFlags.HolderParried;
                    break;
                case HitResult.Block:
                    flags |= ProcFlags.HolderBlocked;
                    break;
            }
            if (damageLanded > 0)
            {
                flags |= ProcFlags.HolderTookDamage;
                if (info.HitResult == HitResult.Crit) { flags |= ProcFlags.HolderTookCrit; }
            }
            return flags;
        }

        /// <summary>Ereignisse fuer den Angreifer eines entschiedenen Angriffs.</summary>
        /// <param name="info">Der Treffer.</param>
        /// <param name="damageLanded">Leben, das der Treffer nach Schilden abgezogen hat.</param>
        public static ProcFlags OfAttacker(in DamageInfo info, int damageLanded)
        {
            if (info.IsPeriodic || damageLanded <= 0)
            {
                return ProcFlags.None;
            }
            ProcFlags flags = ProcFlags.HolderDealtDamage;
            switch (info.Kind)
            {
                case DamageKind.Melee:
                    flags |= ProcFlags.HolderDealtMeleeDamage;
                    break;
                case DamageKind.Ranged:
                    flags |= ProcFlags.HolderDealtRangedDamage;
                    break;
                case DamageKind.Spell:
                    flags |= ProcFlags.HolderDealtSpellDamage;
                    break;
            }
            if (info.HitResult == HitResult.Crit) { flags |= ProcFlags.HolderDealtCrit; }
            return flags;
        }

        /// <summary>Ein Angriff auf <paramref name="victim"/> ist entschieden: meldet dem Opfer und dem Angreifer ihre Ereignisse.</summary>
        /// <param name="victim">Angegriffene Einheit.</param>
        /// <param name="attacker">Angreifer; <c>null</c> bei Schaden ohne Quelle.</param>
        /// <param name="info">Der Treffer.</param>
        /// <param name="damageLanded">Leben, das der Treffer nach Schilden abgezogen hat; 0 bei ausgewichenen Angriffen.</param>
        public static void AttackResolved(ICombatUnit victim, ICombatUnit attacker, in DamageInfo info, int damageLanded)
        {
            ProcFlags victimEvents = OfVictim(in info, damageLanded);
            if (victimEvents != ProcFlags.None)
            {
                ProcEngine.Dispatch(victim, victimEvents, attacker);
            }
            if (attacker == null || ReferenceEquals(attacker, victim))
            {
                return;
            }
            ProcFlags attackerEvents = OfAttacker(in info, damageLanded);
            if (attackerEvents != ProcFlags.None)
            {
                ProcEngine.Dispatch(attacker, attackerEvents, victim);
            }
        }

        /// <summary>Eine Immunitaet von <paramref name="victim"/> hat einen Angriff geschluckt.</summary>
        public static void AttackAbsorbedByImmunity(ICombatUnit victim, ICombatUnit attacker)
        {
            ProcEngine.Dispatch(victim, ProcFlags.HolderWasImmune, attacker);
        }

        /// <summary><paramref name="killer"/> hat <paramref name="victim"/> getoetet.</summary>
        public static void UnitKilled(ICombatUnit killer, ICombatUnit victim)
        {
            if (killer != null && !ReferenceEquals(killer, victim))
            {
                ProcEngine.Dispatch(killer, ProcFlags.HolderKilledUnit, victim);
            }
        }

        /// <summary><paramref name="healer"/> hat <paramref name="target"/> geheilt (auch sich selbst).</summary>
        public static void UnitHealed(ICombatUnit healer, ICombatUnit target)
        {
            if (healer != null)
            {
                ProcEngine.Dispatch(healer, ProcFlags.HolderHealedUnit, target);
            }
        }
    }
}
