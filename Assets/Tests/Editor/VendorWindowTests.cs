using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.UI;
using Riftstorm.Game.UI.Vendors;
using Riftstorm.Game.Vendors;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Vendor window: texts, price colouring, click decisions, sell instead of use, auto-close, the owner's trade session and the slot tree.</summary>
    public sealed class VendorWindowTests
    {
        private const ulong VendorA = 11UL;
        private const ulong VendorB = 22UL;

        private static readonly VendorSettings s_Settings = VendorSettings.Default;

        private static ItemTemplate Potion() => new()
        {
            Entry = 1, Name = "Minor Life Potion", SellPrice = 5f, BuyCostRatio = 3, StackCount = 20, Quality = 2, RequiredLevel = 1,
        };

        /// <summary>Entries above every shipped item: the slot tree is counted without loading icons.</summary>
        private const int UnknownItem = 1_900_000_000;

        private static VendorStockMessage SampleStock() => new()
        {
            VendorId = VendorA, NpcEntry = 128, StockId = 7, SecondsUntilRestock = 581f,
            FixedItems = new[] { UnknownItem + 1, UnknownItem + 2, UnknownItem + 3 }, FixedPrices = new[] { 15, 15, 40 },
            Rolled = new[]
            {
                ItemInstance.FromTemplate(UnknownItem + 4), ItemInstance.Empty, ItemInstance.FromTemplate(UnknownItem + 5), ItemInstance.Empty,
            },
            RolledPrices = new[] { 300, 0, 900, 0 },
            Buyback = new[] { ItemInstance.FromTemplate(UnknownItem + 6) }, BuybackCounts = new[] { 2 }, BuybackPrices = new[] { 11 },
        };

        // ---- Texts ----

        [Test]
        public void Title_IsTheVendorNameAndSubtitleItsSubname()
        {
            Assert.AreEqual("Vivien the Bookbinder", VendorHudText.Title(" Vivien the Bookbinder "));
            Assert.AreEqual(VendorHudText.DefaultTitle, VendorHudText.Title(null));
            Assert.AreEqual(VendorHudText.DefaultTitle, VendorHudText.Title("  "));
            Assert.AreEqual("Alchemist", VendorHudText.Subtitle("Alchemist"));
            Assert.AreEqual(string.Empty, VendorHudText.Subtitle(null));
        }

        [Test]
        public void SectionCaptions_NameTheBlockAndCountItsOffers()
        {
            Assert.AreEqual("Goods \u2014 12", VendorHudText.SectionCaption(VendorSection.Goods, 12));
            Assert.AreEqual("Rolled items \u2014 8", VendorHudText.SectionCaption(VendorSection.Rolled, 8));
            Assert.AreEqual("Buy back \u2014 2", VendorHudText.SectionCaption(VendorSection.Buyback, 2));
        }

        [Test]
        public void RolledCaption_ShowsTheRestockTimeWhileItRuns()
        {
            Assert.AreEqual("Rolled items \u2014 8 (new stock in 9:41)", VendorHudText.RolledCaption(8, 581f));
            Assert.AreEqual("Rolled items \u2014 8", VendorHudText.RolledCaption(8, 0f));
            Assert.AreEqual("Rolled items \u2014 8", VendorHudText.RolledCaption(8, -3f));
        }

        [TestCase(600f, "10:00")]
        [TestCase(59.2f, "1:00")]
        [TestCase(5f, "0:05")]
        [TestCase(-1f, "0:00")]
        public void Duration_IsMinutesAndSecondsWithStartedSecondsCountedWhole(float seconds, string expected)
        {
            Assert.AreEqual(expected, VendorHudText.Duration(seconds));
        }

        [Test]
        public void PriceTexts_AreThePlainNumberAndTheTooltipLines()
        {
            Assert.AreEqual("12500", VendorHudText.Price(12500));
            Assert.AreEqual("Price: 15 gold", VendorHudText.PriceLine(15, affordable: true));
            Assert.AreEqual($"<color={ItemTooltipText.UnmetColor}>Price: 15 gold</color>", VendorHudText.PriceLine(15, affordable: false));
            Assert.AreEqual("Sell: 25 gold", VendorHudText.SellLine(25));
            Assert.AreEqual(VendorHudText.CannotBeSold, VendorHudText.SellLine(0));
        }

        [Test]
        public void Tooltip_AVendorPriceLineReplacesTheSellValue()
        {
            ItemTooltipContext context = new() { PriceLine = VendorHudText.PriceLine(15, affordable: true) };
            string withPrice = ItemTooltipText.Build(Potion(), ItemInstance.FromTemplate(1), 1, context).Description;
            context.PriceLine = null;
            string plain = ItemTooltipText.Build(Potion(), ItemInstance.FromTemplate(1), 1, context).Description;

            StringAssert.EndsWith("Price: 15 gold", withPrice);
            StringAssert.DoesNotContain("Sell:", withPrice);
            StringAssert.Contains("Sell: 5 Gold", plain);
        }

        // ---- Rules ----

        [TestCase(15, 15, true)]
        [TestCase(15, 100, true)]
        [TestCase(15, 14, false)]
        [TestCase(0, 100, false)]
        [TestCase(-5, 100, false)]
        public void CanAfford_NeedsAPriceAndEnoughGold(int price, int gold, bool expected)
        {
            Assert.AreEqual(expected, VendorWindowRules.CanAfford(price, gold));
        }

        [TestCase(VendorSection.Goods, VendorWindowRules.LeftButton, false, true, VendorClickAction.BuyFixed, 1)]
        [TestCase(VendorSection.Goods, VendorWindowRules.RightButton, false, true, VendorClickAction.BuyFixed, 1)]
        [TestCase(VendorSection.Goods, VendorWindowRules.LeftButton, true, true, VendorClickAction.BuyFixed, VendorWindowRules.BulkBuyCount)]
        [TestCase(VendorSection.Goods, VendorWindowRules.RightButton, true, true, VendorClickAction.BuyFixed, VendorWindowRules.BulkBuyCount)]
        [TestCase(VendorSection.Goods, VendorWindowRules.LeftButton, true, false, VendorClickAction.BuyFixed, 1)]
        [TestCase(VendorSection.Rolled, VendorWindowRules.LeftButton, true, true, VendorClickAction.BuyRolled, 1)]
        [TestCase(VendorSection.Rolled, VendorWindowRules.RightButton, false, false, VendorClickAction.BuyRolled, 1)]
        [TestCase(VendorSection.Buyback, VendorWindowRules.LeftButton, true, true, VendorClickAction.BuyBack, 1)]
        [TestCase(VendorSection.Goods, 2, false, true, VendorClickAction.None, 0)]
        public void Click_BuysOneAndShiftOnAStackableFixedGoodBuysFive(VendorSection section, int button, bool shift, bool stackable,
            VendorClickAction action, int count)
        {
            VendorClick click = VendorWindowRules.Click(section, button, shift, stackable);
            Assert.AreEqual(action, click.Action);
            Assert.AreEqual(count, click.Count);
        }

        [Test]
        public void AffordableCount_IsCutByGoldRoomAndTheStack()
        {
            ItemTemplate potion = Potion();
            ItemTemplate sword = new() { Entry = 3, SellPrice = 100f, BuyCostRatio = 3, StackCount = 1, Quality = 4 };

            Assert.AreEqual(5, VendorWindowRules.AffordableCount(potion, 5, room: 20, gold: 75, s_Settings), "15 gold a piece");
            Assert.AreEqual(4, VendorWindowRules.AffordableCount(potion, 5, room: 20, gold: 74, s_Settings));
            Assert.AreEqual(2, VendorWindowRules.AffordableCount(potion, 5, room: 2, gold: 1000, s_Settings));
            Assert.AreEqual(0, VendorWindowRules.AffordableCount(potion, 5, room: 20, gold: 14, s_Settings));
            Assert.AreEqual(0, VendorWindowRules.AffordableCount(potion, 5, room: 0, gold: 1000, s_Settings));
            Assert.AreEqual(1, VendorWindowRules.AffordableCount(sword, 5, room: 20, gold: 1000, s_Settings), "does not stack");
            Assert.AreEqual(0, VendorWindowRules.AffordableCount(null, 5, room: 20, gold: 1000, s_Settings));
        }

        [Test]
        public void InventoryRightClick_SellsInsteadOfUsingWhileAVendorIsOpen()
        {
            Assert.AreEqual(InventoryRightClickAction.Use, VendorWindowRules.InventoryRightClick(vendorOpen: false));
            Assert.AreEqual(InventoryRightClickAction.Sell, VendorWindowRules.InventoryRightClick(vendorOpen: true));
        }

        [TestCase(true, true, 3.9f, VendorCloseReason.None)]
        [TestCase(true, true, 4f, VendorCloseReason.None)]
        [TestCase(true, true, 4.1f, VendorCloseReason.OutOfRange)]
        [TestCase(true, false, 1f, VendorCloseReason.VendorGone)]
        [TestCase(false, true, 1f, VendorCloseReason.PlayerDead)]
        [TestCase(false, false, 99f, VendorCloseReason.PlayerDead)]
        public void CloseReason_ClosesForADeadPlayerAGoneVendorAndBeyondTheRange(bool playerAlive, bool vendorTrades, float distance,
            VendorCloseReason expected)
        {
            Assert.AreEqual(expected, VendorWindowRules.CloseReason(playerAlive, vendorTrades, distance, s_Settings.InteractRangeCells));
        }

        // ---- Session ----

        [Test]
        public void Session_OpensWithTheAnswerToARequestAndTakesItsUpdates()
        {
            VendorSession session = new();
            Assert.IsFalse(session.IsOpen);
            Assert.IsFalse(session.Accept(VendorA), "nobody asked");

            session.NoteRequested(VendorA);
            Assert.IsFalse(session.IsOpen, "the server has not answered yet");
            Assert.IsTrue(session.Accept(VendorA));
            Assert.IsTrue(session.IsOpen);
            Assert.AreEqual(VendorA, session.VendorId);
            Assert.IsTrue(session.Accept(VendorA), "stock update of the open trade");
            Assert.IsFalse(session.Accept(VendorB), "another vendor nobody asked for");
            Assert.IsFalse(session.Accept(0UL));
        }

        [Test]
        public void Session_AfterCloseALateUpdateDoesNotReopenTheTrade()
        {
            VendorSession session = new();
            session.NoteRequested(VendorA);
            session.Accept(VendorA);

            session.Close();

            Assert.IsFalse(session.IsOpen);
            Assert.AreEqual(0UL, session.VendorId);
            Assert.IsFalse(session.Accept(VendorA));
            Assert.IsFalse(session.IsOpen);
        }

        [Test]
        public void Session_AnUpdateOfTheOpenTradeKeepsTheRequestForAnotherVendor()
        {
            VendorSession session = new();
            session.NoteRequested(VendorA);
            session.Accept(VendorA);

            session.NoteRequested(VendorB);
            Assert.IsTrue(session.Accept(VendorA));
            Assert.AreEqual(VendorA, session.VendorId);
            Assert.IsTrue(session.Accept(VendorB), "the answer to the second request switches the trade");
            Assert.AreEqual(VendorB, session.VendorId);
            Assert.IsFalse(session.Accept(VendorA), "the first vendor is no longer open");
        }

        // ---- Message and slot tree ----

        [Test]
        public void StockMessage_CreateCopiesGoodsRolledStockAndBuyback()
        {
            ItemTemplate ring = new()
            {
                Entry = 900, RequiredLevel = 1, Quality = ItemQuality.Common, EquipType = EquipType.Ring, Generated = 1, StackCount = 1,
            };
            VendorGearPool pool = new();
            pool.Add(ring);
            List<VendorRandomRow> rows = new()
            {
                new VendorRandomRow { Entry = 1, NpcEntry = 128, EquipType = EquipType.Ring, MinLevel = 1, MaxLevel = 1 },
                new VendorRandomRow { Entry = 2, NpcEntry = 128, EquipType = EquipType.Ring, MinLevel = 1, MaxLevel = 1 },
            };
            VendorStock stock = new VendorStocks(5UL).Get(VendorA, rows, 1, 0.0, pool, s_Settings,
                (templateId, seed) => ItemInstance.FromTemplate(templateId), (item, row) => 30 + row.Entry);
            stock.MarkSold(1);
            List<VendorBuybackEntry> buyback = new() { new VendorBuybackEntry(ItemInstance.FromTemplate(42), 3, 12) };

            VendorStockMessage message = VendorStockMessage.Create(VendorA, 128, new[] { 1, 7 }, stock, buyback, 99f, (npc, entry) => entry * 10);

            Assert.AreEqual(VendorA, message.VendorId);
            Assert.AreEqual(128, message.NpcEntry);
            Assert.AreEqual(stock.Id, message.StockId);
            Assert.AreEqual(99f, message.SecondsUntilRestock);
            CollectionAssert.AreEqual(new[] { 1, 7 }, message.FixedItems);
            CollectionAssert.AreEqual(new[] { 10, 70 }, message.FixedPrices);
            Assert.AreEqual(900, message.Rolled[0].TemplateId);
            Assert.IsTrue(message.Rolled[1].IsEmpty, "the sold slot keeps its index");
            CollectionAssert.AreEqual(new[] { 31, 0 }, message.RolledPrices);
            Assert.AreEqual(42, message.Buyback[0].TemplateId);
            CollectionAssert.AreEqual(new[] { 3 }, message.BuybackCounts);
            CollectionAssert.AreEqual(new[] { 12 }, message.BuybackPrices);
        }

        [Test]
        public void StockView_BuildsOneSlotPerOfferAndLeavesSoldRolledItemsOut()
        {
            VisualElement root = new();
            VendorStockView view = new(root, new VendorWindowConfig());

            view.Show(SampleStock(), gold: 20);

            Assert.AreEqual(3, view.SlotCount(VendorSection.Goods));
            Assert.AreEqual(2, view.SlotCount(VendorSection.Rolled));
            Assert.AreEqual(1, view.SlotCount(VendorSection.Buyback));
            Assert.AreEqual(3, SlotsIn(root, VendorSection.Goods));
            Assert.AreEqual(2, SlotsIn(root, VendorSection.Rolled));
            Assert.AreEqual(1, SlotsIn(root, VendorSection.Buyback));
            Assert.AreEqual(6, root.Query<VisualElement>(VendorStockView.SlotName).ToList().Count);
        }

        [Test]
        public void StockView_ANewStockReplacesTheSlotsAndAnEmptyBlockDisappears()
        {
            VisualElement root = new();
            VendorStockView view = new(root, new VendorWindowConfig());
            view.Show(SampleStock(), gold: 20);

            VendorStockMessage afterPurchase = SampleStock();
            afterPurchase.Rolled[0] = ItemInstance.Empty;
            afterPurchase.Rolled[2] = ItemInstance.Empty;
            afterPurchase.Buyback = new ItemInstance[0];
            afterPurchase.BuybackCounts = new int[0];
            afterPurchase.BuybackPrices = new int[0];
            view.Show(afterPurchase, gold: 20);

            Assert.AreEqual(3, view.SlotCount(VendorSection.Goods));
            Assert.AreEqual(0, view.SlotCount(VendorSection.Rolled));
            Assert.AreEqual(0, view.SlotCount(VendorSection.Buyback));
            Assert.IsNull(root.Q<VisualElement>(VendorStockView.BlockName(VendorSection.Rolled)));
            Assert.IsNull(root.Q<VisualElement>(VendorStockView.BlockName(VendorSection.Buyback)));
            Assert.AreEqual(3, root.Query<VisualElement>(VendorStockView.SlotName).ToList().Count);
        }

        [Test]
        public void ShippedVendorWindowConfig_EqualsTheDefaults()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "interface", VendorWindowConfigLoader.FileName);
            VendorWindowConfig shipped = JsonUtility.FromJson<VendorWindowConfig>(File.ReadAllText(path));

            Assert.AreEqual(JsonUtility.ToJson(new VendorWindowConfig()), JsonUtility.ToJson(shipped));
        }

        private static int SlotsIn(VisualElement root, VendorSection section)
        {
            VisualElement block = root.Q<VisualElement>(VendorStockView.BlockName(section));
            return block != null ? block.Query<VisualElement>(VendorStockView.SlotName).ToList().Count : 0;
        }
    }
}
