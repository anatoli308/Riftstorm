using System.Collections.Generic;
using Newtonsoft.Json;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Vendors
{
    /// <summary>One row of <c>npc/_vendor_static.json</c>: an item an NPC always sells.</summary>
    public sealed class VendorStaticRow
    {
        /// <summary>Key of the row.</summary>
        [JsonProperty("entry")] public int Entry { get; set; }

        /// <summary>Entry of the NPC template that sells the item.</summary>
        [JsonProperty("npc_entry")] public int NpcEntry { get; set; }

        /// <summary>Entry of the item template; 0 or less takes the row out of the catalog.</summary>
        [JsonProperty("item")] public int Item { get; set; }

        /// <summary>Gold for one piece (Riftstorm rows, for items without a value); 0 = the price rule of the item.</summary>
        [JsonProperty("price")] public int Price { get; set; }
    }

    /// <summary>
    /// One row of <c>npc/_vendor_random.json</c>: a slot of rolled gear an NPC sells. Each row yields
    /// one item of the equip type inside the level band; the chances decide its quality.
    /// </summary>
    public sealed class VendorRandomRow
    {
        /// <summary>Key of the row.</summary>
        [JsonProperty("entry")] public int Entry { get; set; }

        /// <summary>Entry of the NPC template that sells the item.</summary>
        [JsonProperty("npc_entry")] public int NpcEntry { get; set; }

        /// <summary>Lowest item level; 0 together with <see cref="MaxLevel"/> 0 = follow the buyer's level.</summary>
        [JsonProperty("min_level")] public int MinLevel { get; set; }

        /// <summary>Highest item level; see <see cref="MinLevel"/>.</summary>
        [JsonProperty("max_level")] public int MaxLevel { get; set; }

        /// <summary>Kind of gear.</summary>
        [JsonProperty("equip_type")] public EquipType EquipType { get; set; }

        /// <summary>Value of <c>weapon_type</c> the item template must have; 0 = any.</summary>
        [JsonProperty("weapon_type")] public int WeaponType { get; set; }

        /// <summary>Group of armour materials (<see cref="VendorSettings.ArmorTypes"/>); 0 = any.</summary>
        [JsonProperty("armor_preference")] public int ArmorPreference { get; set; }

        /// <summary>Chance in percent for quality 3 (magic).</summary>
        [JsonProperty("green_chance")] public float GreenChance { get; set; }

        /// <summary>Chance in percent for quality 4 (rare).</summary>
        [JsonProperty("blue_chance")] public float BlueChance { get; set; }

        /// <summary>Chance in percent for quality 5 (epic).</summary>
        [JsonProperty("gold_chance")] public float GoldChance { get; set; }

        /// <summary>Chance in percent for quality 6 (legendary).</summary>
        [JsonProperty("purple_chance")] public float PurpleChance { get; set; }

        /// <summary>Factor on the buy price of the rolled item (Riftstorm rows, e.g. the gambler); the export has none.</summary>
        [JsonProperty("price_factor")] public float PriceFactor { get; set; } = 1f;

        /// <summary>True when the row names its own item levels.</summary>
        [JsonIgnore] public bool HasLevelBand => MinLevel > 0 || MaxLevel > 0;
    }

    /// <summary>
    /// What every vendor NPC sells: fixed goods and random rows by NPC template entry. Pure data;
    /// <see cref="VendorCatalogLoader"/> fills it from the shipped files.
    /// </summary>
    public sealed class VendorCatalog
    {
        private static readonly List<int> s_NoItems = new();
        private static readonly List<VendorRandomRow> s_NoRows = new();

        private readonly Dictionary<int, List<int>> m_Fixed = new();
        private readonly Dictionary<long, int> m_FixedPrices = new();
        private readonly Dictionary<int, List<VendorRandomRow>> m_Random = new();
        private readonly Dictionary<int, List<VendorRandomRow>> m_Shown = new();
        private readonly List<int> m_Npcs = new();
        private int m_ShownLimit = -1;

        /// <summary>Catalog without any goods.</summary>
        public static VendorCatalog Empty { get; } = new();

        /// <summary>NPC template entries that sell something, in the order they were registered.</summary>
        public IReadOnlyList<int> Npcs => m_Npcs;

        /// <summary>
        /// Builds the catalog from table rows; both tables are read in the order of their keys so
        /// the goods of a vendor always appear in the same order.
        /// </summary>
        /// <param name="fixedRows">Rows of the static table by key; may be <c>null</c>.</param>
        /// <param name="randomRows">Rows of the random table by key; may be <c>null</c>.</param>
        public static VendorCatalog FromTables(IDictionary<string, VendorStaticRow> fixedRows, IDictionary<string, VendorRandomRow> randomRows)
        {
            VendorCatalog catalog = new();
            if (fixedRows != null)
            {
                List<VendorStaticRow> rows = new(fixedRows.Values);
                rows.RemoveAll(row => row == null);
                rows.Sort((a, b) => a.Entry.CompareTo(b.Entry));
                for (int index = 0; index < rows.Count; index++)
                {
                    catalog.AddFixed(rows[index].NpcEntry, rows[index].Item, rows[index].Price);
                }
            }
            if (randomRows != null)
            {
                List<VendorRandomRow> rows = new(randomRows.Values);
                rows.RemoveAll(row => row == null);
                rows.Sort((a, b) => a.Entry.CompareTo(b.Entry));
                for (int index = 0; index < rows.Count; index++)
                {
                    catalog.AddRandom(rows[index]);
                }
            }
            return catalog;
        }

        /// <summary>Registers an item an NPC always sells; an item it already sells is not listed twice.</summary>
        /// <param name="npcEntry">Entry of the NPC template.</param>
        /// <param name="itemEntry">Entry of the item template; 0 or less is ignored.</param>
        /// <param name="price">Gold for one piece; 0 or less leaves the price to the rule of the item.</param>
        public void AddFixed(int npcEntry, int itemEntry, int price = 0)
        {
            if (npcEntry <= 0 || itemEntry <= 0)
            {
                return;
            }
            if (!m_Fixed.TryGetValue(npcEntry, out List<int> items))
            {
                items = new List<int>();
                m_Fixed.Add(npcEntry, items);
                NoteNpc(npcEntry);
            }
            if (!items.Contains(itemEntry))
            {
                items.Add(itemEntry);
            }
            if (price > 0)
            {
                m_FixedPrices[PriceKey(npcEntry, itemEntry)] = price;
            }
        }

        /// <summary>Registers a slot of rolled gear; rows without NPC or equip type are ignored.</summary>
        /// <param name="row">Row of the random table.</param>
        public void AddRandom(VendorRandomRow row)
        {
            if (row == null || row.NpcEntry <= 0 || row.EquipType == EquipType.None)
            {
                return;
            }
            if (!m_Random.TryGetValue(row.NpcEntry, out List<VendorRandomRow> rows))
            {
                rows = new List<VendorRandomRow>();
                m_Random.Add(row.NpcEntry, rows);
                NoteNpc(row.NpcEntry);
            }
            rows.Add(row);
            m_Shown.Clear();
        }

        /// <summary>Items the NPC always sells; empty when it has none.</summary>
        /// <param name="npcEntry">Entry of the NPC template.</param>
        public IReadOnlyList<int> FixedGoods(int npcEntry)
        {
            return m_Fixed.TryGetValue(npcEntry, out List<int> items) ? items : s_NoItems;
        }

        /// <summary>Gold the row of a fixed good names for one piece; 0 = the price rule of the item decides.</summary>
        /// <param name="npcEntry">Entry of the NPC template.</param>
        /// <param name="itemEntry">Entry of the item template.</param>
        public int FixedPrice(int npcEntry, int itemEntry)
        {
            return m_FixedPrices.TryGetValue(PriceKey(npcEntry, itemEntry), out int price) ? price : 0;
        }

        private static long PriceKey(int npcEntry, int itemEntry)
        {
            return ((long)npcEntry << 32) | (uint)itemEntry;
        }

        /// <summary>Random rows of the NPC; empty when it has none.</summary>
        /// <param name="npcEntry">Entry of the NPC template.</param>
        public IReadOnlyList<VendorRandomRow> RandomRows(int npcEntry)
        {
            return m_Random.TryGetValue(npcEntry, out List<VendorRandomRow> rows) ? rows : s_NoRows;
        }

        /// <summary>
        /// The random rows whose items the NPC shows: at most <paramref name="maxSlots"/>, taken in
        /// turn from each kind of row (<see cref="SelectRows"/>). The result is cached per NPC.
        /// </summary>
        /// <param name="npcEntry">Entry of the NPC template.</param>
        /// <param name="maxSlots">Most rows, <see cref="VendorSettings.MaxRandomSlots"/>.</param>
        public IReadOnlyList<VendorRandomRow> ShownRows(int npcEntry, int maxSlots)
        {
            if (!m_Random.TryGetValue(npcEntry, out List<VendorRandomRow> rows))
            {
                return s_NoRows;
            }
            if (maxSlots != m_ShownLimit)
            {
                m_Shown.Clear();
                m_ShownLimit = maxSlots;
            }
            if (!m_Shown.TryGetValue(npcEntry, out List<VendorRandomRow> shown))
            {
                shown = new List<VendorRandomRow>();
                SelectRows(rows, maxSlots, shown);
                m_Shown.Add(npcEntry, shown);
            }
            return shown;
        }

        /// <summary>
        /// Chooses at most <paramref name="maxSlots"/> rows: the kinds of rows (equip type, weapon
        /// type, armour preference, price factor) take turns in the order they first appear, each
        /// giving its next row, so a vendor with many rows still shows every kind he sells.
        /// </summary>
        /// <param name="rows">All random rows of an NPC.</param>
        /// <param name="maxSlots">Most rows to choose.</param>
        /// <param name="results">Receives the chosen rows; cleared first.</param>
        public static void SelectRows(IReadOnlyList<VendorRandomRow> rows, int maxSlots, List<VendorRandomRow> results)
        {
            results.Clear();
            List<List<VendorRandomRow>> kinds = new();
            for (int index = 0; index < rows.Count; index++)
            {
                List<VendorRandomRow> kind = kinds.Find(candidate => SameKind(candidate[0], rows[index]));
                if (kind == null)
                {
                    kind = new List<VendorRandomRow>();
                    kinds.Add(kind);
                }
                kind.Add(rows[index]);
            }
            for (int round = 0; results.Count < maxSlots; round++)
            {
                bool added = false;
                for (int index = 0; index < kinds.Count && results.Count < maxSlots; index++)
                {
                    if (round < kinds[index].Count)
                    {
                        results.Add(kinds[index][round]);
                        added = true;
                    }
                }
                if (!added)
                {
                    return;
                }
            }
        }

        private static bool SameKind(VendorRandomRow a, VendorRandomRow b)
        {
            return a.EquipType == b.EquipType && a.WeaponType == b.WeaponType && a.ArmorPreference == b.ArmorPreference
                && a.PriceFactor.Equals(b.PriceFactor);
        }

        /// <summary>True when the NPC sells anything.</summary>
        /// <param name="npcEntry">Entry of the NPC template.</param>
        public bool HasGoods(int npcEntry)
        {
            return m_Fixed.ContainsKey(npcEntry) || m_Random.ContainsKey(npcEntry);
        }

        private void NoteNpc(int npcEntry)
        {
            if (!m_Npcs.Contains(npcEntry))
            {
                m_Npcs.Add(npcEntry);
            }
        }
    }
}
