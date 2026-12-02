using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Defaults and level scaling of NPCs: the values a template leaves open (<c>-1</c> or 0) and
    /// the numbers of the NPC behaviour rules. Immutable; the defaults are the values the code
    /// was written with and <c>StreamingAssets/npc/_scaling.json</c> ships exactly those.
    /// </summary>
    public sealed class NpcTuning
    {
        private static NpcTuning s_Current;

        /// <summary>Settings with the defaults in code; used when no file was loaded.</summary>
        public static NpcTuning Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>
        /// Settings the NPC code reads. The loader assigns the file once at startup; tests assign
        /// their own and restore <see cref="Default"/>. <c>null</c> selects the defaults.
        /// </summary>
        public static NpcTuning Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        // ---- level_scaling ----

        /// <summary>Health of a template without health: this plus <see cref="HealthPerLevel"/> per level.</summary>
        public int HealthBase { get; }

        /// <summary>Health per level of a template without health.</summary>
        public int HealthPerLevel { get; }

        /// <summary>Factor on the derived health of an elite.</summary>
        public int EliteHealthMultiplier { get; }

        /// <summary>Factor on the derived health of a boss.</summary>
        public int BossHealthMultiplier { get; }

        /// <summary>Mana of a caster template without mana: this plus <see cref="ManaPerLevel"/> per level.</summary>
        public int ManaBase { get; }

        /// <summary>Mana per level of a caster template without mana.</summary>
        public int ManaPerLevel { get; }

        /// <summary>Weapon damage of a template without <c>weapon_value</c>.</summary>
        public int DefaultWeaponValue { get; }

        // ---- ranges ----

        /// <summary>Aggro range in map cells of a template without <c>aggro_range</c>.</summary>
        public float AggroRangeCells { get; }

        /// <summary>Melee range in map cells of a template without <c>melee_range</c>.</summary>
        public float MeleeRangeCells { get; }

        /// <summary>Leash range in map cells of a template without <c>leash_range</c>; 0 switches the leash off.</summary>
        public float LeashRangeCells { get; }

        /// <summary>Search range in map cells of a spell slot whose spell has no range.</summary>
        public float SpellFallbackRangeCells { get; }

        /// <summary>Distance in map cells within which idle allies answer a call for help.</summary>
        public float CallForHelpRangeCells { get; }

        /// <summary>How far inside melee range a chasing NPC stops, in map cells.</summary>
        public float ChaseStopMarginCells { get; }

        /// <summary>Share of the spell range at which an approaching ranged NPC stops.</summary>
        public float RangedStopRangeFraction { get; }

        // ---- movement ----

        /// <summary>Walk speed in world units per second of a template without <c>move_speed</c>.</summary>
        public float WalkSpeed { get; }

        /// <summary>Run speed in world units per second written to the unit stats.</summary>
        public float RunSpeed { get; }

        /// <summary>Factor on the walk speed while an NPC evades back home.</summary>
        public float EvadeSpeedMultiplier { get; }

        // ---- attack ----

        /// <summary>Milliseconds between two melee swings of a template without <c>melee_speed</c>.</summary>
        public float DefaultMeleeIntervalMs { get; }

        /// <summary>Lower bound of the melee swing interval in seconds.</summary>
        public float MinMeleeIntervalSeconds { get; }

        /// <summary>Seconds between two shots with a ranged weapon of a template without <c>ranged_speed</c>.</summary>
        public float RangedWeaponIntervalSeconds { get; }

        /// <summary>Global cooldown of NPC spells in seconds; also the cadence of a caster's basic attack without <c>ranged_speed</c>.</summary>
        public float GlobalCooldownSeconds { get; }

        /// <summary>Seconds without auto-attacks after an NPC cast a spell, while its cast pose plays.</summary>
        public float CastPoseAttackLockSeconds { get; }

        // ---- spells ----

        /// <summary>Shortest time in seconds between two rolls of one spell slot.</summary>
        public float MinSpellSlotIntervalSeconds { get; }

        // ---- threat ----

        /// <summary>Effective healing that causes 1 threat (rounded up); 2 means half of the heal.</summary>
        public int HealPerThreatPoint { get; }

        // ---- wander ----

        /// <summary>Shortest pause between two walks in seconds.</summary>
        public float WanderMinPauseSeconds { get; }

        /// <summary>Longest pause between two walks in seconds.</summary>
        public float WanderMaxPauseSeconds { get; }

        /// <summary>A walk that takes this many times its straight-line time is given up.</summary>
        public float WanderGiveUpTravelTimeFactor { get; }

        /// <summary>Extra seconds on top of the give-up factor, for very short walks.</summary>
        public float WanderGiveUpMarginSeconds { get; }

        // ---- corpse ----

        /// <summary>Seconds a corpse stays visible after its death animation.</summary>
        public float CorpseVisibleSeconds { get; }

        /// <summary>
        /// Health a template without health gets at <paramref name="level"/>:
        /// <c>base + level * per_level</c>, times the elite and the boss factor.
        /// </summary>
        /// <param name="level">Level of the NPC.</param>
        /// <param name="isElite">Whether the template is an elite.</param>
        /// <param name="isBoss">Whether the template is a boss.</param>
        public int DerivedHealth(int level, bool isElite, bool isBoss)
        {
            int health = HealthBase + level * HealthPerLevel;
            if (isElite) { health *= EliteHealthMultiplier; }
            if (isBoss) { health *= BossHealthMultiplier; }
            return health;
        }

        /// <summary>Mana a caster template without mana gets at <paramref name="level"/>.</summary>
        /// <param name="level">Level of the NPC.</param>
        public int DerivedMana(int level)
        {
            return ManaBase + level * ManaPerLevel;
        }

        /// <summary>
        /// Reads the settings from <paramref name="json"/>, reports missing, invalid and unknown
        /// keys through <paramref name="warn"/> and keeps the default for each of them.
        /// </summary>
        /// <param name="json">Text of <c>npc/_scaling.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static NpcTuning FromJson(string json, System.Action<string> warn)
        {
            TuningJson source = TuningJson.Parse(json, warn);
            if (source == null)
            {
                return Default;
            }
            NpcTuning tuning = new(source);
            source.WarnUnknownKeys();
            return tuning;
        }

        private NpcTuning(TuningJson source)
        {
            HealthBase = source.Int("level_scaling", "health_base", 50, 0);
            HealthPerLevel = source.Int("level_scaling", "health_per_level", 10, 0);
            EliteHealthMultiplier = source.Int("level_scaling", "elite_health_multiplier", 3, 1);
            BossHealthMultiplier = source.Int("level_scaling", "boss_health_multiplier", 10, 1);
            ManaBase = source.Int("level_scaling", "mana_base", 50, 0);
            ManaPerLevel = source.Int("level_scaling", "mana_per_level", 5, 0);
            DefaultWeaponValue = source.Int("level_scaling", "default_weapon_value", 10, 0);

            AggroRangeCells = source.Float("ranges", "aggro_range_cells", 5f, 0f);
            MeleeRangeCells = source.Float("ranges", "melee_range_cells", 3f, 0f);
            LeashRangeCells = source.Float("ranges", "leash_range_cells", 50f, 0f);
            SpellFallbackRangeCells = source.PositiveFloat("ranges", "spell_fallback_range_cells", 20f);
            CallForHelpRangeCells = source.Float("ranges", "call_for_help_range_cells", 6f, 0f);
            ChaseStopMarginCells = source.Float("ranges", "chase_stop_margin_cells", 0.25f, 0f);
            RangedStopRangeFraction = source.Float("ranges", "ranged_stop_range_fraction", 0.85f, 0f, 1f);

            WalkSpeed = source.Float("movement", "walk_speed_units_per_second", 1.5f, 0f);
            RunSpeed = source.Float("movement", "run_speed_units_per_second", 3f, 0f);
            EvadeSpeedMultiplier = source.Float("movement", "evade_speed_multiplier", 2f, 1f);

            DefaultMeleeIntervalMs = source.PositiveFloat("attack", "default_melee_interval_ms", 2000f);
            MinMeleeIntervalSeconds = source.PositiveFloat("attack", "min_melee_interval_seconds", 0.1f);
            RangedWeaponIntervalSeconds = source.PositiveFloat("attack", "ranged_weapon_interval_seconds", 2f);
            GlobalCooldownSeconds = source.Float("attack", "global_cooldown_seconds", 1.5f, 0f);
            CastPoseAttackLockSeconds = source.Float("attack", "cast_pose_attack_lock_seconds", 0.5f, 0f);

            MinSpellSlotIntervalSeconds = source.PositiveFloat("spells", "min_slot_interval_seconds", 0.1f);

            HealPerThreatPoint = source.Int("threat", "heal_per_threat_point", 2, 1);

            float minPause = source.Float("wander", "min_pause_seconds", NpcWander.MinPauseSeconds, 0f);
            float maxPause = source.Float("wander", "max_pause_seconds", NpcWander.MaxPauseSeconds, 0f);
            if (minPause > maxPause)
            {
                source.Warn("'wander.min_pause_seconds' is above 'wander.max_pause_seconds'; the defaults stay active");
                minPause = NpcWander.MinPauseSeconds;
                maxPause = NpcWander.MaxPauseSeconds;
            }
            WanderMinPauseSeconds = minPause;
            WanderMaxPauseSeconds = maxPause;
            WanderGiveUpTravelTimeFactor = source.Float("wander", "give_up_travel_time_factor", 1.5f, 1f);
            WanderGiveUpMarginSeconds = source.Float("wander", "give_up_margin_seconds", 1f, 0f);

            CorpseVisibleSeconds = source.Float("corpse", "visible_seconds", 30f, 0f);
        }
    }
}
