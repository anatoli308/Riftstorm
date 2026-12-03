using System;
using System.Collections.Generic;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>
    /// Rules of character progression: points per level, experience for kills and regeneration.
    /// Immutable; the defaults are the values <c>StreamingAssets/progression/rules.json</c> ships.
    /// </summary>
    public sealed class ProgressionRules
    {
        /// <summary>
        /// Technical ceiling of every spell rank: limits the global maximum (<see cref="MaxSpellRank"/>)
        /// and the <c>max_rank</c> of a single spell.
        /// </summary>
        public const int HighestSupportedSpellRank = 100;

        private static readonly string[] s_DefaultSpendableStats = { "strength", "agility", "willpower", "intelligence", "courage", "fortitude" };
        private static readonly int[] s_DefaultAlwaysKnownSpells = { 81, 82, 245, 273 };
        private static ProgressionRules s_Current;

        private readonly bool[] m_Spendable = new bool[PrimaryStats.Count];
        private readonly int[] m_AlwaysKnownSpells;

        /// <summary>Rules with the defaults in code; used when no file was loaded.</summary>
        public static ProgressionRules Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>
        /// Rules the progression code reads. The loader assigns the file once at startup; tests
        /// assign their own and restore <see cref="Default"/>. <c>null</c> selects the defaults.
        /// </summary>
        public static ProgressionRules Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        // ---- points ----

        /// <summary>Stat points granted for every level gained.</summary>
        public int StatPointsPerLevel { get; }

        /// <summary>Skill points granted for every level gained.</summary>
        public int SkillPointsPerLevel { get; }

        /// <summary>Talent points granted for every level gained.</summary>
        public int TalentPointsPerLevel { get; }

        /// <summary>Talent points of a new character.</summary>
        public int StartingTalentPoints { get; }

        /// <summary>Highest rank of an ability without an own <c>max_rank</c>.</summary>
        public int MaxSpellRank { get; }

        /// <summary>Rank steps of abilities without own <c>rank_*</c> keys.</summary>
        public RankScalingRules RankScaling { get; }

        /// <summary>Abilities every character knows at rank 1.</summary>
        public IReadOnlyList<int> AlwaysKnownSpells => m_AlwaysKnownSpells;

        // ---- experience ----

        /// <summary>An NPC this many levels below the player (or more) gives no experience.</summary>
        public int GreyLevelDifference { get; }

        /// <summary>Share of the experience lost per level the NPC is below the player.</summary>
        public float PenaltyPerLevelBelow { get; }

        /// <summary>Smallest level multiplier of an NPC that still gives experience.</summary>
        public float MinMultiplier { get; }

        /// <summary>Share of the experience gained per level the NPC is above the player.</summary>
        public float BonusPerLevelAbove { get; }

        /// <summary>Largest level multiplier.</summary>
        public float MaxBonusMultiplier { get; }

        /// <summary>Factor on the experience of an elite.</summary>
        public float EliteMultiplier { get; }

        /// <summary>Factor on the experience of a boss.</summary>
        public float BossMultiplier { get; }

        /// <summary>Distance to the dead NPC in map cells within which a participant shares the experience.</summary>
        public float ShareRangeCells { get; }

        // ---- regeneration ----

        /// <summary>Seconds between two regeneration ticks.</summary>
        public float RegenerationTickSeconds { get; }

        /// <summary>In combat a player regains Regeneration divided by this per tick.</summary>
        public float InCombatHealthStatDivisor { get; }

        /// <summary>In combat a player regains Meditate divided by this per tick.</summary>
        public float InCombatManaStatDivisor { get; }

        /// <summary>Out of combat a player regains this percentage of maximum health per tick.</summary>
        public float OutOfCombatHealthPercent { get; }

        /// <summary>Out of combat a player regains this percentage of maximum mana per tick.</summary>
        public float OutOfCombatManaPercent { get; }

        /// <summary>Out of combat Regeneration and Meditate are divided by this and added to the tick.</summary>
        public float OutOfCombatStatDivisor { get; }

        /// <summary>In combat an NPC regains this percentage of maximum mana per tick.</summary>
        public float NpcInCombatManaPercent { get; }

        /// <summary>True when a stat point may be spent on <paramref name="stat"/>.</summary>
        /// <param name="stat">Primary stat.</param>
        public bool IsSpendable(PrimaryStat stat)
        {
            return PrimaryStats.IsDefined((int)stat) && m_Spendable[(int)stat];
        }

        /// <summary>
        /// Highest rank of a spell with the template value <paramref name="maxRank"/>: its own value, which
        /// may lie above <see cref="MaxSpellRank"/>, up to <see cref="HighestSupportedSpellRank"/>;
        /// 0 = <see cref="MaxSpellRank"/>.
        /// </summary>
        /// <param name="maxRank">Value of <c>max_rank</c> of the spell.</param>
        public int HighestRank(int maxRank)
        {
            return maxRank > 0 ? Math.Min(maxRank, HighestSupportedSpellRank) : MaxSpellRank;
        }

        /// <summary>
        /// Reads the rules from <paramref name="json"/>, reports missing, invalid and unknown keys
        /// through <paramref name="warn"/> and keeps the default for each of them.
        /// </summary>
        /// <param name="json">Text of <c>progression/rules.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static ProgressionRules FromJson(string json, Action<string> warn)
        {
            TuningJson source = TuningJson.Parse(json, warn);
            if (source == null)
            {
                return Default;
            }
            ProgressionRules rules = new(source);
            source.WarnUnknownKeys();
            return rules;
        }

        private ProgressionRules(TuningJson source)
        {
            const string root = TuningJson.RootGroup;
            StatPointsPerLevel = source.Int(root, "stat_points_per_level", 5, 0);
            SkillPointsPerLevel = source.Int(root, "skill_points_per_level", 1, 0);
            TalentPointsPerLevel = source.Int(root, "talent_points_per_level", 1, 0);
            StartingTalentPoints = source.Int(root, "starting_talent_points", 0, 0);
            MaxSpellRank = source.Int(root, "max_spell_rank", 10, 1, HighestSupportedSpellRank);
            ReadSpendableStats(source);
            m_AlwaysKnownSpells = source.IntList(root, "always_known_spells", s_DefaultAlwaysKnownSpells, 1);
            RankScaling = new RankScalingRules(source);

            GreyLevelDifference = source.Int("experience", "grey_level_difference", 10, 1);
            PenaltyPerLevelBelow = source.Float("experience", "penalty_per_level_below", 0.1f, 0f);
            MinMultiplier = source.Float("experience", "min_multiplier", 0.1f, 0f, 1f);
            BonusPerLevelAbove = source.Float("experience", "bonus_per_level_above", 0.1f, 0f);
            MaxBonusMultiplier = source.Float("experience", "max_bonus_multiplier", 1.5f, 1f);
            EliteMultiplier = source.Float("experience", "elite_multiplier", 2f, 0f);
            BossMultiplier = source.Float("experience", "boss_multiplier", 5f, 0f);
            ShareRangeCells = source.Float("experience", "share_range_cells", 40f, 0f);

            RegenerationTickSeconds = source.PositiveFloat("regeneration", "tick_seconds", 5f);
            InCombatHealthStatDivisor = source.PositiveFloat("regeneration", "in_combat_health_stat_divisor", 10f);
            InCombatManaStatDivisor = source.PositiveFloat("regeneration", "in_combat_mana_stat_divisor", 10f);
            OutOfCombatHealthPercent = source.Float("regeneration", "out_of_combat_health_percent", 5f, 0f, 100f);
            OutOfCombatManaPercent = source.Float("regeneration", "out_of_combat_mana_percent", 5f, 0f, 100f);
            OutOfCombatStatDivisor = source.PositiveFloat("regeneration", "out_of_combat_stat_divisor", 2f);
            NpcInCombatManaPercent = source.Float("regeneration", "npc_in_combat_mana_percent", 5f, 0f, 100f);
        }

        private void ReadSpendableStats(TuningJson source)
        {
            string[] keys = source.StringList(TuningJson.RootGroup, "spendable_stats", s_DefaultSpendableStats);
            for (int index = 0; index < keys.Length; index++)
            {
                if (PrimaryStats.TryParse(keys[index], out PrimaryStat stat))
                {
                    m_Spendable[(int)stat] = true;
                }
                else
                {
                    source.Warn($"unknown stat '{keys[index]}' in 'spendable_stats' is ignored");
                }
            }
        }
    }
}
