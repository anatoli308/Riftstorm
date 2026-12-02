using Riftstorm.Core.Configuration;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Coefficients of the stat model: what a point of a primary stat is worth
    /// (<see cref="DerivedStatRules"/>) and the bounds of the speed and find stats
    /// (<see cref="SpeedRules"/>). Part of <see cref="CombatTuning"/>; the numbers are the groups
    /// <c>attributes</c> and <c>stats</c> of <c>StreamingAssets/combat/formulas.json</c>.
    /// </summary>
    public sealed class StatTuning
    {
        private const int PercentMax = 100;

        // ---- attributes ----

        /// <summary>Attack power per point of strength.</summary>
        public int AttackPowerPerStrength { get; }

        /// <summary>Ranged power per point of agility.</summary>
        public int RangedPowerPerAgility { get; }

        /// <summary>Spell power per point of intelligence.</summary>
        public int SpellPowerPerIntelligence { get; }

        /// <summary>Healing power per point of intelligence.</summary>
        public int HealingPowerPerIntelligence { get; }

        /// <summary>Healing power per point of willpower.</summary>
        public int HealingPowerPerWillpower { get; }

        /// <summary>Maximum mana of a player per point of willpower.</summary>
        public int ManaPerWillpower { get; }

        /// <summary>Willpower points that give 1 Meditate (mana regeneration stat).</summary>
        public int WillpowerPerMeditatePoint { get; }

        /// <summary>Maximum health of a player per point of fortitude.</summary>
        public int HealthPerFortitude { get; }

        /// <summary>Fortitude points that give 1 Regeneration (health regeneration stat).</summary>
        public int FortitudePerRegenerationPoint { get; }

        /// <summary>Courage points that give 1 % chance to resist a hostile crowd-control mechanic.</summary>
        public int CouragePerMechanicResistPercent { get; }

        /// <summary>Upper bound of the mechanic resist chance in percent.</summary>
        public int MaxMechanicResistPercent { get; }

        /// <summary>Courage points that give 1 resistance against every magic school.</summary>
        public int CouragePerResistAllPoint { get; }

        // ---- stats ----

        /// <summary>Cast speed never shortens a cast below this many milliseconds (shorter casts keep their time).</summary>
        public int MinHastedCastTimeMs { get; }

        /// <summary>Upper bound of the cooldown reduction in percent.</summary>
        public int MaxCooldownReductionPercent { get; }

        /// <summary>Upper bound of the movement speed bonus from the MoveSpeed stat in percent.</summary>
        public int MaxMoveSpeedBonusPercent { get; }

        /// <summary>
        /// Divisor of the magic find rule: the weight of gear quality q (3 and above) is multiplied by
        /// <c>1 + MagicFind/100 * (q - 2) / divisor</c>.
        /// </summary>
        public float MagicFindQualityDivisor { get; }

        /// <summary>Reads the stat groups from <paramref name="source"/>; missing keys keep the default.</summary>
        internal StatTuning(TuningJson source)
        {
            AttackPowerPerStrength = source.Int("attributes", "attack_power_per_strength", 1, 0);
            RangedPowerPerAgility = source.Int("attributes", "ranged_power_per_agility", 1, 0);
            SpellPowerPerIntelligence = source.Int("attributes", "spell_power_per_intelligence", 1, 0);
            HealingPowerPerIntelligence = source.Int("attributes", "healing_power_per_intelligence", 1, 0);
            HealingPowerPerWillpower = source.Int("attributes", "healing_power_per_willpower", 2, 0);
            ManaPerWillpower = source.Int("attributes", "mana_per_willpower", 4, 0);
            WillpowerPerMeditatePoint = source.Int("attributes", "willpower_per_meditate_point", 2, 1);
            HealthPerFortitude = source.Int("attributes", "health_per_fortitude", 6, 0);
            FortitudePerRegenerationPoint = source.Int("attributes", "fortitude_per_regeneration_point", 2, 1);
            CouragePerMechanicResistPercent = source.Int("attributes", "courage_per_mechanic_resist_percent", 10, 1);
            MaxMechanicResistPercent = source.Int("attributes", "max_mechanic_resist_percent", 50, 0, PercentMax);
            CouragePerResistAllPoint = source.Int("attributes", "courage_per_resist_all_point", 5, 1);

            MinHastedCastTimeMs = source.Int("stats", "min_hasted_cast_time_ms", 250, 0);
            MaxCooldownReductionPercent = source.Int("stats", "max_cooldown_reduction_percent", 40, 0, PercentMax);
            MaxMoveSpeedBonusPercent = source.Int("stats", "max_move_speed_bonus_percent", 50, 0);
            MagicFindQualityDivisor = source.PositiveFloat("stats", "magic_find_quality_divisor", 4f);
        }
    }
}
