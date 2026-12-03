using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>How much of a power stat an effect gets on top of its own value.</summary>
    public enum PowerShare
    {
        /// <summary>The whole power stat: the effect value contains no stat of the caster.</summary>
        Full = 0,
        /// <summary>Only the power that does not come from primary stats (equipment, auras, talents): the effect value already contains a primary stat.</summary>
        BonusOnly = 1,
        /// <summary>Nothing: the effect value names the power itself, or the spell forbids the bonus.</summary>
        None = 2,
    }

    /// <summary>
    /// How the power stats turn into damage and healing: attack power on physical hits, ranged power
    /// on hits with the ranged weapon, spell power on magic damage, healing power on heals. Also the
    /// critical factor and the share of a power bonus one tick of a periodic effect gets.
    /// </summary>
    public static class PowerRules
    {
        private const float PercentToFactor = 0.01f;

        /// <summary>Damage added to a physical hit: <c>AttackPower / attack_power_per_damage_point</c>.</summary>
        public static int PhysicalDamageBonus(IUnitStats attacker, PowerShare share = PowerShare.Full)
        {
            return Shared(attacker.AttackPower, DerivedStatRules.AttackPower(attacker.Strength), share)
                / CombatTuning.Current.AttackPowerPerDamagePoint;
        }

        /// <summary>Damage added to a hit with the ranged weapon: <c>RangedPower / ranged_power_per_damage_point</c>.</summary>
        public static int RangedDamageBonus(IUnitStats attacker, PowerShare share = PowerShare.Full)
        {
            return Shared(attacker.RangedPower, DerivedStatRules.RangedPower(attacker.Agility), share)
                / CombatTuning.Current.RangedPowerPerDamagePoint;
        }

        /// <summary>Damage added to a magic hit: <c>SpellPower / spell_power_per_damage_point</c>.</summary>
        public static int MagicDamageBonus(IUnitStats attacker, PowerShare share = PowerShare.Full)
        {
            return Shared(attacker.SpellPower, DerivedStatRules.SpellPower(attacker.Intelligence), share)
                / CombatTuning.Current.SpellPowerPerDamagePoint;
        }

        /// <summary>Healing added to a heal: <c>HealingPower / healing_power_per_healing_point</c>.</summary>
        public static int HealingBonus(IUnitStats caster, PowerShare share = PowerShare.Full)
        {
            return Shared(caster.HealingPower, DerivedStatRules.HealingPower(caster.Intelligence, caster.Willpower), share)
                / CombatTuning.Current.HealingPowerPerHealingPoint;
        }

        /// <summary>Part of <paramref name="power"/> that counts for <paramref name="share"/>, never negative.</summary>
        /// <param name="power">Effective power stat.</param>
        /// <param name="fromPrimaryStats">What the primary stats alone contribute to it.</param>
        /// <param name="share">Share the effect gets.</param>
        public static int Shared(int power, int fromPrimaryStats, PowerShare share)
        {
            return share switch
            {
                PowerShare.None => 0,
                PowerShare.BonusOnly => Mathf.Max(0, power - fromPrimaryStats),
                _ => Mathf.Max(0, power),
            };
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
