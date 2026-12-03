using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Vendors;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Shipped data: the keys of dilapidated_sewers and wizards_tower_2 can be bought and dropped.</summary>
    public sealed class DungeonKeyDataTests
    {
        private const int UndercourseKey = 1134;
        private const int DemiplaneKey = 1139;
        private const int Jipples = 337;
        private const int ZhendaleBrute = 315;
        private const int SarlochTheBetrayer = 314;
        private const int AdultWyrm = 336;
        private const int LordZargan = 310;
        private const float RareChancePercent = 5f;

        private static float ChanceOf(int npcEntry, int itemEntry)
        {
            NpcTemplate npc = NpcCatalogLoader.GetTemplateOrNull(npcEntry);
            Assert.IsNotNull(npc, $"NPC {npcEntry}");
            Assert.Greater(npc.CustomLoot, 0, $"{npc.Name} has a loot table");
            foreach (CustomLootRow row in LootTablesLoader.Current.CustomRows(npc.CustomLoot))
            {
                if (row.Item == itemEntry)
                {
                    Assert.AreEqual(1, row.CountMin, $"{npc.Name}: one key");
                    Assert.AreEqual(1, row.CountMax, $"{npc.Name}: one key");
                    return row.ChancePercent;
                }
            }
            return 0f;
        }

        private static Dictionary<string, Dictionary<string, object>> LootRows(string fileName)
        {
            string path = Path.Combine(Application.streamingAssetsPath, ItemCatalogLoader.SubFolder, fileName);
            return VendorCatalogLoader.ParseRows<Dictionary<string, object>>(File.ReadAllText(path));
        }

        [SetUp]
        public void SetUp()
        {
            VendorCatalogLoader.ResetCacheForTesting();
            LootTablesLoader.ResetCacheForTesting();
        }

        [Test]
        public void TravelingMerchant_SellsBothKeysAndTheUnpricedOneAtItsRowPrice()
        {
            VendorCatalog catalog = VendorCatalogLoader.Current;
            VendorSettings settings = VendorSettings.Default;
            List<int> goods = new(catalog.FixedGoods(Jipples));
            ItemTemplate undercourse = ItemCatalogLoader.GetTemplateOrNull(UndercourseKey);
            ItemTemplate demiplane = ItemCatalogLoader.GetTemplateOrNull(DemiplaneKey);

            CollectionAssert.Contains(goods, UndercourseKey);
            CollectionAssert.Contains(goods, DemiplaneKey);
            Assert.AreEqual(0, catalog.FixedPrice(Jipples, UndercourseKey), "priced by the rule of the item");
            Assert.AreEqual(20155, VendorPrices.FixedBuyPrice(undercourse, 0, 1, settings), "sell price 20155 x ratio 1");
            Assert.AreEqual(0f, demiplane.SellPrice, "the export gives the Demiplane Key no value");
            Assert.AreEqual(30000, catalog.FixedPrice(Jipples, DemiplaneKey));
            Assert.AreEqual(30000,
                VendorPrices.FixedBuyPrice(demiplane, catalog.FixedPrice(Jipples, DemiplaneKey), 1, settings));
            Assert.AreEqual(0, VendorPrices.SellPrice(demiplane, ItemInstance.FromTemplate(DemiplaneKey), 1, settings),
                "a key without value cannot be sold back");
        }

        [Test]
        public void BothKeys_DropRarelyInTheOpenWorldAndMoreOftenFromABoss()
        {
            Assert.That(ChanceOf(ZhendaleBrute, UndercourseKey), Is.InRange(0.5f, RareChancePercent));
            Assert.That(ChanceOf(AdultWyrm, DemiplaneKey), Is.InRange(0.5f, RareChancePercent));
            Assert.Greater(ChanceOf(SarlochTheBetrayer, UndercourseKey), RareChancePercent);
            Assert.Greater(ChanceOf(LordZargan, DemiplaneKey), RareChancePercent);
            Assert.IsTrue(NpcCatalogLoader.GetTemplateOrNull(SarlochTheBetrayer).IsBoss);
            Assert.IsTrue(NpcCatalogLoader.GetTemplateOrNull(LordZargan).IsBoss);
        }

        [Test]
        public void LootOverlay_UsesReservedKeysAndOnlyAddsRowsWithoutConditions()
        {
            Dictionary<string, Dictionary<string, object>> export = LootRows(LootTablesLoader.CustomLootFile);
            Dictionary<string, Dictionary<string, object>> overlay = LootRows(LootTablesLoader.CustomLootOverlayFile);

            Assert.AreEqual(4, overlay.Count);
            foreach (KeyValuePair<string, Dictionary<string, object>> pair in overlay)
            {
                Dictionary<string, object> row = pair.Value;
                int entry = Convert.ToInt32(row["entry"]);
                Assert.AreEqual(pair.Key, entry.ToString(), "key equals entry");
                Assert.GreaterOrEqual(entry, ItemCatalogLoader.FirstRiftstormEntry, "reserved key");
                Assert.IsFalse(export.ContainsKey(pair.Key), $"row {pair.Key} is also in the export");
                Assert.IsNotNull(ItemCatalogLoader.GetTemplateOrNull(Convert.ToInt32(row["item"])), $"row {pair.Key}: item");
                Assert.IsFalse(row.ContainsKey("condition1"), $"row {pair.Key}: conditional rows are never rolled");
                Assert.That(Convert.ToSingle(row["chance"]), Is.InRange(0.01f, 100f), $"row {pair.Key}: chance");
            }
        }
    }
}
