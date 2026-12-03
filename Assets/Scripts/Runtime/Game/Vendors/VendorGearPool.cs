using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Generated gear templates a vendor can stock, by item level, quality and equip type. Each
    /// template carries the weight of its material at its level, so vendors offer the materials
    /// that also drop at that level. Pure data.
    /// </summary>
    public sealed class VendorGearPool
    {
        private const float DefaultWeight = 1f;

        private readonly struct Candidate
        {
            public readonly int Entry;
            public readonly int WeaponType;
            public readonly int ArmorType;
            public readonly float Weight;

            public Candidate(int entry, int weaponType, int armorType, float weight)
            {
                Entry = entry;
                WeaponType = weaponType;
                ArmorType = armorType;
                Weight = weight;
            }
        }

        private readonly Dictionary<long, List<Candidate>> m_ByKey = new();

        /// <summary>Pool without any template.</summary>
        public static VendorGearPool Empty { get; } = new();

        /// <summary>Number of registered templates.</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Pool of all generated gear in <paramref name="templates"/>, weighted by the material
        /// chances of <paramref name="tables"/>; a level without chances for the kind weighs every
        /// material the same.
        /// </summary>
        /// <param name="templates">Item templates.</param>
        /// <param name="tables">Loot tables with the material weights per level.</param>
        public static VendorGearPool Build(IEnumerable<ItemTemplate> templates, LootTables tables)
        {
            VendorGearPool pool = new();
            foreach (ItemTemplate template in templates)
            {
                if (template == null)
                {
                    continue;
                }
                int level = template.RequiredLevel;
                float weight = template.WeaponMaterial > 0 ? WeightOf(tables.WeaponWeights(level), template.WeaponMaterial)
                    : template.ArmorType > 0 ? WeightOf(tables.ArmorWeights(level), template.ArmorType)
                    : DefaultWeight;
                pool.Add(template, weight);
            }
            return pool;
        }

        /// <summary>Registers a generated, equippable template; anything else is ignored.</summary>
        /// <param name="template">Item template.</param>
        /// <param name="weight">Weight among the templates of its level, quality and equip type.</param>
        public void Add(ItemTemplate template, float weight = DefaultWeight)
        {
            if (template == null || template.Generated != 1 || !template.IsEquippable)
            {
                return;
            }
            long key = Key(template.RequiredLevel, template.Quality, template.EquipType);
            if (!m_ByKey.TryGetValue(key, out List<Candidate> candidates))
            {
                candidates = new List<Candidate>();
                m_ByKey.Add(key, candidates);
            }
            candidates.Add(new Candidate(template.Entry, template.WeaponType, template.ArmorType, Math.Max(0f, weight)));
            Count++;
        }

        /// <summary>
        /// Picks a template of the level and quality that fits the row, by weight; when every
        /// fitting template weighs nothing they are all equally likely. Uses one random number.
        /// </summary>
        /// <param name="level">Item level.</param>
        /// <param name="quality">Item quality.</param>
        /// <param name="row">Row with equip type and weapon type.</param>
        /// <param name="armorTypes">Accepted armour materials; empty accepts all.</param>
        /// <param name="random">Random numbers of the roll.</param>
        /// <returns>Entry of the template; 0 when none fits.</returns>
        public int Pick(int level, int quality, VendorRandomRow row, int[] armorTypes, DropRandom random)
        {
            if (!m_ByKey.TryGetValue(Key(level, quality, row.EquipType), out List<Candidate> candidates))
            {
                return 0;
            }
            int fitting = 0;
            float total = 0f;
            for (int index = 0; index < candidates.Count; index++)
            {
                if (Fits(candidates[index], row, armorTypes))
                {
                    fitting++;
                    total += candidates[index].Weight;
                }
            }
            if (fitting == 0)
            {
                return 0;
            }
            bool uniform = total <= 0f;
            double pick = random.NextUnit() * (uniform ? fitting : total);
            int last = 0;
            for (int index = 0; index < candidates.Count; index++)
            {
                Candidate candidate = candidates[index];
                if (!Fits(candidate, row, armorTypes) || (!uniform && candidate.Weight <= 0f))
                {
                    continue;
                }
                last = candidate.Entry;
                pick -= uniform ? 1.0 : candidate.Weight;
                if (pick < 0.0)
                {
                    return candidate.Entry;
                }
            }
            return last;
        }

        private static bool Fits(in Candidate candidate, VendorRandomRow row, int[] armorTypes)
        {
            if (row.WeaponType != 0 && candidate.WeaponType != row.WeaponType)
            {
                return false;
            }
            return armorTypes == null || armorTypes.Length == 0 || Array.IndexOf(armorTypes, candidate.ArmorType) >= 0;
        }

        private static float WeightOf(IReadOnlyList<KeyValuePair<int, float>> weights, int material)
        {
            if (weights.Count == 0)
            {
                return DefaultWeight;
            }
            for (int index = 0; index < weights.Count; index++)
            {
                if (weights[index].Key == material)
                {
                    return weights[index].Value;
                }
            }
            return 0f;
        }

        private static long Key(int level, int quality, EquipType equipType)
        {
            return ((long)level << 32) | ((long)quality << 16) | (uint)equipType;
        }
    }
}
