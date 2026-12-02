using System;
using System.Collections.Generic;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Affixes that share their primary stat type (<c>stat_type1</c>). An item rolls at most one
    /// affix of a family, so two modifiers never grant the same primary stat.
    /// </summary>
    public sealed class AffixFamily
    {
        private readonly List<int> m_AffixIds = new();

        /// <summary>Stat type all affixes of the family grant first.</summary>
        public int PrimaryStat { get; }

        /// <summary>Entries of the affixes, ascending.</summary>
        public IReadOnlyList<int> AffixIds => m_AffixIds;

        /// <summary>Creates an empty family for <paramref name="primaryStat"/>.</summary>
        internal AffixFamily(int primaryStat)
        {
            PrimaryStat = primaryStat;
        }

        internal void Add(int affixId)
        {
            m_AffixIds.Add(affixId);
        }
    }

    /// <summary>
    /// The prefix and suffix families an item of one level can roll. The level is clamped into
    /// the levels the catalog covers, so an item above the highest band rolls from the highest band.
    /// </summary>
    public sealed class AffixPool
    {
        private readonly List<AffixFamily> m_Prefixes = new();
        private readonly List<AffixFamily> m_Suffixes = new();

        /// <summary>Prefix families, ascending by primary stat.</summary>
        public IReadOnlyList<AffixFamily> Prefixes => m_Prefixes;

        /// <summary>Suffix families, ascending by primary stat.</summary>
        public IReadOnlyList<AffixFamily> Suffixes => m_Suffixes;

        private AffixPool()
        {
        }

        /// <summary>Item level inside the levels the affixes of <paramref name="affixes"/> cover.</summary>
        /// <param name="affixes">Affix catalog.</param>
        /// <param name="itemLevel">Level of the item.</param>
        public static int ClampLevel(IEnumerable<ItemAffix> affixes, int itemLevel)
        {
            int lowest = int.MaxValue;
            int highest = int.MinValue;
            foreach (ItemAffix affix in affixes)
            {
                lowest = Math.Min(lowest, affix.MinLevel);
                highest = Math.Max(highest, affix.MaxLevel);
            }
            return lowest > highest ? itemLevel : Math.Clamp(itemLevel, lowest, highest);
        }

        /// <summary>Pool of the affixes whose level band contains <paramref name="itemLevel"/> (after clamping).</summary>
        /// <param name="affixes">Affix catalog; affixes without a first stat are left out.</param>
        /// <param name="itemLevel">Level of the item.</param>
        public static AffixPool Build(IEnumerable<ItemAffix> affixes, int itemLevel)
        {
            int level = ClampLevel(affixes, itemLevel);
            List<ItemAffix> inBand = new();
            foreach (ItemAffix affix in affixes)
            {
                if (affix.StatType1 > 0 && level >= affix.MinLevel && level <= affix.MaxLevel)
                {
                    inBand.Add(affix);
                }
            }
            inBand.Sort((left, right) => left.Entry.CompareTo(right.Entry));

            AffixPool pool = new();
            SortedDictionary<int, AffixFamily> prefixes = new();
            SortedDictionary<int, AffixFamily> suffixes = new();
            foreach (ItemAffix affix in inBand)
            {
                SortedDictionary<int, AffixFamily> families = affix.IsPrefix ? prefixes : suffixes;
                if (!families.TryGetValue(affix.StatType1, out AffixFamily family))
                {
                    family = new AffixFamily(affix.StatType1);
                    families.Add(affix.StatType1, family);
                }
                family.Add(affix.Entry);
            }
            pool.m_Prefixes.AddRange(prefixes.Values);
            pool.m_Suffixes.AddRange(suffixes.Values);
            return pool;
        }
    }
}
