using Riftstorm.Core.Configuration;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Coefficients of the combat rules (<see cref="CombatFormulas"/>, <see cref="SwingTimerRules"/>,
    /// combat state). Immutable; the defaults are the values the rules were written with and
    /// <c>StreamingAssets/combat/formulas.json</c> ships exactly those. The structure of the
    /// formulas stays in code, only the numbers come from here.
    /// </summary>
    public sealed class CombatTuning
    {
        private const int PercentMax = 100;

        private static CombatTuning s_Current;

        /// <summary>Settings with the defaults in code; used when no file was loaded.</summary>
        public static CombatTuning Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>
        /// Settings the combat rules read. The loader assigns the file once at startup; tests
        /// assign their own and restore <see cref="Default"/>. <c>null</c> selects the defaults.
        /// </summary>
        public static CombatTuning Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        // ---- level_difference ----

        /// <summary>Largest level deficit of the attacker that hit, crit, resist and glancing count.</summary>
        public int MaxCountedLevelDeficit { get; }

        // ---- hit ----

        /// <summary>Hit chance in percent against a target of the same or a lower level.</summary>
        public int HitBaseChancePercent { get; }

        /// <summary>Hit chance in percent lost per level the attacker is below the target.</summary>
        public int HitMissPercentPerLevelDeficit { get; }

        /// <summary>Weapon skill points that give 1 % hit chance.</summary>
        public int HitWeaponSkillPerPercent { get; }

        /// <summary>Lower bound of the hit chance in percent.</summary>
        public int HitMinChancePercent { get; }

        /// <summary>Upper bound of the hit chance in percent.</summary>
        public int HitMaxChancePercent { get; }

        // ---- critical ----

        /// <summary>Crit chance in percent before ratings; also the base of heal crits.</summary>
        public int CritBaseChancePercent { get; }

        /// <summary>Crit chance in percent lost per level the attacker is below the target.</summary>
        public int CritPenaltyPercentPerLevelDeficit { get; }

        /// <summary>Strength points that give 1 % melee crit chance.</summary>
        public int StrengthPerMeleeCritPercent { get; }

        /// <summary>Agility points that give 1 % ranged crit chance.</summary>
        public int AgilityPerRangedCritPercent { get; }

        /// <summary>Intelligence points that give 1 % spell crit chance.</summary>
        public int IntelligencePerSpellCritPercent { get; }

        // ---- dodge ----

        /// <summary>Dodge chance in percent before agility and ratings.</summary>
        public int DodgeBaseChancePercent { get; }

        /// <summary>Agility points that give 1 % dodge chance.</summary>
        public int DodgeAgilityPerPercent { get; }

        /// <summary>Upper bound of the dodge chance in percent.</summary>
        public int DodgeMaxChancePercent { get; }

        // ---- parry ----

        /// <summary>Parry chance in percent of a unit that carries a weapon, before ratings.</summary>
        public int ParryBaseChancePercent { get; }

        /// <summary>Courage points that give 1 % parry chance.</summary>
        public int ParryCouragePerPercent { get; }

        /// <summary>Upper bound of the parry chance in percent.</summary>
        public int ParryMaxChancePercent { get; }

        // ---- block ----

        /// <summary>Shield skill points that give 1 % block chance.</summary>
        public int BlockShieldSkillPerPercent { get; }

        /// <summary>Fortitude points that give 1 % block chance.</summary>
        public int BlockFortitudePerPercent { get; }

        /// <summary>Upper bound of the block chance in percent.</summary>
        public int BlockMaxChancePercent { get; }

        // ---- glancing ----

        /// <summary>Level deficit of the attacker up to which no blow glances.</summary>
        public int GlancingFreeLevelDeficit { get; }

        /// <summary>Glancing chance in percent per level of deficit beyond the free ones.</summary>
        public int GlancingChancePercentPerLevel { get; }

        // ---- resist ----

        /// <summary>Partial resist chance in percent per level the caster is below the target.</summary>
        public int ResistChancePercentPerLevelDeficit { get; }

        /// <summary>School resistance points that give 1 % partial resist chance.</summary>
        public int ResistResistancePerChancePercent { get; }

        /// <summary>Upper bound of the partial resist chance in percent.</summary>
        public int ResistMaxChancePercent { get; }

        // ---- mitigation ----

        /// <summary>Level-independent part of the constant in <c>armor / (armor + base + per level * attacker level)</c>.</summary>
        public float ArmorConstantBase { get; }

        /// <summary>Part of the armor constant per attacker level.</summary>
        public float ArmorConstantPerLevel { get; }

        /// <summary>Upper bound of the damage reduction by armor in percent.</summary>
        public int MaxArmorReductionPercent { get; }

        /// <summary>Constant in <c>resist / (resist + constant)</c>; this much resistance halves magic damage.</summary>
        public float ResistConstant { get; }

        /// <summary>Upper bound of the damage reduction by resistance in percent.</summary>
        public int MaxResistReductionPercent { get; }

        // ---- damage ----

        /// <summary>Spread around the base damage as a fraction (0.1 = ±10 %) when the spell names none.</summary>
        public float DamageVarianceFraction { get; }

        /// <summary>Smallest damage a hit that lands can deal.</summary>
        public int MinDamage { get; }

        /// <summary>Attack power that adds 1 damage to physical hits.</summary>
        public int AttackPowerPerDamagePoint { get; }

        /// <summary>Ranged power that adds 1 damage to hits with a ranged weapon.</summary>
        public int RangedPowerPerDamagePoint { get; }

        /// <summary>Spell power that adds 1 damage to magic spells.</summary>
        public int SpellPowerPerDamagePoint { get; }

        // ---- healing ----

        /// <summary>Spread around the base heal as a fraction (0.05 = ±5 %) when the spell names none.</summary>
        public float HealVarianceFraction { get; }

        /// <summary>Healing power that adds 1 healing.</summary>
        public int HealingPowerPerHealingPoint { get; }

        /// <summary>Willpower points that give 1 % heal crit chance.</summary>
        public int WillpowerPerHealCritPercent { get; }

        // ---- multipliers ----

        /// <summary>Damage and healing factor of a critical hit.</summary>
        public float CritMultiplier { get; }

        /// <summary>Damage factor of a glancing blow.</summary>
        public float GlancingMultiplier { get; }

        /// <summary>Damage factor of a blocked hit.</summary>
        public float BlockMultiplier { get; }

        /// <summary>Damage factor of a partially resisted spell.</summary>
        public float PartialResistMultiplier { get; }

        // ---- combat_state ----

        /// <summary>Seconds a player stays in combat after the last combat action.</summary>
        public float CombatStateDurationSeconds { get; }

        // ---- swing_timer ----

        /// <summary>Auto-attack interval in milliseconds without a usable weapon.</summary>
        public int SwingFallbackIntervalMs { get; }

        /// <summary>Lower bound of the auto-attack interval in milliseconds.</summary>
        public int SwingMinIntervalMs { get; }

        /// <summary>Smallest attack speed factor; bounds the interval under slows of -100 % and more.</summary>
        public float SwingMinSpeedFactor { get; }

        // ---- attributes, stats ----

        /// <summary>Coefficients of the stat model (groups <c>attributes</c> and <c>stats</c>).</summary>
        public StatTuning Stats { get; }

        /// <summary>
        /// Reads the settings from <paramref name="json"/>, reports missing, invalid and unknown
        /// keys through <paramref name="warn"/> and keeps the default for each of them.
        /// </summary>
        /// <param name="json">Text of <c>combat/formulas.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static CombatTuning FromJson(string json, System.Action<string> warn)
        {
            TuningJson source = TuningJson.Parse(json, warn);
            if (source == null)
            {
                return Default;
            }
            CombatTuning tuning = new(source);
            source.WarnUnknownKeys();
            return tuning;
        }

        private CombatTuning(TuningJson source)
        {
            MaxCountedLevelDeficit = source.Int("level_difference", "max_counted_level_deficit", 10, 0);

            HitBaseChancePercent = source.Int("hit", "base_chance_percent", 95, 0, PercentMax);
            HitMissPercentPerLevelDeficit = source.Int("hit", "miss_percent_per_level_deficit", 5, 0, PercentMax);
            HitWeaponSkillPerPercent = source.Int("hit", "weapon_skill_per_hit_percent", 25, 1);
            int hitMin = source.Int("hit", "min_chance_percent", 1, 0, PercentMax);
            int hitMax = source.Int("hit", "max_chance_percent", 100, 0, PercentMax);
            if (hitMin > hitMax)
            {
                source.Warn("'hit.min_chance_percent' is above 'hit.max_chance_percent'; the defaults 1 and 100 stay active");
                hitMin = 1;
                hitMax = 100;
            }
            HitMinChancePercent = hitMin;
            HitMaxChancePercent = hitMax;

            CritBaseChancePercent = source.Int("critical", "base_chance_percent", 5, 0, PercentMax);
            CritPenaltyPercentPerLevelDeficit = source.Int("critical", "penalty_percent_per_level_deficit", 2, 0, PercentMax);
            StrengthPerMeleeCritPercent = source.Int("critical", "strength_per_melee_crit_percent", 20, 1);
            AgilityPerRangedCritPercent = source.Int("critical", "agility_per_ranged_crit_percent", 53, 1);
            IntelligencePerSpellCritPercent = source.Int("critical", "intelligence_per_spell_crit_percent", 30, 1);

            DodgeBaseChancePercent = source.Int("dodge", "base_chance_percent", 5, 0, PercentMax);
            DodgeAgilityPerPercent = source.Int("dodge", "agility_per_dodge_percent", 20, 1);
            DodgeMaxChancePercent = source.Int("dodge", "max_chance_percent", 75, 0, PercentMax);

            ParryBaseChancePercent = source.Int("parry", "base_chance_percent", 5, 0, PercentMax);
            ParryCouragePerPercent = source.Int("parry", "courage_per_parry_percent", 30, 1);
            ParryMaxChancePercent = source.Int("parry", "max_chance_percent", 75, 0, PercentMax);

            BlockShieldSkillPerPercent = source.Int("block", "shield_skill_per_block_percent", 5, 1);
            BlockFortitudePerPercent = source.Int("block", "fortitude_per_block_percent", 30, 1);
            BlockMaxChancePercent = source.Int("block", "max_chance_percent", 75, 0, PercentMax);

            GlancingFreeLevelDeficit = source.Int("glancing", "level_deficit_without_glancing", 2, 0);
            GlancingChancePercentPerLevel = source.Int("glancing", "chance_percent_per_level_beyond", 10, 0, PercentMax);

            ResistChancePercentPerLevelDeficit = source.Int("resist", "chance_percent_per_level_deficit", 3, 0, PercentMax);
            ResistResistancePerChancePercent = source.Int("resist", "resistance_per_resist_chance_percent", 10, 1);
            ResistMaxChancePercent = source.Int("resist", "max_chance_percent", 75, 0, PercentMax);

            ArmorConstantBase = source.Float("mitigation", "armor_constant_base", 40f, 0f);
            ArmorConstantPerLevel = source.PositiveFloat("mitigation", "armor_constant_per_level", 15f);
            MaxArmorReductionPercent = source.Int("mitigation", "max_armor_reduction_percent", 75, 0, PercentMax);
            ResistConstant = source.PositiveFloat("mitigation", "resist_constant", 100f);
            MaxResistReductionPercent = source.Int("mitigation", "max_resist_reduction_percent", 75, 0, PercentMax);

            DamageVarianceFraction = source.Float("damage", "variance_fraction", 0.10f, 0f, 1f);
            MinDamage = source.Int("damage", "min_damage", 1, 0);
            AttackPowerPerDamagePoint = source.Int("damage", "attack_power_per_damage_point", 10, 1);
            RangedPowerPerDamagePoint = source.Int("damage", "ranged_power_per_damage_point", 14, 1);
            SpellPowerPerDamagePoint = source.Int("damage", "spell_power_per_damage_point", 20, 1);

            HealVarianceFraction = source.Float("healing", "variance_fraction", 0.05f, 0f, 1f);
            HealingPowerPerHealingPoint = source.Int("healing", "healing_power_per_healing_point", 30, 1);
            WillpowerPerHealCritPercent = source.Int("healing", "willpower_per_heal_crit_percent", 40, 1);

            CritMultiplier = source.Float("multipliers", "critical", 2f, 0f);
            GlancingMultiplier = source.Float("multipliers", "glancing", 0.7f, 0f);
            BlockMultiplier = source.Float("multipliers", "block", 0.7f, 0f);
            PartialResistMultiplier = source.Float("multipliers", "partial_resist", 0.5f, 0f);

            CombatStateDurationSeconds = source.Float("combat_state", "duration_seconds", 6f, 0f);

            SwingFallbackIntervalMs = source.Int("swing_timer", "fallback_interval_ms", 2000, 1);
            SwingMinIntervalMs = source.Int("swing_timer", "min_interval_ms", 500, 1);
            SwingMinSpeedFactor = source.PositiveFloat("swing_timer", "min_speed_factor", 0.1f);

            Stats = new StatTuning(source);
        }
    }
}
