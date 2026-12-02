using System;
using System.Collections.Generic;
using Newtonsoft.Json;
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

        /// <summary>Factor on health and mana per level of the class.</summary>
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

    /// <summary>An item a new character of a class starts with.</summary>
    public readonly struct StartingItem
    {
        /// <summary>Entry of the item template.</summary>
        public int Item { get; }

        /// <summary>Number of pieces.</summary>
        public int Count { get; }

        /// <summary>Creates a starting item.</summary>
        public StartingItem(int item, int count)
        {
            Item = item;
            Count = count;
        }
    }

    /// <summary>A starting archetype from <c>progression/classes.json</c>.</summary>
    public sealed class ClassArchetype
    {
        private readonly int[] m_Stats;

        /// <summary>Id of the class (1 Paladin, 2 Mage, 3 Ranger, 4 Bishop).</summary>
        public int Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Base maximum health per level, before the vitals factor of the level.</summary>
        public int HealthPerLevel { get; }

        /// <summary>Base maximum mana per level, before the vitals factor of the level.</summary>
        public int ManaPerLevel { get; }

        /// <summary>Abilities a new character of the class knows at rank 1.</summary>
        public IReadOnlyList<int> StartingSpells { get; }

        /// <summary>Items a new character of the class starts with.</summary>
        public IReadOnlyList<StartingItem> StartingItems { get; }

        /// <summary>Creates an archetype.</summary>
        /// <param name="stats">Base primary stats indexed by <see cref="PrimaryStat"/>.</param>
        public ClassArchetype(int id, string name, int healthPerLevel, int manaPerLevel, int[] stats,
            IReadOnlyList<int> startingSpells, IReadOnlyList<StartingItem> startingItems)
        {
            Id = id;
            Name = name ?? string.Empty;
            HealthPerLevel = healthPerLevel;
            ManaPerLevel = manaPerLevel;
            m_Stats = stats;
            StartingSpells = startingSpells;
            StartingItems = startingItems;
        }

        /// <summary>Base value of <paramref name="stat"/>; the same at every level.</summary>
        /// <param name="stat">Primary stat.</param>
        public int GetStat(PrimaryStat stat) => m_Stats[(int)stat];
    }

    /// <summary>
    /// Level table and class archetypes of <c>StreamingAssets/progression</c>. Without files the
    /// table has a single level and no class, so a character neither levels nor changes its values.
    /// </summary>
    public sealed class ProgressionTables
    {
        private static ProgressionTables s_Current;

        private readonly LevelRow[] m_Levels;
        private readonly ClassArchetype[] m_Classes;

        /// <summary>Tables without data: one level, no class.</summary>
        public static ProgressionTables Empty { get; } =
            new(new[] { new LevelRow(1, 0, 0, string.Empty, 1f) }, Array.Empty<ClassArchetype>());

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

        /// <summary>All class archetypes in file order.</summary>
        public IReadOnlyList<ClassArchetype> Classes => m_Classes;

        private ProgressionTables(LevelRow[] levels, ClassArchetype[] classes)
        {
            m_Levels = levels;
            m_Classes = classes;
        }

        /// <summary>Row of <paramref name="level"/>, clamped to 1..<see cref="MaxLevel"/>.</summary>
        /// <param name="level">Character or NPC level.</param>
        public LevelRow GetLevel(int level)
        {
            return m_Levels[Math.Clamp(level, 1, m_Levels.Length) - 1];
        }

        /// <summary>Class with <paramref name="classId"/>, or <c>null</c>.</summary>
        /// <param name="classId">Id of the class.</param>
        public ClassArchetype FindClass(int classId)
        {
            for (int index = 0; index < m_Classes.Length; index++)
            {
                if (m_Classes[index].Id == classId)
                {
                    return m_Classes[index];
                }
            }
            return null;
        }

        /// <summary>Base maximum health: <c>health_per_level x level x vitals_factor</c>, rounded.</summary>
        /// <param name="archetype">Class of the character.</param>
        /// <param name="level">Character level.</param>
        public int MaxHealth(ClassArchetype archetype, int level)
        {
            return ScaleVital(archetype.HealthPerLevel, level);
        }

        /// <summary>Base maximum mana: <c>mana_per_level x level x vitals_factor</c>, rounded.</summary>
        /// <param name="archetype">Class of the character.</param>
        /// <param name="level">Character level.</param>
        public int MaxMana(ClassArchetype archetype, int level)
        {
            return ScaleVital(archetype.ManaPerLevel, level);
        }

        /// <summary>Base values of a character: vitals from class and level, primary stats plus spent points.</summary>
        /// <param name="archetype">Class of the character.</param>
        /// <param name="level">Character level.</param>
        /// <param name="progress">Source of the spent stat points; <c>null</c> counts none.</param>
        public PlayerBaseValues BaseValues(ClassArchetype archetype, int level, CharacterProgress progress)
        {
            return new PlayerBaseValues(
                MaxHealth(archetype, level),
                MaxMana(archetype, level),
                StatWithPoints(archetype, progress, PrimaryStat.Strength),
                StatWithPoints(archetype, progress, PrimaryStat.Agility),
                StatWithPoints(archetype, progress, PrimaryStat.Willpower),
                StatWithPoints(archetype, progress, PrimaryStat.Intelligence),
                StatWithPoints(archetype, progress, PrimaryStat.Courage));
        }

        private static int StatWithPoints(ClassArchetype archetype, CharacterProgress progress, PrimaryStat stat)
        {
            return archetype.GetStat(stat) + (progress != null ? progress.GetSpentPoints(stat) : 0);
        }

        private int ScaleVital(int perLevel, int level)
        {
            LevelRow row = GetLevel(level);
            return (int)Math.Round((double)perLevel * row.Level * row.VitalsFactor, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Parses both documents. A broken document or row is reported through
        /// <paramref name="warn"/>; broken levels fall back to <see cref="Empty"/>, a broken class is skipped.
        /// </summary>
        /// <param name="levelsJson">Text of <c>progression/levels.json</c>; may be <c>null</c>.</param>
        /// <param name="classesJson">Text of <c>progression/classes.json</c>; may be <c>null</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static ProgressionTables FromJson(string levelsJson, string classesJson, Action<string> warn)
        {
            LevelRow[] levels = ParseLevels(ReadArray(levelsJson, "levels", warn), warn) ?? Empty.m_Levels;
            ClassArchetype[] classes = ParseClasses(ReadArray(classesJson, "classes", warn), warn);
            return new ProgressionTables(levels, classes);
        }

        private static JArray ReadArray(string json, string key, Action<string> warn)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            try
            {
                if (JToken.Parse(json) is JObject root && root[key] is JArray array)
                {
                    return array;
                }
                warn?.Invoke($"{key}: the document must be an object with a '{key}' list");
            }
            catch (JsonException exception)
            {
                warn?.Invoke($"{key}: invalid JSON ({exception.Message})");
            }
            return null;
        }

        private static LevelRow[] ParseLevels(JArray rows, Action<string> warn)
        {
            if (rows == null || rows.Count == 0)
            {
                return null;
            }
            LevelRow[] levels = new LevelRow[rows.Count];
            for (int index = 0; index < levels.Length; index++)
            {
                int expectedLevel = index + 1;
                if (rows[index] is not JObject row
                    || !TryInt(row, "level", expectedLevel, expectedLevel, out _)
                    || !TryInt(row, "exp", 1, int.MaxValue, out int experience)
                    || !TryInt(row, "kill_exp", 0, int.MaxValue, out int killExperience)
                    || !TryPositiveNumber(row, "vitals_factor", out float vitalsFactor))
                {
                    warn?.Invoke($"levels: row {expectedLevel} is invalid (level must be {expectedLevel}, exp >= 1, kill_exp >= 0, vitals_factor > 0); no level table is active");
                    return null;
                }
                levels[index] = new LevelRow(expectedLevel, experience, killExperience, (string)row["title"], vitalsFactor);
            }
            return levels;
        }

        private static ClassArchetype[] ParseClasses(JArray rows, Action<string> warn)
        {
            if (rows == null)
            {
                return Array.Empty<ClassArchetype>();
            }
            List<ClassArchetype> classes = new(rows.Count);
            for (int index = 0; index < rows.Count; index++)
            {
                ClassArchetype archetype = rows[index] is JObject row ? ParseClass(row) : null;
                if (archetype == null)
                {
                    warn?.Invoke($"classes: entry {index + 1} is invalid and is skipped");
                    continue;
                }
                classes.Add(archetype);
            }
            return classes.ToArray();
        }

        private static ClassArchetype ParseClass(JObject row)
        {
            if (!TryInt(row, "id", 1, byte.MaxValue, out int id)
                || !TryInt(row, "health_per_level", 1, int.MaxValue, out int healthPerLevel)
                || !TryInt(row, "mana_per_level", 0, int.MaxValue, out int manaPerLevel)
                || row["stats"] is not JObject statsObject)
            {
                return null;
            }
            int[] stats = new int[PrimaryStats.Count];
            for (int index = 0; index < stats.Length; index++)
            {
                if (!TryInt(statsObject, PrimaryStats.Key((PrimaryStat)index), 0, int.MaxValue, out stats[index]))
                {
                    return null;
                }
            }
            List<int> spells = new();
            if (row["starting_spells"] is JArray spellArray)
            {
                foreach (JToken spell in spellArray)
                {
                    if (spell.Type != JTokenType.Integer || (int)spell <= 0)
                    {
                        return null;
                    }
                    spells.Add((int)spell);
                }
            }
            List<StartingItem> items = new();
            if (row["starting_items"] is JArray itemArray)
            {
                foreach (JToken item in itemArray)
                {
                    if (item is not JObject itemObject
                        || !TryInt(itemObject, "item", 1, int.MaxValue, out int itemEntry)
                        || !TryInt(itemObject, "count", 1, int.MaxValue, out int count))
                    {
                        return null;
                    }
                    items.Add(new StartingItem(itemEntry, count));
                }
            }
            return new ClassArchetype(id, (string)row["name"], healthPerLevel, manaPerLevel, stats, spells, items);
        }

        private static bool TryInt(JObject row, string key, int min, int max, out int value)
        {
            value = 0;
            if (row[key] is not JValue token || token.Type != JTokenType.Integer)
            {
                return false;
            }
            long number = (long)token;
            if (number < min || number > max)
            {
                return false;
            }
            value = (int)number;
            return true;
        }

        private static bool TryPositiveNumber(JObject row, string key, out float value)
        {
            value = 0f;
            if (row[key] is not JValue token || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
            {
                return false;
            }
            value = (float)token;
            return value > 0f && !float.IsInfinity(value);
        }
    }
}
