using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// What the six primary stats contribute to other stats. Pure; every coefficient comes from
    /// <see cref="StatTuning"/>. Equipment and auras are added by the unit on top of these values.
    /// </summary>
    public static class DerivedStatRules
    {
        private const int PercentToFactorDivisor = 100;

        private static StatTuning Tuning => CombatTuning.Current.Stats;

        /// <summary>Attack power from strength.</summary>
        public static int AttackPower(int strength) => Positive(strength) * Tuning.AttackPowerPerStrength;

        /// <summary>Ranged power from agility.</summary>
        public static int RangedPower(int agility) => Positive(agility) * Tuning.RangedPowerPerAgility;

        /// <summary>Spell power from intelligence.</summary>
        public static int SpellPower(int intelligence) => Positive(intelligence) * Tuning.SpellPowerPerIntelligence;

        /// <summary>Healing power from intelligence and willpower.</summary>
        public static int HealingPower(int intelligence, int willpower)
        {
            StatTuning tuning = Tuning;
            return (Positive(intelligence) * tuning.HealingPowerPerIntelligence)
                + (Positive(willpower) * tuning.HealingPowerPerWillpower);
        }

        /// <summary>Maximum health a player gets from fortitude.</summary>
        public static int MaxHealth(int fortitude) => Positive(fortitude) * Tuning.HealthPerFortitude;

        /// <summary>Maximum mana a player gets from willpower.</summary>
        public static int MaxMana(int willpower) => Positive(willpower) * Tuning.ManaPerWillpower;

        /// <summary>Regeneration stat (health per regeneration tick) from fortitude.</summary>
        public static int Regeneration(int fortitude) => Positive(fortitude) / Tuning.FortitudePerRegenerationPoint;

        /// <summary>Meditate stat (mana per regeneration tick) from willpower.</summary>
        public static int Meditate(int willpower) => Positive(willpower) / Tuning.WillpowerPerMeditatePoint;

        /// <summary>Resistance against every magic school from courage.</summary>
        public static int ResistAll(int courage) => Positive(courage) / Tuning.CouragePerResistAllPoint;

        /// <summary>
        /// Chance in percent to resist a hostile crowd-control mechanic outright:
        /// <c>courage / courage_per_mechanic_resist_percent</c>, capped.
        /// </summary>
        public static int MechanicResistChance(int courage)
        {
            StatTuning tuning = Tuning;
            return Mathf.Min(tuning.MaxMechanicResistPercent, Positive(courage) / tuning.CouragePerMechanicResistPercent);
        }

        /// <summary>True when a d100 roll (0..99) of <paramref name="roll"/> resists the mechanic.</summary>
        /// <param name="courage">Courage of the unit the mechanic is applied to.</param>
        /// <param name="roll">Random number in 0..99.</param>
        public static bool ResistsMechanic(int courage, int roll) => roll < MechanicResistChance(courage);

        /// <summary>
        /// <paramref name="value"/> raised by <paramref name="percent"/> percent, rounded; used for the
        /// HealthPercent and ManaPercent stats after all flat sources.
        /// </summary>
        public static int WithPercentBonus(int value, int percent)
        {
            if (percent <= 0 || value <= 0)
            {
                return value;
            }
            long bonus = ((long)value * percent + (PercentToFactorDivisor / 2)) / PercentToFactorDivisor;
            return (int)System.Math.Min(int.MaxValue, value + bonus);
        }

        private static int Positive(int value) => value > 0 ? value : 0;
    }
}
