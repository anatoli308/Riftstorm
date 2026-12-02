using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>One row of <c>progression/levels.json</c>.</summary>
    public sealed class LevelRow
    {
        /// <summary>Character level of the row (1-based).</summary>
        public int Level { get; }

        /// <summary>Experience needed to reach the next level.</summary>
        public int ExperienceToNext { get; }

        /// <summary>Base experience for killing an NPC of this level.</summary>
        public int KillExperience { get; }

        /// <summary>Rank title of a character of this level; empty at level 1.</summary>
        public string Title { get; }

        /// <summary>Factor on health and mana per level.</summary>
        public float VitalsFactor { get; }

        /// <summary>Creates a level row.</summary>
        public LevelRow(int level, int experienceToNext, int killExperience, string title, float vitalsFactor)
        {
            Level = level;
            ExperienceToNext = experienceToNext;
            KillExperience = killExperience;
            Title = title ?? string.Empty;
            VitalsFactor = vitalsFactor;
        }
    }

    /// <summary>
    /// Level table of <c>StreamingAssets/progression/levels.json</c>. The number of rows is the
    /// highest level; without a file the table has a single level, so a character does not level.
    /// </summary>
    public sealed class ProgressionTables
    {
        /// <summary>Highest level the table may define: the level is replicated as one byte.</summary>
        public const int MaxSupportedLevel = byte.MaxValue;

        private const string LevelsKey = "levels";

        private static ProgressionTables s_Current;

        private readonly LevelRow[] m_Levels;

        /// <summary>Table without data: one level.</summary>
        public static ProgressionTables Empty { get; } = new(new[] { new LevelRow(1, 0, 0, string.Empty, 1f) });

        /// <summary>
        /// Tables the progression code reads. The loader assigns the files once at startup; tests
        /// assign their own and restore the previous value. <c>null</c> selects <see cref="Empty"/>.
        /// </summary>
        public static ProgressionTables Current
        {
            get => s_Current ?? Empty;
            set => s_Current = value;
        }

        /// <summary>Highest level a character can reach.</summary>
        public int MaxLevel => m_Levels.Length;

        /// <summary>All level rows, level 1 first.</summary>
        public IReadOnlyList<LevelRow> Levels => m_Levels;

        private ProgressionTables(LevelRow[] levels)
        {
            m_Levels = levels;
        }

        /// <summary>
        /// Row of <paramref name="level"/>, clamped to 1..<see cref="MaxLevel"/>: an NPC above the
        /// table counts as the last row.
        /// </summary>
        /// <param name="level">Character or NPC level.</param>
        public LevelRow GetLevel(int level)
        {
            return m_Levels[Math.Clamp(level, 1, m_Levels.Length) - 1];
        }

        /// <summary>Base maximum health: <c>health_per_level x level x vitals_factor</c>, rounded.</summary>
        /// <param name="start">Start values of a character.</param>
        /// <param name="level">Character level.</param>
        public int MaxHealth(CharacterStart start, int level)
        {
            return ScaleVital(start.HealthPerLevel, level);
        }

        /// <summary>Base maximum mana: <c>mana_per_level x level x vitals_factor</c>, rounded.</summary>
        /// <param name="start">Start values of a character.</param>
        /// <param name="level">Character level.</param>
        public int MaxMana(CharacterStart start, int level)
        {
            return ScaleVital(start.ManaPerLevel, level);
        }

        /// <summary>Base values of a character: vitals from the level, primary stats plus spent points.</summary>
        /// <param name="start">Start values of a character.</param>
        /// <param name="level">Character level.</param>
        /// <param name="progress">Source of the spent stat points; <c>null</c> counts none.</param>
        public PlayerBaseValues BaseValues(CharacterStart start, int level, CharacterProgress progress)
        {
            return new PlayerBaseValues(
                MaxHealth(start, level),
                MaxMana(start, level),
                StatWithPoints(start, progress, PrimaryStat.Strength),
                StatWithPoints(start, progress, PrimaryStat.Agility),
                StatWithPoints(start, progress, PrimaryStat.Willpower),
                StatWithPoints(start, progress, PrimaryStat.Intelligence),
                StatWithPoints(start, progress, PrimaryStat.Courage),
                StatWithPoints(start, progress, PrimaryStat.Fortitude));
        }

        private static int StatWithPoints(CharacterStart start, CharacterProgress progress, PrimaryStat stat)
        {
            return start.GetStat(stat) + (progress != null ? progress.GetSpentPoints(stat) : 0);
        }

        private int ScaleVital(int perLevel, int level)
        {
            LevelRow row = GetLevel(level);
            return (int)Math.Round((double)perLevel * row.Level * row.VitalsFactor, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Parses the level table. A broken document or row is reported through
        /// <paramref name="warn"/> and falls back to <see cref="Empty"/>; rows beyond
        /// <see cref="MaxSupportedLevel"/> are dropped with a message.
        /// </summary>
        /// <param name="levelsJson">Text of <c>progression/levels.json</c>; may be <c>null</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static ProgressionTables FromJson(string levelsJson, Action<string> warn)
        {
            LevelRow[] levels = ParseLevels(ReadLevelRows(levelsJson, warn), warn) ?? Empty.m_Levels;
            return new ProgressionTables(levels);
        }

        private static JArray ReadLevelRows(string json, Action<string> warn)
        {
            JObject root = ProgressionJson.ReadObject(json, LevelsKey, warn);
            if (root == null)
            {
                return null;
            }
            if (root[LevelsKey] is JArray rows)
            {
                return rows;
            }
            warn?.Invoke($"{LevelsKey}: the document must be an object with a '{LevelsKey}' list");
            return null;
        }

        private static LevelRow[] ParseLevels(JArray rows, Action<string> warn)
        {
            if (rows == null || rows.Count == 0)
            {
                return null;
            }
            if (rows.Count > MaxSupportedLevel)
            {
                warn?.Invoke($"{LevelsKey}: {rows.Count} rows, but a level is replicated as one byte; only the first {MaxSupportedLevel} levels are used");
            }
            LevelRow[] levels = new LevelRow[Math.Min(rows.Count, MaxSupportedLevel)];
            for (int index = 0; index < levels.Length; index++)
            {
                int expectedLevel = index + 1;
                if (rows[index] is not JObject row
                    || !ProgressionJson.TryInt(row, "level", expectedLevel, expectedLevel, out _)
                    || !ProgressionJson.TryInt(row, "exp", 1, int.MaxValue, out int experience)
                    || !ProgressionJson.TryInt(row, "kill_exp", 0, int.MaxValue, out int killExperience)
                    || !ProgressionJson.TryPositiveNumber(row, "vitals_factor", out float vitalsFactor))
                {
                    warn?.Invoke($"{LevelsKey}: row {expectedLevel} is invalid (level must be {expectedLevel}, exp >= 1, kill_exp >= 0, vitals_factor > 0); no level table is active");
                    return null;
                }
                levels[index] = new LevelRow(expectedLevel, experience, killExperience, (string)row["title"], vitalsFactor);
            }
            return levels;
        }
    }
}
