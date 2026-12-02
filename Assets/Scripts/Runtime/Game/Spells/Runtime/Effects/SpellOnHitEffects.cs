using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// What follows a direct hit that landed: Life Steal and Mana Steal of the attacker on physical
    /// damage, Thorns of the victim on a melee weapon hit (<see cref="OnHitRules"/>). Periodic ticks
    /// never come here, and the thorns damage does not trigger any of this again.
    /// </summary>
    internal static class SpellOnHitEffects
    {
        /// <summary>Applies steal and thorns for one landed hit.</summary>
        /// <param name="context">Effect that dealt the hit.</param>
        /// <param name="school">School of the damage.</param>
        /// <param name="damageDealt">Health the hit removed, after absorb shields.</param>
        /// <param name="meleeWeaponHit">True for a hit with the melee weapon (auto-attack or weapon ability).</param>
        internal static void AfterDirectHit(in SpellEffectContext context, SpellSchool school, int damageDealt, bool meleeWeaponHit)
        {
            ICombatUnit attacker = context.Caster;
            ICombatUnit victim = context.Target;
            IUnitStats attackerStats = attacker.Stats;
            if (attackerStats == null || attacker.IsDead || ReferenceEquals(attacker, victim))
            {
                return;
            }
            if (school == SpellSchool.Physical && damageDealt > 0)
            {
                Steal(attacker, attackerStats, damageDealt);
            }
            if (meleeWeaponHit && !victim.IsDead)
            {
                ReturnThorns(attacker, attackerStats, victim);
            }
        }

        private static void Steal(ICombatUnit attacker, IUnitStats attackerStats, int damageDealt)
        {
            int life = OnHitRules.StealAmount(damageDealt, attackerStats.LifeSteal);
            if (life > 0)
            {
                // Ohne Quelle: die Heilung erzeugt keine Heil-Bedrohung.
                attacker.Heal(life, null);
            }
            int mana = OnHitRules.StealAmount(damageDealt, attackerStats.ManaSteal);
            if (mana > 0 && attacker.MaxMana > 0)
            {
                attacker.SetMana(Mathf.Min(attacker.MaxMana, attacker.Mana + mana));
            }
        }

        private static void ReturnThorns(ICombatUnit attacker, IUnitStats attackerStats, ICombatUnit victim)
        {
            IUnitStats victimStats = victim.Stats;
            if (victimStats == null)
            {
                return;
            }
            int thorns = victimStats.Thorns;
            int damage = OnHitRules.ThornsDamage(thorns, attackerStats, victimStats.Level);
            if (damage <= 0)
            {
                return;
            }
            DamageInfo info = new()
            {
                BaseDamage = thorns,
                FinalDamage = damage,
                HitResult = HitResult.Hit,
                School = (int)SpellSchool.Physical,
            };
            attacker.ApplyDamageInfo(in info, victim);
        }
    }
}
