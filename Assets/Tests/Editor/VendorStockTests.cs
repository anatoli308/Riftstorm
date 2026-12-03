using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Vendors;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Stock generation of the vendors: determinism, row constraints, quality, level bands, row selection and restock.</summary>
    public sealed class VendorStockTests
    {
        private const int WeaponTypeAxe = 1;
        private const int WeaponTypeMace = 3;
        private const int ClothMaterial = 1;
        private const int PlateMaterial = 9;

        /// <summary>Returns the scripted numbers in order, then a number that fails every chance below 100 percent.</summary>
        private sealed class ScriptedRandom : DropRandom
        {
            private readonly Queue<double> m_Values;

            public ScriptedRandom(params double[] values) => m_Values = new Queue<double>(values);

            public override double NextUnit() => m_Values.Count > 0 ? m_Values.Dequeue() : 0.999;
        }

        private static readonly Dictionary<int, ItemTemplate> s_Templates = new();
        private static VendorGearPool s_Pool;

        /// <summary>Generated gear for levels 1..10 and qualities 2..6: axes, maces, cloth and plate chests, rings.</summary>
        private static VendorGearPool Pool()
        {
            if (s_Pool != null)
            {
                return s_Pool;
            }
            s_Pool = new VendorGearPool();
            int entry = 1000;
            for (int level = 1; level <= 10; level++)
            {
                for (int quality = ItemQuality.Common; quality <= ItemQuality.Legendary; quality++)
                {
                    Add(++entry, level, quality, EquipType.Weapon, WeaponTypeAxe, 0);
                    Add(++entry, level, quality, EquipType.Weapon, WeaponTypeMace, 0);
                    Add(++entry, level, quality, EquipType.Chest, 0, ClothMaterial);
                    Add(++entry, level, quality, EquipType.Chest, 0, PlateMaterial);
                    Add(++entry, level, quality, EquipType.Ring, 0, 0);
                }
            }
            return s_Pool;
        }

        private static void Add(int entry, int level, int quality, EquipType equipType, int weaponType, int armorType)
        {
            ItemTemplate template = new()
            {
                Entry = entry, RequiredLevel = level, Quality = quality, EquipType = equipType, WeaponType = weaponType,
                ArmorType = armorType, Generated = 1, SellPrice = 10 * level, BuyCostRatio = 3, StackCount = 1,
            };
            s_Templates[entry] = template;
            s_Pool.Add(template);
        }

        private static ItemInstance Create(int templateId, ulong seed)
        {
            ItemInstance instance = ItemInstance.FromTemplate(templateId);
            instance.SetAffix(0, (int)(seed % 1000UL) + 1, (byte)(seed % 100UL));
            return instance;
        }

        private static int PriceOf(ItemInstance item, VendorRandomRow row) => item.TemplateId;

        private static VendorRandomRow Row(int entry, EquipType equipType, int weaponType = 0, int armorPreference = 0,
            int minLevel = 0, int maxLevel = 0, float green = 100f, float blue = 50f, float gold = 5f, float purple = 1f)
        {
            return new VendorRandomRow
            {
                Entry = entry, NpcEntry = 1, EquipType = equipType, WeaponType = weaponType, ArmorPreference = armorPreference,
                MinLevel = minLevel, MaxLevel = maxLevel, GreenChance = green, BlueChance = blue, GoldChance = gold, PurpleChance = purple,
            };
        }

        private static List<VendorRandomRow> MixedRows()
        {
            List<VendorRandomRow> rows = new();
            for (int index = 0; index < 4; index++)
            {
                rows.Add(Row(10 + index, EquipType.Weapon, WeaponTypeAxe));
                rows.Add(Row(20 + index, EquipType.Chest, armorPreference: VendorSettings.HeavyPreference));
                rows.Add(Row(30 + index, EquipType.Ring));
            }
            return rows;
        }

        private static List<VendorStockItem> Roll(List<VendorRandomRow> rows, int buyerLevel, ulong seed, VendorSettings settings = null)
        {
            List<VendorStockItem> items = new();
            VendorStockRoller.Roll(rows, buyerLevel, Pool(), settings ?? VendorSettings.Default, seed, Create, PriceOf, items);
            return items;
        }

        [Test]
        public void Stock_IsTheSameForTheSameSeedAndDiffersForAnotherSeed()
        {
            List<VendorRandomRow> rows = MixedRows();

            List<VendorStockItem> first = Roll(rows, 5, 1234UL);
            List<VendorStockItem> again = Roll(rows, 5, 1234UL);
            List<VendorStockItem> other = Roll(rows, 5, 99UL);

            Assert.AreEqual(rows.Count, first.Count);
            int different = 0;
            for (int index = 0; index < first.Count; index++)
            {
                Assert.IsFalse(first[index].IsEmpty, $"row {index} found an item");
                Assert.AreEqual(first[index].Item, again[index].Item, $"row {index}");
                Assert.AreEqual(first[index].Price, again[index].Price, $"price of row {index}");
                different += first[index].Item.Equals(other[index].Item) ? 0 : 1;
            }
            Assert.Greater(different, 0, "another seed gives other items");
        }

        [Test]
        public void Stock_RowsKeepEquipTypeWeaponTypeArmorPreferenceAndLevelBand()
        {
            VendorSettings settings = VendorSettings.Default;
            List<VendorRandomRow> rows = new()
            {
                Row(1, EquipType.Weapon, WeaponTypeMace),
                Row(2, EquipType.Chest, armorPreference: VendorSettings.ClothPreference),
                Row(3, EquipType.Chest, armorPreference: VendorSettings.HeavyPreference),
                Row(4, EquipType.Ring, minLevel: 2, maxLevel: 3),
            };
            for (ulong seed = 1; seed <= 40; seed++)
            {
                List<VendorStockItem> items = Roll(rows, 6, seed);
                ItemTemplate mace = s_Templates[items[0].Item.TemplateId];
                ItemTemplate cloth = s_Templates[items[1].Item.TemplateId];
                ItemTemplate plate = s_Templates[items[2].Item.TemplateId];
                ItemTemplate ring = s_Templates[items[3].Item.TemplateId];

                Assert.AreEqual(EquipType.Weapon, mace.EquipType);
                Assert.AreEqual(WeaponTypeMace, mace.WeaponType);
                Assert.AreEqual(ClothMaterial, cloth.ArmorType);
                Assert.AreEqual(PlateMaterial, plate.ArmorType);
                Assert.AreEqual(EquipType.Ring, ring.EquipType);
                Assert.That(mace.RequiredLevel, Is.InRange(6 - settings.LevelBandBelow, 6 + settings.LevelBandAbove), "follows the buyer");
                Assert.That(ring.RequiredLevel, Is.InRange(2, 3), "keeps its own band");
            }
        }

        [Test]
        public void Stock_RowWithoutFittingTemplateYieldsAnEmptySlot()
        {
            List<VendorRandomRow> rows = new() { Row(1, EquipType.Helm), Row(2, EquipType.Ring) };

            List<VendorStockItem> items = Roll(rows, 5, 7UL);

            Assert.IsTrue(items[0].IsEmpty, "the pool has no helm");
            Assert.AreEqual(0, items[0].Price);
            Assert.IsFalse(items[1].IsEmpty);
        }

        [Test]
        public void Quality_ChancesAreTriedFromTheBestDown()
        {
            VendorSettings settings = VendorSettings.Default;
            VendorRandomRow row = Row(1, EquipType.Ring, green: 100f, blue: 50f, gold: 5f, purple: 1f);

            Assert.AreEqual(ItemQuality.Legendary, VendorStockRoller.RollQuality(row, settings, new ScriptedRandom(0.005)));
            Assert.AreEqual(ItemQuality.Epic, VendorStockRoller.RollQuality(row, settings, new ScriptedRandom(0.5, 0.04)));
            Assert.AreEqual(ItemQuality.Rare, VendorStockRoller.RollQuality(row, settings, new ScriptedRandom(0.5, 0.5, 0.49)));
            Assert.AreEqual(ItemQuality.Uncommon, VendorStockRoller.RollQuality(row, settings, new ScriptedRandom(0.5, 0.5, 0.5, 0.99)));
            Assert.AreEqual(ItemQuality.Common, VendorStockRoller.RollQuality(Row(2, EquipType.Ring, green: 0f, blue: 0f, gold: 0f, purple: 0f),
                settings, new ScriptedRandom(0.0, 0.0, 0.0, 0.0)));
        }

        [Test]
        public void Quality_FactorsOfTheRulesScaleTheRowChances()
        {
            VendorSettings noRares = VendorSettings.FromJson(
                "{\"quality\": {\"green_chance_factor\": 1.0, \"blue_chance_factor\": 0.0, \"gold_chance_factor\": 0.0, \"purple_chance_factor\": 0.0}}", null);
            VendorSettings allPurple = VendorSettings.FromJson("{\"quality\": {\"purple_chance_factor\": 100.0}}", null);
            VendorRandomRow row = Row(1, EquipType.Ring);

            for (int seed = 0; seed < 50; seed++)
            {
                Assert.AreEqual(ItemQuality.Uncommon, VendorStockRoller.RollQuality(row, noRares, new SeededDropRandom(seed)));
                Assert.AreEqual(ItemQuality.Legendary, VendorStockRoller.RollQuality(row, allPurple, new SeededDropRandom(seed)));
            }
        }

        [Test]
        public void LevelBand_FollowsTheBuyerOnlyForRowsWithoutBandUnlessTheRulesSaySo()
        {
            VendorSettings settings = VendorSettings.Default;
            VendorSettings following = VendorSettings.FromJson("{\"stock\": {\"banded_rows_follow_buyer\": true}}", null);
            VendorRandomRow free = Row(1, EquipType.Ring);
            VendorRandomRow banded = Row(2, EquipType.Ring, minLevel: 2, maxLevel: 5);

            VendorStockRoller.LevelBand(free, 10, settings, out int min, out int max);
            Assert.AreEqual((8, 11), (min, max));
            VendorStockRoller.LevelBand(free, 1, settings, out min, out max);
            Assert.AreEqual((1, 2), (min, max), "never below the lowest item level");
            VendorStockRoller.LevelBand(free, 60, settings, out min, out max);
            Assert.AreEqual((23, 25), (min, max), "a buyer above the gear levels gets the highest gear");
            VendorStockRoller.LevelBand(banded, 10, settings, out min, out max);
            Assert.AreEqual((2, 5), (min, max));
            VendorStockRoller.LevelBand(banded, 10, following, out min, out max);
            Assert.AreEqual((8, 11), (min, max));

            Assert.AreEqual(10, VendorStockRoller.StockLevel(new[] { banded, free }, 10, settings));
            Assert.AreEqual(25, VendorStockRoller.StockLevel(new[] { free }, 60, settings), "levels above the gear share one stock");
            Assert.AreEqual(0, VendorStockRoller.StockLevel(new[] { banded }, 10, settings), "one stock for every level");
        }

        [Test]
        public void SelectRows_KindsTakeTurnsUntilTheLimit()
        {
            List<VendorRandomRow> rows = new();
            for (int index = 0; index < 6; index++)
            {
                rows.Add(Row(index, EquipType.Chest));
            }
            rows.Add(Row(100, EquipType.Belt));
            VendorRandomRow gamble = Row(101, EquipType.Chest);
            gamble.PriceFactor = 3f;
            rows.Add(gamble);
            List<VendorRandomRow> selected = new();

            VendorCatalog.SelectRows(rows, 5, selected);

            CollectionAssert.AreEqual(new[] { 0, 100, 101, 1, 2 }, selected.ConvertAll(row => row.Entry));

            VendorCatalog.SelectRows(rows, 50, selected);
            Assert.AreEqual(rows.Count, selected.Count, "a limit above the rows shows them all");
        }

        [Test]
        public void Catalog_ListsAnItemOncePerVendorAndIgnoresRowsWithoutNpcOrKind()
        {
            VendorCatalog catalog = new();
            catalog.AddFixed(5, 914);
            catalog.AddFixed(5, 914);
            catalog.AddFixed(5, 0);
            catalog.AddFixed(0, 914);
            catalog.AddFixed(5, 915, price: 250);
            catalog.AddRandom(Row(1, EquipType.None));
            catalog.AddRandom(Row(2, EquipType.Ring));

            Assert.AreEqual(2, catalog.FixedGoods(5).Count);
            Assert.AreEqual(250, catalog.FixedPrice(5, 915), "the row names its price");
            Assert.AreEqual(0, catalog.FixedPrice(5, 914), "no row price: the rule of the item decides");
            Assert.AreEqual(0, catalog.FixedPrice(6, 915), "a price belongs to one vendor");
            Assert.AreEqual(1, catalog.RandomRows(1).Count);
            Assert.IsTrue(catalog.HasGoods(5));
            Assert.IsTrue(catalog.HasGoods(1));
            Assert.IsFalse(catalog.HasGoods(7));
            CollectionAssert.AreEquivalent(new[] { 5, 1 }, catalog.Npcs);
            Assert.AreEqual(0, catalog.ShownRows(7, 24).Count);
        }

        [Test]
        public void Stocks_ASoldItemStaysGoneUntilTheRestockReplacesTheStock()
        {
            VendorSettings settings = VendorSettings.Default;
            VendorStocks stocks = new(42UL);
            List<VendorRandomRow> rows = MixedRows();
            double start = 30.0;

            VendorStock stock = stocks.Get(7UL, rows, 5, start, Pool(), settings, Create, PriceOf);
            uint firstId = stock.Id;
            ItemInstance firstItem = stock.Items[0].Item;
            stock.MarkSold(0);
            VendorStock same = stocks.Get(7UL, rows, 5, start + settings.RestockSeconds - 31.0, Pool(), settings, Create, PriceOf);

            Assert.AreSame(stock, same, "players of one level share the stock");
            Assert.AreEqual(firstId, same.Id);
            Assert.IsTrue(same.Items[0].IsEmpty, "sold until the restock");
            Assert.IsFalse(same.Items[1].IsEmpty);

            VendorStock restocked = stocks.Get(7UL, rows, 5, start + settings.RestockSeconds, Pool(), settings, Create, PriceOf);

            Assert.AreNotEqual(firstId, restocked.Id, "a request that names the old stock is stale");
            Assert.IsFalse(restocked.Items[0].IsEmpty, "the sold slot is filled again");
            Assert.AreNotEqual(firstItem, restocked.Items[0].Item);
        }

        [Test]
        public void Stocks_DifferPerVendorAndBuyerLevelAndRepeatForTheSameServerSeed()
        {
            VendorSettings settings = VendorSettings.Default;
            List<VendorRandomRow> rows = MixedRows();
            VendorStocks stocks = new(42UL);
            VendorStocks sameSeed = new(42UL);

            VendorStock levelFive = stocks.Get(7UL, rows, 5, 0.0, Pool(), settings, Create, PriceOf);
            VendorStock levelSix = stocks.Get(7UL, rows, 6, 0.0, Pool(), settings, Create, PriceOf);
            VendorStock otherVendor = stocks.Get(8UL, rows, 5, 0.0, Pool(), settings, Create, PriceOf);
            VendorStock repeated = sameSeed.Get(7UL, rows, 5, 0.0, Pool(), settings, Create, PriceOf);

            Assert.AreNotEqual(levelFive.Id, levelSix.Id);
            Assert.AreNotEqual(levelFive.Id, otherVendor.Id);
            Assert.AreEqual(levelFive.Id, repeated.Id);
            for (int index = 0; index < levelFive.Items.Count; index++)
            {
                Assert.AreEqual(levelFive.Items[index].Item, repeated.Items[index].Item);
            }
        }

        [Test]
        public void Restock_CyclesAndRemainingTimeFollowTheClock()
        {
            Assert.AreEqual(0, VendorStocks.CycleAt(0.0, 600f));
            Assert.AreEqual(0, VendorStocks.CycleAt(599.9, 600f));
            Assert.AreEqual(1, VendorStocks.CycleAt(600.0, 600f));
            Assert.AreEqual(600f, VendorStocks.SecondsUntilRestock(0.0, 600f), 0.001f);
            Assert.AreEqual(150f, VendorStocks.SecondsUntilRestock(1050.0, 600f), 0.001f);
        }

        [Test]
        public void GearPool_PicksByWeightAndFallsBackToEvenChancesWhenNothingWeighs()
        {
            VendorGearPool pool = new();
            pool.Add(new ItemTemplate { Entry = 1, RequiredLevel = 1, Quality = 3, EquipType = EquipType.Chest, ArmorType = 1, Generated = 1 }, 0f);
            pool.Add(new ItemTemplate { Entry = 2, RequiredLevel = 1, Quality = 3, EquipType = EquipType.Chest, ArmorType = 2, Generated = 1 }, 5f);
            pool.Add(new ItemTemplate { Entry = 3, RequiredLevel = 1, Quality = 3, EquipType = EquipType.Chest, ArmorType = 3, Generated = 1 }, 0f);
            pool.Add(new ItemTemplate { Entry = 4, RequiredLevel = 1, Quality = 3, EquipType = EquipType.Chest, ArmorType = 2, Generated = 0 });
            VendorRandomRow chest = Row(1, EquipType.Chest);

            Assert.AreEqual(3, pool.Count, "only generated gear is stocked");
            for (int seed = 0; seed < 20; seed++)
            {
                Assert.AreEqual(2, pool.Pick(1, 3, chest, System.Array.Empty<int>(), new SeededDropRandom(seed)), "the only weighted material");
            }
            Assert.AreEqual(1, pool.Pick(1, 3, chest, new[] { 1, 3 }, new ScriptedRandom(0.1)), "no weight among the accepted: even chances");
            Assert.AreEqual(3, pool.Pick(1, 3, chest, new[] { 1, 3 }, new ScriptedRandom(0.9)));
            Assert.AreEqual(0, pool.Pick(2, 3, chest, System.Array.Empty<int>(), new ScriptedRandom(0.1)), "no gear of that level");
        }
    }
}
