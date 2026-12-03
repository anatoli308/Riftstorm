using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Vendors;
using Unity.Collections;
using Unity.Netcode;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Prices, validation of buy/sell/buy-back requests, the buy-back list and the wire format of the stock message.</summary>
    public sealed class VendorTradeTests
    {
        private static readonly VendorSettings s_Settings = VendorSettings.Default;

        private static ItemTemplate Potion(float sellPrice = 5f, int ratio = 3) => new()
        {
            Entry = 1, SellPrice = sellPrice, BuyCostRatio = ratio, StackCount = 5, Quality = 2, RequiredLevel = 1,
        };

        private static ItemInstance WithAffixes(int templateId, int affixes)
        {
            ItemInstance instance = ItemInstance.FromTemplate(templateId);
            for (int slot = 0; slot < affixes; slot++)
            {
                instance.SetAffix(slot, 100 + slot, 50);
            }
            return instance;
        }

        private static VendorAccess InReach => new(playerAlive: true, vendorTrades: true, distanceCells: 2f);

        [Test]
        public void SellPrice_IsTheTemplateValueTimesCountRoundedDownAndAtLeastOne()
        {
            ItemInstance plain = ItemInstance.FromTemplate(1);

            Assert.AreEqual(5, VendorPrices.SellPrice(Potion(), plain, 1, s_Settings));
            Assert.AreEqual(25, VendorPrices.SellPrice(Potion(), plain, 5, s_Settings));
            Assert.AreEqual(59, VendorPrices.SellPrice(Potion(59.6f), plain, 1, s_Settings), "rounded down");
            Assert.AreEqual(298, VendorPrices.SellPrice(Potion(59.6f), plain, 5, s_Settings), "the fraction counts for the stack");
            Assert.AreEqual(1, VendorPrices.SellPrice(Potion(0.4f), plain, 1, s_Settings), "anything of value brings one gold");
        }

        [Test]
        public void SellPrice_ItemsWithoutValueCannotBeSoldUnlessTheFallbackGivesThemOne()
        {
            ItemTemplate worthless = new() { Entry = 2, SellPrice = 0f, Quality = 4, RequiredLevel = 10 };
            ItemInstance plain = ItemInstance.FromTemplate(2);
            VendorSettings fallback = VendorSettings.FromJson("{\"prices\": {\"unpriced_value_per_level\": 2.0}}", null);

            Assert.AreEqual(0, VendorPrices.SellPrice(worthless, plain, 1, s_Settings));
            Assert.AreEqual(0, VendorPrices.SellPrice(null, plain, 1, s_Settings));
            Assert.AreEqual(0, VendorPrices.SellPrice(Potion(), plain, 0, s_Settings));
            Assert.AreEqual(80, VendorPrices.SellPrice(worthless, plain, 1, fallback), "2 x level 10 x quality 4");
        }

        [Test]
        public void SellPrice_GrowsWithEveryRolledModifier()
        {
            ItemTemplate sword = new() { Entry = 3, SellPrice = 100f, BuyCostRatio = 3, Quality = 4 };

            Assert.AreEqual(100, VendorPrices.SellPrice(sword, WithAffixes(3, 0), 1, s_Settings));
            Assert.AreEqual(120, VendorPrices.SellPrice(sword, WithAffixes(3, 2), 1, s_Settings));
            Assert.AreEqual(160, VendorPrices.SellPrice(sword, WithAffixes(3, 6), 1, s_Settings));
            Assert.AreEqual(360, VendorPrices.BuyPrice(sword, WithAffixes(3, 2), 1, 1f, s_Settings));
        }

        [Test]
        public void BuyPrice_UsesTheItemRatioElseTheMultiplierAndTheRowFactor()
        {
            ItemInstance plain = ItemInstance.FromTemplate(1);
            VendorSettings flat = VendorSettings.FromJson(
                "{\"prices\": {\"use_item_buy_cost_ratio\": false, \"buy_price_multiplier\": 2.0}}", null);

            Assert.AreEqual(15, VendorPrices.BuyPrice(Potion(), plain, 1, 1f, s_Settings), "5 x ratio 3");
            Assert.AreEqual(75, VendorPrices.BuyPrice(Potion(), plain, 5, 1f, s_Settings));
            Assert.AreEqual(20, VendorPrices.BuyPrice(Potion(ratio: 0), plain, 1, 1f, s_Settings), "no ratio: multiplier 4");
            Assert.AreEqual(10, VendorPrices.BuyPrice(Potion(), plain, 1, 1f, flat), "ratio switched off");
            Assert.AreEqual(45, VendorPrices.BuyPrice(Potion(), plain, 1, 3f, s_Settings), "gamble row");
            Assert.AreEqual(179, VendorPrices.BuyPrice(Potion(59.6f), plain, 1, 1f, s_Settings), "rounded up");
            Assert.AreEqual(1, VendorPrices.BuyPrice(Potion(0f), plain, 1, 1f, s_Settings), "never free");
            Assert.AreEqual(0, VendorPrices.BuyPrice(null, plain, 1, 1f, s_Settings));
            Assert.GreaterOrEqual(VendorPrices.BuyPrice(Potion(ratio: 1), plain, 5, 1f, s_Settings),
                VendorPrices.SellPrice(Potion(ratio: 1), plain, 5, s_Settings), "buying and selling back never earns gold");
        }

        [Test]
        public void FixedBuyPrice_IsTheRowPricePerPieceElseTheRuleOfTheItem()
        {
            Assert.AreEqual(15, VendorPrices.FixedBuyPrice(Potion(), 0, 1, s_Settings), "no row price: 5 x ratio 3");
            Assert.AreEqual(75, VendorPrices.FixedBuyPrice(Potion(), 0, 5, s_Settings));
            Assert.AreEqual(250, VendorPrices.FixedBuyPrice(Potion(), 250, 1, s_Settings), "the row price replaces the rule");
            Assert.AreEqual(750, VendorPrices.FixedBuyPrice(Potion(0f), 250, 3, s_Settings), "per piece");
            Assert.AreEqual(GoldRules.MaxGold, VendorPrices.FixedBuyPrice(Potion(), int.MaxValue, 5, s_Settings), "capped, no overflow");
            Assert.AreEqual(0, VendorPrices.FixedBuyPrice(null, 250, 1, s_Settings));
            Assert.AreEqual(0, VendorPrices.FixedBuyPrice(Potion(), 250, 0, s_Settings));
        }

        [Test]
        public void Access_NeedsALivingPlayerATradingVendorAndReach()
        {
            float edge = s_Settings.InteractRangeCells + s_Settings.ServerRangeToleranceCells;

            Assert.AreEqual(VendorResult.Ok, VendorTrade.CheckAccess(InReach, s_Settings));
            Assert.AreEqual(VendorResult.Ok, VendorTrade.CheckAccess(new VendorAccess(true, true, edge), s_Settings));
            Assert.AreEqual(VendorResult.TooFar, VendorTrade.CheckAccess(new VendorAccess(true, true, edge + 0.01f), s_Settings));
            Assert.AreEqual(VendorResult.VendorGone, VendorTrade.CheckAccess(new VendorAccess(true, false, 1f), s_Settings), "dead or despawned vendor");
            Assert.AreEqual(VendorResult.PlayerDead, VendorTrade.CheckAccess(new VendorAccess(false, true, 1f), s_Settings));
        }

        [Test]
        public void BuyFixed_ChecksOfferGoldAndRoom()
        {
            Assert.AreEqual(VendorResult.Ok, VendorTrade.CheckBuyFixed(InReach, s_Settings, true, 15, 15, true));
            Assert.AreEqual(VendorResult.NotSoldHere, VendorTrade.CheckBuyFixed(InReach, s_Settings, false, 15, 100, true));
            Assert.AreEqual(VendorResult.NotEnoughGold, VendorTrade.CheckBuyFixed(InReach, s_Settings, true, 15, 14, true));
            Assert.AreEqual(VendorResult.InventoryFull, VendorTrade.CheckBuyFixed(InReach, s_Settings, true, 15, 100, false));
            Assert.AreEqual(VendorResult.TooFar, VendorTrade.CheckBuyFixed(new VendorAccess(true, true, 50f), s_Settings, true, 15, 100, true));
        }

        [Test]
        public void BuyRolled_RefusesStaleStockSoldSlotsMissingGoldAndFullBags()
        {
            Assert.AreEqual(VendorResult.Ok, VendorTrade.CheckBuyRolled(InReach, s_Settings, true, true, false, 200, 200, true));
            Assert.AreEqual(VendorResult.StockChanged, VendorTrade.CheckBuyRolled(InReach, s_Settings, false, true, false, 200, 500, true));
            Assert.AreEqual(VendorResult.NotSoldHere, VendorTrade.CheckBuyRolled(InReach, s_Settings, true, false, true, 0, 500, false));
            Assert.AreEqual(VendorResult.SoldOut, VendorTrade.CheckBuyRolled(InReach, s_Settings, true, true, true, 0, 500, false));
            Assert.AreEqual(VendorResult.NotEnoughGold, VendorTrade.CheckBuyRolled(InReach, s_Settings, true, true, false, 200, 199, true));
            Assert.AreEqual(VendorResult.InventoryFull, VendorTrade.CheckBuyRolled(InReach, s_Settings, true, true, false, 200, 200, false));
            Assert.AreEqual(VendorResult.VendorGone,
                VendorTrade.CheckBuyRolled(new VendorAccess(true, false, 1f), s_Settings, true, true, false, 200, 200, true));
            Assert.AreEqual(VendorResult.TooFar,
                VendorTrade.CheckBuyRolled(new VendorAccess(true, true, 9f), s_Settings, true, true, false, 200, 200, true));
        }

        [Test]
        public void Sell_NeedsTheNamedItemInTheSlotAndAValue()
        {
            Assert.AreEqual(VendorResult.Ok, VendorTrade.CheckSell(InReach, s_Settings, true, 5));
            Assert.AreEqual(VendorResult.CannotSell, VendorTrade.CheckSell(InReach, s_Settings, false, 5), "slot changed");
            Assert.AreEqual(VendorResult.CannotSell, VendorTrade.CheckSell(InReach, s_Settings, true, 0), "worthless");
            Assert.AreEqual(VendorResult.TooFar, VendorTrade.CheckSell(new VendorAccess(true, true, 50f), s_Settings, true, 5));
            Assert.AreEqual(VendorResult.VendorGone, VendorTrade.CheckSell(new VendorAccess(true, false, 1f), s_Settings, true, 5));
        }

        [Test]
        public void BuyBack_CostsWhatWasPaidAndNeedsTheEntryGoldAndRoom()
        {
            Assert.AreEqual(VendorResult.Ok, VendorTrade.CheckBuyBack(InReach, s_Settings, true, 25, 25, true));
            Assert.AreEqual(VendorResult.StockChanged, VendorTrade.CheckBuyBack(InReach, s_Settings, false, 25, 100, true));
            Assert.AreEqual(VendorResult.NotEnoughGold, VendorTrade.CheckBuyBack(InReach, s_Settings, true, 25, 24, true));
            Assert.AreEqual(VendorResult.InventoryFull, VendorTrade.CheckBuyBack(InReach, s_Settings, true, 25, 100, false));
        }

        [Test]
        public void BuybackList_KeepsTheNewestEntriesInFront()
        {
            List<VendorBuybackEntry> entries = new();
            for (int item = 1; item <= 4; item++)
            {
                VendorBuyback.Add(entries, new VendorBuybackEntry(ItemInstance.FromTemplate(item), item, item * 10), 3);
            }

            Assert.AreEqual(3, entries.Count);
            Assert.AreEqual(4, entries[0].Item.TemplateId);
            Assert.AreEqual(2, entries[2].Item.TemplateId, "the oldest entry fell out");
            Assert.AreEqual(40, entries[0].Price);
            Assert.IsTrue(VendorBuyback.Holds(entries, 0, 4));
            Assert.IsFalse(VendorBuyback.Holds(entries, 0, 3), "the list changed under the request");
            Assert.IsFalse(VendorBuyback.Holds(entries, 3, 2));
            Assert.IsFalse(VendorBuyback.Holds(entries, -1, 4));

            VendorBuyback.Add(entries, new VendorBuybackEntry(ItemInstance.FromTemplate(9), 1, 1), 0);
            Assert.AreEqual(0, entries.Count, "buy-back switched off");
        }

        [Test]
        public void Messages_EveryRefusalHasATextAndSuccessHasNone()
        {
            Assert.AreEqual(string.Empty, VendorTrade.Message(VendorResult.Ok));
            Assert.AreEqual("You are too far away.", VendorTrade.Message(VendorResult.TooFar));
            Assert.AreEqual("You do not have enough gold.", VendorTrade.Message(VendorResult.NotEnoughGold));
            foreach (VendorResult result in System.Enum.GetValues(typeof(VendorResult)))
            {
                if (result != VendorResult.Ok)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(VendorTrade.Message(result)), result.ToString());
                }
            }
        }

        [Test]
        public void StockMessage_SurvivesTheWire()
        {
            VendorStockMessage message = new()
            {
                VendorId = 77UL, NpcEntry = 128, StockId = 0xDEADBEEF, SecondsUntilRestock = 123.5f,
                FixedItems = new[] { 1, 7 }, FixedPrices = new[] { 15, 15 },
                Rolled = new[] { WithAffixes(5000, 3), ItemInstance.Empty, WithAffixes(5001, 6) }, RolledPrices = new[] { 300, 0, 900 },
                Buyback = new[] { WithAffixes(42, 1) }, BuybackCounts = new[] { 2 }, BuybackPrices = new[] { 11 },
            };
            using FastBufferWriter writer = new(1024, Allocator.Temp);
            writer.WriteNetworkSerializable(message);
            using FastBufferReader reader = new(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out VendorStockMessage read);

            Assert.AreEqual(77UL, read.VendorId);
            Assert.AreEqual(128, read.NpcEntry);
            Assert.AreEqual(0xDEADBEEF, read.StockId);
            Assert.AreEqual(123.5f, read.SecondsUntilRestock);
            CollectionAssert.AreEqual(message.FixedItems, read.FixedItems);
            CollectionAssert.AreEqual(message.FixedPrices, read.FixedPrices);
            CollectionAssert.AreEqual(message.Rolled, read.Rolled);
            Assert.IsTrue(read.Rolled[1].IsEmpty, "a sold slot stays empty");
            CollectionAssert.AreEqual(message.RolledPrices, read.RolledPrices);
            CollectionAssert.AreEqual(message.Buyback, read.Buyback);
            CollectionAssert.AreEqual(message.BuybackCounts, read.BuybackCounts);
            CollectionAssert.AreEqual(message.BuybackPrices, read.BuybackPrices);
        }

        [Test]
        public void StockMessage_WithoutGoodsReadsAsEmptyLists()
        {
            using FastBufferWriter writer = new(256, Allocator.Temp);
            writer.WriteNetworkSerializable(new VendorStockMessage { VendorId = 1UL });
            using FastBufferReader reader = new(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out VendorStockMessage read);

            Assert.AreEqual(0, read.FixedItems.Length);
            Assert.AreEqual(0, read.Rolled.Length);
            Assert.AreEqual(0, read.Buyback.Length);
        }
    }
}
