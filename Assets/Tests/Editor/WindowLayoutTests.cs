using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.UI;
using Riftstorm.Game.UI.Character;
using Riftstorm.Game.UI.Inventory;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Pure layout helpers of the inventory and character windows.</summary>
    public sealed class WindowLayoutTests
    {
        private const float Slot = 48f;
        private const float Spacing = 8f;
        private const float Gap = 10f;
        private const float Preview = 200f;

        [Test]
        public void Sections_ListBackpackThenEquippedBagsAndSkipEmptyBagSlots()
        {
            List<InventorySection> sections = new();
            InventoryGridLayout.CollectSections(20, new[] { 6, 0, 12, 0 }, sections);

            Assert.AreEqual(3, sections.Count);
            Assert.AreEqual(BagLayout.Backpack, sections[0].Container);
            Assert.AreEqual(0, sections[0].Start);
            Assert.AreEqual(20, sections[0].Length);
            Assert.AreEqual(0, sections[1].Container);
            Assert.AreEqual(20, sections[1].Start);
            Assert.AreEqual(6, sections[1].Length);
            Assert.AreEqual(2, sections[2].Container);
            Assert.AreEqual(26, sections[2].Start);
            Assert.AreEqual(12, sections[2].Length);
        }

        [Test]
        public void Sections_CoverEverySlotOfTheLargestInventoryOnce()
        {
            List<InventorySection> sections = new();
            InventoryGridLayout.CollectSections(20, new[] { 24, 24, 24, 24 }, sections);

            int next = 0;
            foreach (InventorySection section in sections)
            {
                Assert.AreEqual(next, section.Start);
                next += section.Length;
            }
            Assert.AreEqual(116, next);
        }

        [TestCase(0, 10, 0)]
        [TestCase(1, 10, 1)]
        [TestCase(10, 10, 1)]
        [TestCase(11, 10, 2)]
        [TestCase(20, 10, 2)]
        [TestCase(24, 10, 3)]
        [TestCase(6, 0, 0)]
        public void Rows_RoundUpToFullRows(int slots, int columns, int expected)
        {
            Assert.AreEqual(expected, InventoryGridLayout.Rows(slots, columns));
        }

        [Test]
        public void CellAndOffset_AreInverse()
        {
            for (int offset = 0; offset < 24; offset++)
            {
                InventoryGridLayout.CellOf(offset, 10, out int row, out int column);
                Assert.Less(column, 10);
                Assert.AreEqual(offset, InventoryGridLayout.OffsetOf(row, column, 10));
            }
            InventoryGridLayout.CellOf(13, 10, out int thirteenRow, out int thirteenColumn);
            Assert.AreEqual(1, thirteenRow);
            Assert.AreEqual(3, thirteenColumn);
        }

        [Test]
        public void SlotPosition_StepsBySlotAndSpacing()
        {
            Assert.AreEqual(Vector2.zero, InventoryGridLayout.SlotPosition(0, 10, 44f, 4f));
            Assert.AreEqual(new Vector2(432f, 0f), InventoryGridLayout.SlotPosition(9, 10, 44f, 4f));
            Assert.AreEqual(new Vector2(0f, 48f), InventoryGridLayout.SlotPosition(10, 10, 44f, 4f));
        }

        [Test]
        public void Extent_HasNoSpacingAfterTheLastCell()
        {
            Assert.AreEqual(0f, InventoryGridLayout.Extent(0, 44f, 4f));
            Assert.AreEqual(44f, InventoryGridLayout.Extent(1, 44f, 4f));
            Assert.AreEqual(476f, InventoryGridLayout.Extent(10, 44f, 4f));
        }

        [Test]
        public void ContentHeight_AddsCaptionRowsAndSpacingBetweenSections()
        {
            List<InventorySection> sections = new();
            InventoryGridLayout.CollectSections(20, new[] { 6, 0, 0, 0 }, sections);

            float backpack = 20f + InventoryGridLayout.Extent(2, 44f, 4f);
            float pouch = 20f + InventoryGridLayout.Extent(1, 44f, 4f);
            Assert.AreEqual(backpack + 8f + pouch, InventoryGridLayout.ContentHeight(sections, 10, 44f, 4f, 20f, 8f));
        }

        [Test]
        public void Caption_NamesTheContainerAndItsSize()
        {
            Assert.AreEqual("Backpack \u2014 20", InventoryGridLayout.Caption("Backpack", 20));
        }

        [Test]
        public void PaperDoll_ShowsAllTwelveSlotsWithoutOverlap()
        {
            List<Rect> rects = new();
            for (EquipSlot slot = EquipSlot.Helm; slot <= EquipSlot.Ring2; slot++)
            {
                Assert.IsTrue(PaperDollLayout.TryGetSlotPosition(slot, Slot, Spacing, Gap, Preview, out Vector2 position), slot.ToString());
                rects.Add(new Rect(position, new Vector2(Slot, Slot)));
            }
            Rect preview = PaperDollLayout.PreviewRect(Slot, Spacing, Gap, Preview);
            Rect area = new(0f, 0f, PaperDollLayout.Width(Slot, Gap, Preview), PaperDollLayout.Height(Slot, Spacing));
            for (int first = 0; first < rects.Count; first++)
            {
                Assert.IsFalse(rects[first].Overlaps(preview), "slot over preview");
                Assert.GreaterOrEqual(rects[first].xMin, area.xMin);
                Assert.LessOrEqual(rects[first].xMax, area.xMax);
                Assert.LessOrEqual(rects[first].yMax, area.yMax);
                for (int second = first + 1; second < rects.Count; second++)
                {
                    Assert.IsFalse(rects[first].Overlaps(rects[second]), "slots overlap");
                }
            }
            Assert.IsFalse(PaperDollLayout.TryGetSlotPosition(EquipSlot.None, Slot, Spacing, Gap, Preview, out _));
        }

        [Test]
        public void PaperDoll_PutsArmourLeftJewelleryRightAndWeaponsCentredBelow()
        {
            PaperDollLayout.TryGetSlotPosition(EquipSlot.Helm, Slot, Spacing, Gap, Preview, out Vector2 helm);
            PaperDollLayout.TryGetSlotPosition(EquipSlot.Legs, Slot, Spacing, Gap, Preview, out Vector2 legs);
            PaperDollLayout.TryGetSlotPosition(EquipSlot.Hands, Slot, Spacing, Gap, Preview, out Vector2 hands);
            PaperDollLayout.TryGetSlotPosition(EquipSlot.MainHand, Slot, Spacing, Gap, Preview, out Vector2 mainHand);
            PaperDollLayout.TryGetSlotPosition(EquipSlot.Ranged, Slot, Spacing, Gap, Preview, out Vector2 ranged);
            float width = PaperDollLayout.Width(Slot, Gap, Preview);

            Assert.AreEqual(Vector2.zero, helm);
            Assert.AreEqual(new Vector2(0f, 4f * (Slot + Spacing)), legs);
            Assert.AreEqual(new Vector2(width - Slot, 0f), hands);
            Assert.AreEqual(PaperDollLayout.ColumnHeight(Slot, Spacing) + Spacing, mainHand.y);
            Assert.AreEqual(mainHand.x, width - (ranged.x + Slot), 0.001f);
        }

        [Test]
        public void PaperDoll_NamesEveryEmptySlot()
        {
            Assert.AreEqual("Head", PaperDollLayout.SlotLabel(EquipSlot.Helm));
            Assert.AreEqual("Waist", PaperDollLayout.SlotLabel(EquipSlot.Belt));
            Assert.AreEqual("Ring", PaperDollLayout.SlotLabel(EquipSlot.Ring2));
            Assert.AreEqual("Off Hand", PaperDollLayout.SlotLabel(EquipSlot.Offhand));
            for (EquipSlot slot = EquipSlot.Helm; slot <= EquipSlot.Ring2; slot++)
            {
                Assert.IsNotEmpty(PaperDollLayout.SlotLabel(slot));
            }
        }

        [Test]
        public void StatLines_SplitIntoColumnsWithEqualLineCount()
        {
            StringBuilder names = new();
            StringBuilder values = new();
            StatLineColumns.Split("Offense\nDamage\t14 (1.30s)\n\nArmor\t19", names, values);

            Assert.AreEqual("Offense\nDamage\n\nArmor", names.ToString());
            Assert.AreEqual("\n14 (1.30s)\n\n19", values.ToString());
        }

        [Test]
        public void StatLines_EmptyTextGivesEmptyColumns()
        {
            StringBuilder names = new("old");
            StringBuilder values = new("old");
            StatLineColumns.Split(null, names, values);

            Assert.AreEqual(0, names.Length);
            Assert.AreEqual(0, values.Length);
        }

        [Test]
        public void WindowStyle_ReadsHtmlColoursAndFallsBack()
        {
            Assert.AreEqual(new Color(1f, 0f, 0f, 1f), HudWindowStyle.Parse("#FF0000", Color.black));
            Assert.AreEqual(Color.black, HudWindowStyle.Parse("not a colour", Color.black));
            Assert.AreEqual(Color.black, HudWindowStyle.Parse(null, Color.black));
        }

        [Test]
        public void BagSlotsLine_StatesTheSize()
        {
            Assert.AreEqual("12 slots", ItemTooltipText.BagSlotsLine(12));
        }
    }
}
