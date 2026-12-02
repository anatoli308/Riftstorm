using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// How the power stats turn into damage and healing: attack power on physical hits, ranged power
    /// on hits with the ranged weapon, spell power on magic damage, healing power on heals. Also the
    /// critical factor and the share of a power bonus one tick of a periodic effect gets.
    /// </summary>
    public static class PowerRules
    {
        private const float PercentToFactor = 0.01f;

        /// <summary>Damage added to a physical hit: <c>AttackPower / attack_power_per_damage_point</c>.</summary>
        public static int PhysicalDamageBonus(IUnitStats attacker)
        {
            return Mathf.Max(0, attacker.AttackPower) / CombatTuning.Current.AttackPowerPerDamagePoint;
        }

        /// <summary>Damage added to a hit with the ranged weapon: <c>RangedPower / ranged_power_per_damage_point</c>.</summary>
        public static int RangedDamageBonus(IUnitStats attacker)
        {
            return Mathf.Max(0, attacker.RangedPower) / CombatTuning.Current.RangedPowerPerDamagePoint;
        }

        /// <summary>Damage added to a magic hit: <c>SpellPower / spell_power_per_damage_point</c>.</summary>
        public static int MagicDamageBonus(IUnitStats attacker)
        {
            return Mathf.Max(0, attacker.SpellPower) / CombatTuning.Current.SpellPowerPerDamagePoint;
        }

        /// <summary>Healing added to a heal: <c>HealingPower / healing_power_per_healing_point</c>.</summary>
        public static int HealingBonus(IUnitStats caster)
        {
            return Mathf.Max(0, caster.HealingPower) / CombatTuning.Current.HealingPowerPerHealingPoint;
        }

        /// <summary>
        /// Share of a power bonus one tick of a periodic effect gets: the bonus of a direct hit
        /// spread over all ticks, rounded down.
        /// </summary>
        /// <param name="bonus">Bonus a direct hit would get.</param>
        /// <param name="tickCount">Number of ticks over the duration.</param>
        public static int PerTick(int bonus, int tickCount)
        {
            return bonus <= 0 ? 0 : bonus / Mathf.Max(1, tickCount);
        }

        /// <summary>
        /// Factor of a critical hit or heal: <see cref="CombatTuning.CritMultiplier"/> plus
        /// <see cref="IUnitStats.CriticalDamage"/> percentage points.
        /// </summary>
        public static float CriticalFactor(IUnitStats attacker)
        {
            int bonusPercent = attacker != null ? Mathf.Max(0, attacker.CriticalDamage) : 0;
            return CombatTuning.Current.CritMultiplier + (bonusPercent * PercentToFactor);
        }
    }
}
