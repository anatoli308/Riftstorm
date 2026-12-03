using System.Collections.Generic;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Loot
{
    /// <summary>Kind of generated gear a roll asks for.</summary>
    public enum GearKind
    {
        /// <summary>Melee or ranged weapon (has a weapon material).</summary>
        Weapon = 0,
        /// <summary>Armor piece or shield (has an armor type).</summary>
        Armor = 1,
        /// <summary>Necklace, belt or ring (neither material nor armor type).</summary>
        Accessory = 2,
    }

    /// <summary>One row of <c>items/_loot.json</c> that the drop rules can roll.</summary>
    public readonly struct CustomLootRow
    {
        /// <summary>Entry of the dropped item.</summary>
        public int Item { get; }

        /// <summary>Drop chance in percent.</summary>
        public float ChancePercent { get; }

        /// <summary>Smallest stack.</summary>
        public int CountMin { get; }

        /// <summary>Largest stack.</summary>
        public int CountMax { get; }

        /// <summary>Creates the row; a missing count is 1 and the maximum is never below the minimum.</summary>
        public CustomLootRow(int item, float chancePercent, int countMin, int countMax)
        {
            Item = item;
            ChancePercent = chancePercent;
            CountMin = countMin > 0 ? countMin : 1;
            CountMax = countMax > CountMin ? countMax : CountMin;
        }
    }

    /// <summary>
    /// Lookup tables of the drop rules: generated gear by level, quality and material, the material
    /// weights per level, world potions by level, bags, junk by NPC model and the custom loot rows.
    /// Pure data; <see cref="LootTablesLoader"/> fills it from the shipped files.
    /// </summary>
    public sealed class LootTables
    {
        private static readonly List<int> s_NoItems = new();
        private static readonly List<CustomLootRow> s_NoRows = new();
        private static readonly List<KeyValuePair<int, float>> s_NoWeights = new();

        private readonly Dictionary<long, List<int>> m_Gear = new();
        private readonly Dictionary<int, List<KeyValuePair<int, float>>> m_ArmorWeights = new();
        private readonly Dictionary<int, List<KeyValuePair<int, float>>> m_WeaponWeights = new();
        private readonly List<KeyValuePair<int, int>> m_Potions = new();
        private readonly List<BagDrop> m_Bags = new();
        private readonly Dictionary<int, List<int>> m_Junk = new();
        private readonly Dictionary<int, List<CustomLootRow>> m_Custom = new();

        /// <summary>Tables without any entry.</summary>
        public static LootTables Empty { get; } = new();

        /// <summary>Number of custom loot rows skipped because they carry a condition (quest drops).</summary>
        public int SkippedConditionalRows { get; private set; }

        /// <summary>Bags NPCs can drop, in the order they were registered.</summary>
        public IReadOnlyList<BagDrop> Bags => m_Bags;

        /// <summary>Registers a bag that NPCs of at least <paramref name="requiredLevel"/> can drop.</summary>
        /// <param name="itemEntry">Entry of the bag template.</param>
        /// <param name="requiredLevel">Required level of the bag.</param>
        /// <param name="slots">Slots the bag adds; 0 or less is ignored.</param>
        public void AddBag(int itemEntry, int requiredLevel, int slots)
        {
            if (slots > 0)
            {
                m_Bags.Add(new BagDrop(itemEntry, requiredLevel, slots));
            }
        }

        /// <summary>
        /// Registers a generated gear template. Templates that are not generated, not equippable or
        /// outside the gear qualities are ignored.
        /// </summary>
        /// <param name="template">Item template.</param>
        public void AddGear(ItemTemplate template)
        {
            if (template == null || template.Generated != 1 || !template.IsEquippable
                || template.Quality < DropRules.MinGearQuality || template.Quality > DropRules.MaxGearQuality)
            {
                return;
            }
            GearKind kind = template.WeaponMaterial > 0 ? GearKind.Weapon
                : template.ArmorType > 0 ? GearKind.Armor
                : GearKind.Accessory;
            int material = kind == GearKind.Weapon ? template.WeaponMaterial : template.ArmorType;
            AddTo(m_Gear, GearKey(template.RequiredLevel, template.Quality, kind, material), template.Entry);
            if (kind != GearKind.Accessory)
            {
                AddTo(m_Gear, GearKey(template.RequiredLevel, template.Quality, kind, 0), template.Entry);
            }
        }

        /// <summary>Sets the weight of an armor type among the armor drops of an item level.</summary>
        public void AddArmorWeight(int level, int armorType, float weight)
        {
            AddWeight(m_ArmorWeights, level, armorType, weight);
        }

        /// <summary>Sets the weight of a weapon material among the weapon drops of an item level.</summary>
        public void AddWeaponWeight(int level, int weaponMaterial, float weight)
        {
            AddWeight(m_WeaponWeights, level, weaponMaterial, weight);
        }

        /// <summary>Registers a potion that NPCs of at least <paramref name="requiredLevel"/> can drop.</summary>
        public void AddPotion(int itemEntry, int requiredLevel)
        {
            m_Potions.Add(new KeyValuePair<int, int>(requiredLevel, itemEntry));
        }

        /// <summary>Registers a junk item of an NPC model.</summary>
        public void AddJunk(int modelId, int itemEntry)
        {
            if (!m_Junk.TryGetValue(modelId, out List<int> items))
            {
                items = new List<int>();
                m_Junk.Add(modelId, items);
            }
            items.Add(itemEntry);
        }

        /// <summary>
        /// Registers a custom loot row. Rows with a condition are quest drops and are only counted
        /// in <see cref="SkippedConditionalRows"/>.
        /// </summary>
        public void AddCustomRow(int lootId, CustomLootRow row, bool hasCondition)
        {
            if (hasCondition)
            {
                SkippedConditionalRows++;
                return;
            }
            if (!m_Custom.TryGetValue(lootId, out List<CustomLootRow> rows))
            {
                rows = new List<CustomLootRow>();
                m_Custom.Add(lootId, rows);
            }
            rows.Add(row);
        }

        /// <summary>
        /// Generated templates of a level, quality and kind. <paramref name="material"/> is the armor
        /// type or weapon material; 0 lists every material of the kind.
        /// </summary>
        public IReadOnlyList<int> Gear(int level, int quality, GearKind kind, int material)
        {
            return m_Gear.TryGetValue(GearKey(level, quality, kind, material), out List<int> items) ? items : s_NoItems;
        }

        /// <summary>Armor types with their weight at an item level.</summary>
        public IReadOnlyList<KeyValuePair<int, float>> ArmorWeights(int level)
        {
            return m_ArmorWeights.TryGetValue(level, out List<KeyValuePair<int, float>> weights) ? weights : s_NoWeights;
        }

        /// <summary>Weapon materials with their weight at an item level.</summary>
        public IReadOnlyList<KeyValuePair<int, float>> WeaponWeights(int level)
        {
            return m_WeaponWeights.TryGetValue(level, out List<KeyValuePair<int, float>> weights) ? weights : s_NoWeights;
        }

        /// <summary>
        /// Collects the potions whose required level is the highest one not above
        /// <paramref name="npcLevel"/>.
        /// </summary>
        /// <param name="npcLevel">Level of the killed NPC.</param>
        /// <param name="results">Receives the item entries; cleared first.</param>
        public void CollectPotions(int npcLevel, List<int> results)
        {
            results.Clear();
            int best = int.MinValue;
            for (int index = 0; index < m_Potions.Count; index++)
            {
                int level = m_Potions[index].Key;
                if (level <= npcLevel && level > best)
                {
                    best = level;
                }
            }
            for (int index = 0; index < m_Potions.Count; index++)
            {
                if (m_Potions[index].Key == best)
                {
                    results.Add(m_Potions[index].Value);
                }
            }
        }

        /// <summary>Junk items of an NPC model; empty when the model has none.</summary>
        public IReadOnlyList<int> Junk(int modelId)
        {
            return m_Junk.TryGetValue(modelId, out List<int> items) ? items : s_NoItems;
        }

        /// <summary>Unconditional custom loot rows of a loot id.</summary>
        public IReadOnlyList<CustomLootRow> CustomRows(int lootId)
        {
            return m_Custom.TryGetValue(lootId, out List<CustomLootRow> rows) ? rows : s_NoRows;
        }

        private static long GearKey(int level, int quality, GearKind kind, int material)
        {
            return ((long)level << 32) | ((long)quality << 24) | ((long)kind << 16) | (uint)material;
        }

        private static void AddTo(Dictionary<long, List<int>> index, long key, int entry)
        {
            if (!index.TryGetValue(key, out List<int> items))
            {
                items = new List<int>();
                index.Add(key, items);
            }
            items.Add(entry);
        }

        private static void AddWeight(Dictionary<int, List<KeyValuePair<int, float>>> index, int level, int material, float weight)
        {
            if (weight <= 0f)
            {
                return;
            }
            if (!index.TryGetValue(level, out List<KeyValuePair<int, float>> weights))
            {
                weights = new List<KeyValuePair<int, float>>();
                index.Add(level, weights);
            }
            weights.Add(new KeyValuePair<int, float>(material, weight));
        }
    }
}
