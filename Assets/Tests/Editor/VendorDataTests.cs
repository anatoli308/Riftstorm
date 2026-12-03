using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Vendors;
using Riftstorm.Gameplay.Combat.Spells;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Shipped vendor data: rows point to real NPCs and items, the overlay vendors exist, every shown row finds gear.</summary>
    public sealed class VendorDataTests
    {
        private const int Aedis = 105;
        private const int Vivien = 188;
        private const int Karl = 115;
        private const int Robin = 116;
        private const int Vikram = 128;
        private const int Jipples = 337;
        private const int FirstBag = 100001;
        private const int LastBag = 100006;
        private const int FirstAbilityScroll = 1157;
        private const int LastAbilityScroll = 1236;

        private static readonly int[] s_BuyerLevels = { 1, 7, 13, 25, 60 };

        private static string NpcFile(string fileName)
        {
            return Path.Combine(Application.streamingAssetsPath, NpcCatalogLoader.SubFolder, fileName);
        }

        private static Dictionary<string, T> Rows<T>(string fileName, bool overlay)
        {
            string path = NpcFile(fileName);
            return VendorCatalogLoader.ParseRows<T>(File.ReadAllText(overlay ? SpellDataOverlay.OverlayPath(path) : path));
        }

        private static ItemInstance Plain(int templateId, ulong seed) => ItemInstance.FromTemplate(templateId);

        private static int NoPrice(ItemInstance item, VendorRandomRow row) => 1;

        [SetUp]
        public void SetUp()
        {
            VendorCatalogLoader.ResetCacheForTesting();
        }

        [Test]
        public void ExportedTables_AreTheOriginalRowCounts()
        {
            Assert.AreEqual(178, Rows<VendorStaticRow>(VendorCatalogLoader.StaticFileName, false).Count);
            Assert.AreEqual(507, Rows<VendorRandomRow>(VendorCatalogLoader.RandomFileName, false).Count);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FixedRows_NameAnExistingNpcAndItem(bool overlay)
        {
            foreach (KeyValuePair<string, VendorStaticRow> pair in Rows<VendorStaticRow>(VendorCatalogLoader.StaticFileName, overlay))
            {
                VendorStaticRow row = pair.Value;
                Assert.AreEqual(pair.Key, row.Entry.ToString(), "key equals entry");
                Assert.IsNotNull(NpcCatalogLoader.GetTemplateOrNull(row.NpcEntry), $"row {pair.Key}: NPC {row.NpcEntry}");
                ItemTemplate item = ItemCatalogLoader.GetTemplateOrNull(row.Item);
                Assert.IsNotNull(item, $"row {pair.Key}: item {row.Item}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.Name), $"row {pair.Key}: item {row.Item} has a name");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RandomRows_NameAnExistingNpcAndAValidKindOfGear(bool overlay)
        {
            foreach (KeyValuePair<string, VendorRandomRow> pair in Rows<VendorRandomRow>(VendorCatalogLoader.RandomFileName, overlay))
            {
                VendorRandomRow row = pair.Value;
                Assert.AreEqual(pair.Key, row.Entry.ToString(), "key equals entry");
                Assert.IsNotNull(NpcCatalogLoader.GetTemplateOrNull(row.NpcEntry), $"row {pair.Key}: NPC {row.NpcEntry}");
                Assert.IsTrue(System.Enum.IsDefined(typeof(EquipType), row.EquipType) && row.EquipType != EquipType.None, $"row {pair.Key}: equip type");
                Assert.GreaterOrEqual(row.MaxLevel, row.MinLevel, $"row {pair.Key}: level band");
                Assert.That(row.ArmorPreference, Is.InRange(0, VendorSettings.LightPreference), $"row {pair.Key}: armor preference");
                Assert.That(row.GreenChance, Is.InRange(0f, 100f), $"row {pair.Key}");
                Assert.That(row.PurpleChance, Is.InRange(0f, 100f), $"row {pair.Key}");
                Assert.Greater(row.PriceFactor, 0f, $"row {pair.Key}: price factor");
            }
        }

        [Test]
        public void OverlayRows_UseReservedKeysAndTheirVendorsCarryTheVendorFlag()
        {
            HashSet<int> vendors = new();
            foreach (KeyValuePair<string, VendorStaticRow> pair in Rows<VendorStaticRow>(VendorCatalogLoader.StaticFileName, true))
            {
                Assert.GreaterOrEqual(pair.Value.Entry, VendorCatalogLoader.FirstRiftstormEntry, "fixed overlay key");
                vendors.Add(pair.Value.NpcEntry);
            }
            foreach (KeyValuePair<string, VendorRandomRow> pair in Rows<VendorRandomRow>(VendorCatalogLoader.RandomFileName, true))
            {
                Assert.GreaterOrEqual(pair.Value.Entry, VendorCatalogLoader.FirstRiftstormEntry, "random overlay key");
                vendors.Add(pair.Value.NpcEntry);
            }

            CollectionAssert.AreEquivalent(new[] { Aedis, Vivien, Karl, Robin, Vikram, Jipples }, vendors);
            foreach (int npcEntry in vendors)
            {
                NpcTemplate npc = NpcCatalogLoader.GetTemplateOrNull(npcEntry);
                Assert.IsNotNull(npc, $"NPC {npcEntry}");
                Assert.IsTrue((npc.NpcFlags & NpcFlagsMask.Vendor) != 0, $"{npc.Name} carries the Vendor flag");
            }
        }

        [Test]
        public void EveryVendorOfTheCatalog_IsAFriendlyNpcThatOffersTrade()
        {
            VendorCatalog catalog = VendorCatalogLoader.Current;

            Assert.AreEqual(25, catalog.Npcs.Count, "24 vendors of the export and the bookbinder");
            foreach (int npcEntry in catalog.Npcs)
            {
                NpcTemplate npc = NpcCatalogLoader.GetTemplateOrNull(npcEntry);
                Assert.IsNotNull(npc, $"NPC {npcEntry}");
                Assert.AreEqual((int)UnitFaction.Friendly, npc.Faction, $"{npc.Name} is friendly");
                Assert.IsTrue(NpcInteractions.Offers(npc), npc.Name);
                Assert.IsTrue(NpcInteractions.IsInteractable(isFriendlyNpc: true, isDead: false, npc), npc.Name);
            }
        }

        [Test]
        public void FixedGoods_CostAtLeastWhatTheVendorPaysForThem()
        {
            VendorCatalog catalog = VendorCatalogLoader.Current;
            VendorSettings settings = VendorSettings.Default;
            foreach (int npcEntry in catalog.Npcs)
            {
                foreach (int itemEntry in catalog.FixedGoods(npcEntry))
                {
                    ItemTemplate item = ItemCatalogLoader.GetTemplateOrNull(itemEntry);
                    ItemInstance instance = ItemInstance.FromTemplate(itemEntry);
                    int buy = VendorPrices.FixedBuyPrice(item, catalog.FixedPrice(npcEntry, itemEntry), 1, settings);
                    int sell = VendorPrices.SellPrice(item, instance, 1, settings);

                    Assert.Greater(buy, 0, $"NPC {npcEntry} item {itemEntry}");
                    Assert.GreaterOrEqual(buy, sell, $"NPC {npcEntry} item {itemEntry}: no gold from buying and selling back");
                }
            }
        }

        [Test]
        public void GeneralGoodsAndScrollVendor_SellBagsPotionsAndEveryAbilityScroll()
        {
            VendorCatalog catalog = VendorCatalogLoader.Current;
            List<int> innkeeper = new(catalog.FixedGoods(Aedis));
            List<int> bookbinder = new(catalog.FixedGoods(Vivien));

            for (int bag = FirstBag; bag <= LastBag; bag++)
            {
                CollectionAssert.Contains(innkeeper, bag);
                Assert.IsTrue(ItemCatalogLoader.GetTemplateOrNull(bag).IsBag);
            }
            CollectionAssert.Contains(innkeeper, 1, "Minor Life Potion");
            CollectionAssert.Contains(innkeeper, 7, "Minor Mana Potion");
            for (int scroll = FirstAbilityScroll; scroll <= LastAbilityScroll; scroll++)
            {
                CollectionAssert.Contains(bookbinder, scroll);
                Assert.IsTrue(ItemCatalogLoader.GetTemplateOrNull(scroll).HasUseEffect, $"scroll {scroll} casts a spell");
            }
            Assert.AreEqual(105, bookbinder.Count, "80 ability scrolls and 25 attribute scrolls");
        }

        [Test]
        public void Armourers_ShowEveryArmourSlotAndTheJewelerGamblesAtAHigherPrice()
        {
            VendorCatalog catalog = VendorCatalogLoader.Current;
            int slots = VendorSettings.Default.MaxRandomSlots;
            HashSet<EquipType> armour = new();
            foreach (int npc in new[] { Karl, Robin })
            {
                foreach (VendorRandomRow row in catalog.ShownRows(npc, slots))
                {
                    armour.Add(row.EquipType);
                }
            }
            CollectionAssert.IsSupersetOf(armour,
                new[] { EquipType.Helm, EquipType.Chest, EquipType.Belt, EquipType.Legs, EquipType.Feet, EquipType.Hands });

            int leather = 0;
            foreach (VendorRandomRow row in catalog.ShownRows(Robin, slots))
            {
                leather += row.ArmorPreference == VendorSettings.LightPreference ? 1 : 0;
            }
            Assert.Greater(leather, 0, "Robin shows leather");

            int gamble = 0;
            IReadOnlyList<VendorRandomRow> jeweler = catalog.ShownRows(Vikram, slots);
            foreach (VendorRandomRow row in jeweler)
            {
                if (row.PriceFactor > 1f)
                {
                    gamble++;
                    Assert.AreEqual(100f, row.BlueChance, "a gamble is always rare or better");
                    Assert.IsTrue(row.EquipType == EquipType.Ring || row.EquipType == EquipType.Necklace);
                }
            }
            Assert.AreEqual(slots, jeweler.Count);
            Assert.AreEqual(12, gamble, "half of the jeweler's slots are gambles");
        }

        [Test]
        public void ShownRandomRows_FindGearOfTheirKindForEveryBuyerLevel()
        {
            VendorCatalog catalog = VendorCatalogLoader.Current;
            VendorGearPool pool = VendorCatalogLoader.GearPool;
            VendorSettings settings = VendorSettings.Default;
            List<VendorStockItem> items = new();

            Assert.AreEqual(16000, pool.Count, "generated gear of the export");
            foreach (int npcEntry in catalog.Npcs)
            {
                IReadOnlyList<VendorRandomRow> rows = catalog.ShownRows(npcEntry, settings.MaxRandomSlots);
                foreach (int buyerLevel in s_BuyerLevels)
                {
                    VendorStockRoller.Roll(rows, buyerLevel, pool, settings, (ulong)(npcEntry * 1000 + buyerLevel), Plain, NoPrice, items);
                    for (int index = 0; index < rows.Count; index++)
                    {
                        VendorRandomRow row = rows[index];
                        string where = $"NPC {npcEntry} row {row.Entry} level {buyerLevel}";
                        Assert.IsFalse(items[index].IsEmpty, where);
                        ItemTemplate item = ItemCatalogLoader.GetTemplateOrNull(items[index].Item.TemplateId);
                        VendorStockRoller.LevelBand(row, buyerLevel, settings, out int minLevel, out int maxLevel);

                        Assert.AreEqual(row.EquipType, item.EquipType, where);
                        Assert.That(item.RequiredLevel, Is.InRange(minLevel, maxLevel), where);
                        if (row.WeaponType != 0)
                        {
                            Assert.AreEqual(row.WeaponType, item.WeaponType, where);
                        }
                        if (row.ArmorPreference != 0)
                        {
                            CollectionAssert.Contains(settings.ArmorTypes(row.ArmorPreference), item.ArmorType, where);
                        }
                    }
                }
            }
        }
    }
}
