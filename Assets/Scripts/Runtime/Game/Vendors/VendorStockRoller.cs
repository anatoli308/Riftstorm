using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;

namespace Riftstorm.Game.Vendors
{
    /// <summary>One slot of a vendor's rolled stock.</summary>
    public readonly struct VendorStockItem
    {
        /// <summary>The item with its modifiers; empty once it is sold or when the row found no template.</summary>
        public ItemInstance Item { get; }

        /// <summary>Gold the vendor asks.</summary>
        public int Price { get; }

        /// <summary>True when the slot holds nothing to buy.</summary>
        public bool IsEmpty => Item.IsEmpty;

        /// <summary>Creates the slot.</summary>
        public VendorStockItem(ItemInstance item, int price)
        {
            Item = item;
            Price = price;
        }
    }

    /// <summary>
    /// Rolls the random stock of a vendor. Pure: the same rows, buyer level, pool, settings and seed
    /// yield the same items. Every row is rolled from its own seed, so a changed row does not
    /// change the others.
    /// </summary>
    public static class VendorStockRoller
    {
        /// <summary>Lowest quality of rolled gear: the result when no chance of the row hits.</summary>
        public const int LowestQuality = ItemQuality.Common;

        /// <summary>
        /// Quality of one rolled item: the row's chances are tried from the best down, each
        /// multiplied by its factor in the settings (purple 6, gold 5, blue 4, green 3, else 2).
        /// </summary>
        /// <param name="row">Row with the chances in percent.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="random">Random numbers of the roll.</param>
        public static int RollQuality(VendorRandomRow row, VendorSettings settings, DropRandom random)
        {
            if (random.Chance(row.PurpleChance * settings.PurpleChanceFactor)) { return ItemQuality.Legendary; }
            if (random.Chance(row.GoldChance * settings.GoldChanceFactor)) { return ItemQuality.Epic; }
            if (random.Chance(row.BlueChance * settings.BlueChanceFactor)) { return ItemQuality.Rare; }
            return random.Chance(row.GreenChance * settings.GreenChanceFactor) ? ItemQuality.Uncommon : LowestQuality;
        }

        /// <summary>True when the items of <paramref name="row"/> depend on the buyer's level.</summary>
        /// <param name="row">Random row.</param>
        /// <param name="settings">Vendor settings.</param>
        public static bool FollowsBuyer(VendorRandomRow row, VendorSettings settings)
        {
            return !row.HasLevelBand || settings.BandedRowsFollowBuyer;
        }

        /// <summary>
        /// Item levels a row rolls in: its own band, or the band around the buyer's level
        /// (<see cref="FollowsBuyer"/>), always inside the item levels of the settings.
        /// </summary>
        /// <param name="row">Random row.</param>
        /// <param name="buyerLevel">Level of the player the stock is rolled for.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="minLevel">Lowest item level.</param>
        /// <param name="maxLevel">Highest item level; never below <paramref name="minLevel"/>.</param>
        public static void LevelBand(VendorRandomRow row, int buyerLevel, VendorSettings settings, out int minLevel, out int maxLevel)
        {
            int low = row.MinLevel;
            int high = Math.Max(row.MinLevel, row.MaxLevel);
            if (FollowsBuyer(row, settings))
            {
                int level = Math.Clamp(buyerLevel, settings.MinItemLevel, settings.MaxItemLevel);
                low = level - settings.LevelBandBelow;
                high = level + settings.LevelBandAbove;
            }
            minLevel = Math.Clamp(low, settings.MinItemLevel, settings.MaxItemLevel);
            maxLevel = Math.Clamp(high, minLevel, settings.MaxItemLevel);
        }

        /// <summary>
        /// Level that decides which stock a buyer sees: his level inside the item levels when any
        /// row follows it, else 0 (one stock for everybody).
        /// </summary>
        /// <param name="rows">Shown random rows of the vendor.</param>
        /// <param name="buyerLevel">Level of the player.</param>
        /// <param name="settings">Vendor settings.</param>
        public static int StockLevel(IReadOnlyList<VendorRandomRow> rows, int buyerLevel, VendorSettings settings)
        {
            for (int index = 0; index < rows.Count; index++)
            {
                if (FollowsBuyer(rows[index], settings))
                {
                    return Math.Clamp(buyerLevel, settings.MinItemLevel, settings.MaxItemLevel);
                }
            }
            return 0;
        }

        /// <summary>
        /// Rolls one item per row. A row whose quality has no fitting template falls back to the
        /// next lower quality; a row that finds nothing yields an empty slot.
        /// </summary>
        /// <param name="rows">Shown random rows of the vendor (<see cref="VendorCatalog.ShownRows"/>).</param>
        /// <param name="buyerLevel">Level the stock is rolled for.</param>
        /// <param name="pool">Gear templates to choose from.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="seed">Seed of this stock.</param>
        /// <param name="createInstance">Creates the instance of a template from a seed, e.g. <see cref="ItemFactory.Create"/>.</param>
        /// <param name="priceOf">Buy price of an instance for a row, e.g. from <see cref="VendorPrices"/>.</param>
        /// <param name="results">Receives one slot per row; cleared first.</param>
        public static void Roll(IReadOnlyList<VendorRandomRow> rows, int buyerLevel, VendorGearPool pool, VendorSettings settings,
            ulong seed, Func<int, ulong, ItemInstance> createInstance, Func<ItemInstance, VendorRandomRow, int> priceOf,
            List<VendorStockItem> results)
        {
            results.Clear();
            for (int index = 0; index < rows.Count; index++)
            {
                VendorRandomRow row = rows[index];
                ulong rowSeed = ItemRoller.MakeSeed(seed, (ulong)row.Entry, (ulong)index);
                SeededDropRandom random = new(unchecked((int)(rowSeed ^ (rowSeed >> 32))));
                int templateId = PickTemplate(row, buyerLevel, pool, settings, random);
                ItemInstance item = templateId > 0 ? createInstance(templateId, rowSeed) : ItemInstance.Empty;
                results.Add(new VendorStockItem(item, item.IsEmpty ? 0 : priceOf(item, row)));
            }
        }

        private static int PickTemplate(VendorRandomRow row, int buyerLevel, VendorGearPool pool, VendorSettings settings, DropRandom random)
        {
            int quality = RollQuality(row, settings, random);
            LevelBand(row, buyerLevel, settings, out int minLevel, out int maxLevel);
            int level = random.Range(minLevel, maxLevel);
            int[] armorTypes = settings.ArmorTypes(row.ArmorPreference);
            for (; quality >= LowestQuality; quality--)
            {
                int templateId = pool.Pick(level, quality, row, armorTypes, random);
                if (templateId > 0)
                {
                    return templateId;
                }
            }
            return 0;
        }
    }
}
