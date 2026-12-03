using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>An item a new character starts with.</summary>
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

    /// <summary>
    /// What every new character starts with (<c>progression/character.json</c>): there are no
    /// classes, a character is shaped by the stat points and abilities its player chooses.
    /// Immutable; <see cref="Default"/> holds the values the shipped file has.
    /// </summary>
    public sealed class CharacterStart
    {
        private const string DocumentName = "character";
        private const int DefaultStat = 5;

        private static CharacterStart s_Current;

        private readonly int[] m_Stats;

        /// <summary>Start values in code; used when the file is missing or broken.</summary>
        public static CharacterStart Default { get; } = new(
            healthPerLevel: 55,
            manaPerLevel: 50,
            stats: new[] { DefaultStat, DefaultStat, DefaultStat, DefaultStat, DefaultStat, DefaultStat },
            startingStatPoints: 25,
            startingSkillPoints: 3,
            startingSpells: Array.Empty<int>(),
            startingItems: new StartingItem[]
            {
                new(16, 1), new(14, 1), new(15, 1), new(13, 1), new(18, 1),
                new(17, 1), new(19, 1), new(23, 1), new(1, 5), new(7, 5), new(100001, 1),
            });

        /// <summary>
        /// Start values the progression code reads. The loader assigns the file once at startup;
        /// tests assign their own and restore the previous value. <c>null</c> selects <see cref="Default"/>.
        /// </summary>
        public static CharacterStart Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>Base maximum health per level, before the vitals factor of the level.</summary>
        public int HealthPerLevel { get; }

        /// <summary>Base maximum mana per level, before the vitals factor of the level.</summary>
        public int ManaPerLevel { get; }

        /// <summary>Unspent stat points of a new level 1 character.</summary>
        public int StartingStatPoints { get; }

        /// <summary>Unspent skill points of a new level 1 character.</summary>
        public int StartingSkillPoints { get; }

        /// <summary>Abilities a new character knows at rank 1 besides the always known ones.</summary>
        public IReadOnlyList<int> StartingSpells { get; }

        /// <summary>Items a new character starts with, in the order they are handed out.</summary>
        public IReadOnlyList<StartingItem> StartingItems { get; }

        /// <summary>Creates the start values.</summary>
        /// <param name="stats">Base primary stats indexed by <see cref="PrimaryStat"/>.</param>
        public CharacterStart(int healthPerLevel, int manaPerLevel, int[] stats, int startingStatPoints,
            int startingSkillPoints, IReadOnlyList<int> startingSpells, IReadOnlyList<StartingItem> startingItems)
        {
            HealthPerLevel = healthPerLevel;
            ManaPerLevel = manaPerLevel;
            m_Stats = stats;
            StartingStatPoints = startingStatPoints;
            StartingSkillPoints = startingSkillPoints;
            StartingSpells = startingSpells;
            StartingItems = startingItems;
        }

        /// <summary>Base value of <paramref name="stat"/> before spent points; the same at every level.</summary>
        /// <param name="stat">Primary stat.</param>
        public int GetStat(PrimaryStat stat) => m_Stats[(int)stat];

        /// <summary>One line for the character creation, e.g. <c>"25 stat points and 3 skill points to spend"</c>.</summary>
        public string SummaryLine()
        {
            StringBuilder text = new();
            text.Append(StartingStatPoints).Append(StartingStatPoints == 1 ? " stat point and " : " stat points and ")
                .Append(StartingSkillPoints).Append(StartingSkillPoints == 1 ? " skill point" : " skill points")
                .Append(" to spend");
            return text.ToString();
        }

        /// <summary>
        /// Parses the document. A broken document or value is reported through
        /// <paramref name="warn"/> and makes the whole result <see cref="Default"/>.
        /// </summary>
        /// <param name="json">Text of <c>progression/character.json</c>; may be <c>null</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static CharacterStart FromJson(string json, Action<string> warn)
        {
            JObject root = ProgressionJson.ReadObject(json, DocumentName, warn);
            if (root == null)
            {
                return Default;
            }
            CharacterStart start = Parse(root, out string problem);
            if (start == null)
            {
                warn?.Invoke($"{DocumentName}: {problem}; the built-in start values are used");
                return Default;
            }
            return start;
        }

        private static CharacterStart Parse(JObject root, out string problem)
        {
            problem = "health_per_level (>= 1), mana_per_level, starting_stat_points and starting_skill_points (>= 0) must be whole numbers";
            if (!ProgressionJson.TryInt(root, "health_per_level", 1, int.MaxValue, out int healthPerLevel)
                || !ProgressionJson.TryInt(root, "mana_per_level", 0, int.MaxValue, out int manaPerLevel)
                || !ProgressionJson.TryInt(root, "starting_stat_points", 0, ushort.MaxValue, out int statPoints)
                || !ProgressionJson.TryInt(root, "starting_skill_points", 0, ushort.MaxValue, out int skillPoints))
            {
                return null;
            }
            problem = "'stats' must give a whole number >= 0 for each of the six primary stats";
            if (root["stats"] is not JObject statsObject)
            {
                return null;
            }
            int[] stats = new int[PrimaryStats.Count];
            for (int index = 0; index < stats.Length; index++)
            {
                if (!ProgressionJson.TryInt(statsObject, PrimaryStats.Key((PrimaryStat)index), 0, int.MaxValue, out stats[index]))
                {
                    return null;
                }
            }
            problem = "'starting_spells' must be a list of spell entries (> 0)";
            List<int> spells = new();
            if (root["starting_spells"] is JArray spellArray)
            {
                foreach (JToken spell in spellArray)
                {
                    if (spell.Type != JTokenType.Integer || (long)spell <= 0 || (long)spell > int.MaxValue)
                    {
                        return null;
                    }
                    spells.Add((int)spell);
                }
            }
            problem = "'starting_items' must be a list of { item (> 0), count (> 0) }";
            List<StartingItem> items = new();
            if (root["starting_items"] is JArray itemArray)
            {
                foreach (JToken item in itemArray)
                {
                    if (item is not JObject itemObject
                        || !ProgressionJson.TryInt(itemObject, "item", 1, int.MaxValue, out int itemEntry)
                        || !ProgressionJson.TryInt(itemObject, "count", 1, int.MaxValue, out int count))
                    {
                        return null;
                    }
                    items.Add(new StartingItem(itemEntry, count));
                }
            }
            problem = null;
            return new CharacterStart(healthPerLevel, manaPerLevel, stats, statPoints, skillPoints, spells, items);
        }
    }
}
