using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Layout of the inventory and the rules of equipping and taking off bags (<see cref="BagLayout"/>, <see cref="BagRules"/>).</summary>
    public sealed class BagRulesTests
    {
        private const int Backpack = 4;
        private const int BagA = 100;
        private const int BagB = 200;
        private const int BagC = 300;

        private InventoryItem[] m_Slots;
        private ItemInstance[] m_Bags;
        private int[] m_Sizes;

        [SetUp]
        public void SetUp()
        {
            m_Slots = new InventoryItem[Backpack + 12];
            m_Bags = new ItemInstance[3];
            m_Sizes = new int[3];
        }

        private static InventoryItem Item(int templateId, int count = 1) => new(ItemInstance.FromTemplate(templateId), count);

        private void Wear(int bagSlot, int templateId, int size)
        {
            m_Bags[bagSlot] = ItemInstance.FromTemplate(templateId);
            m_Sizes[bagSlot] = size;
        }

        private int[] Ids() => Ids(m_Slots.Length);

        private int[] Ids(int count)
        {
            int[] ids = new int[count];
            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = m_Slots[index].TemplateId;
            }
            return ids;
        }

        private BagChangeResult Equip(int inventorySlot, int bagSlot, int size)
        {
            return BagRules.Equip(m_Slots, m_Bags, m_Sizes, Backpack, inventorySlot, bagSlot, size);
        }

        private BagChangeResult Unequip(int bagSlot, int inventorySlot)
        {
            return BagRules.Unequip(m_Slots, m_Bags, m_Sizes, Backpack, bagSlot, inventorySlot);
        }

        private void AssertUnchanged(int[] slotsBefore, int[] sizesBefore)
        {
            Assert.AreEqual(slotsBefore, Ids(), "slots");
            Assert.AreEqual(sizesBefore, m_Sizes, "bag sizes");
        }

        [Test]
        public void Capacity_IsTheBackpackPlusEveryEquippedBag()
        {
            Assert.AreEqual(20, BagLayout.Capacity(20, new[] { 0, 0, 0, 0 }));
            Assert.AreEqual(26, BagLayout.Capacity(20, new[] { 6, 0, 0, 0 }));
            Assert.AreEqual(54, BagLayout.Capacity(20, new[] { 6, 0, 8, 20 }));
        }

        [Test]
        public void Sections_AreContiguousInBagSlotOrder()
        {
            int[] sizes = { 6, 0, 8 };
            AssertSection(0, 20, BagLayout.Section(20, sizes, BagLayout.Backpack));
            AssertSection(20, 6, BagLayout.Section(20, sizes, 0));
            AssertSection(26, 0, BagLayout.Section(20, sizes, 1));
            AssertSection(26, 8, BagLayout.Section(20, sizes, 2));
            AssertSection(0, 0, BagLayout.Section(20, sizes, 3));
            Assert.IsTrue(BagLayout.Section(20, sizes, 2).Contains(33));
            Assert.IsFalse(BagLayout.Section(20, sizes, 2).Contains(34));
        }

        [TestCase(0, BagLayout.Backpack, 0)]
        [TestCase(19, BagLayout.Backpack, 19)]
        [TestCase(20, 0, 0)]
        [TestCase(25, 0, 5)]
        [TestCase(26, 2, 0)]
        [TestCase(33, 2, 7)]
        [TestCase(34, BagLayout.Outside, 0)]
        [TestCase(-1, BagLayout.Outside, 0)]
        public void ContainerOf_NamesTheBagAndThePositionInside(int slot, int expectedContainer, int expectedOffset)
        {
            Assert.AreEqual(expectedContainer, BagLayout.ContainerOf(20, new[] { 6, 0, 8 }, slot, out int offset));
            Assert.AreEqual(expectedOffset, offset);
        }

        private static void AssertSection(int start, int length, BagSection section)
        {
            Assert.AreEqual(start, section.Start, "start");
            Assert.AreEqual(length, section.Length, "length");
        }

        [Test]
        public void Equip_IntoAnEmptyBagSlot_TakesTheBagOutOfTheInventoryAndGrowsTheCapacity()
        {
            m_Slots[1] = Item(BagA);
            m_Slots[2] = Item(7);

            Assert.AreEqual(BagChangeResult.Ok, Equip(1, 0, 2));

            Assert.IsTrue(m_Slots[1].IsEmpty);
            Assert.AreEqual(7, m_Slots[2].TemplateId);
            Assert.AreEqual(BagA, m_Bags[0].TemplateId);
            Assert.AreEqual(Backpack + 2, BagLayout.Capacity(Backpack, m_Sizes));
        }

        [Test]
        public void Equip_ABagLyingInAnotherBag_IntoAnEmptyBagSlot_LeavesTheOtherItemsInPlace()
        {
            Wear(0, BagA, 2);
            m_Slots[4] = Item(BagB);
            m_Slots[5] = Item(7);

            Assert.AreEqual(BagChangeResult.Ok, Equip(4, 1, 3));

            Assert.AreEqual(new[] { 0, 0, 0, 0, 0, 7, 0, 0, 0 }, Ids(9));
            Assert.AreEqual(BagB, m_Bags[1].TemplateId);
        }

        [Test]
        public void Equip_OverALargerOrEqualBag_SwapsAndKeepsEveryItemInPlace()
        {
            Wear(0, BagA, 2);
            m_Slots[0] = Item(BagB);
            m_Slots[4] = Item(7);
            m_Slots[5] = Item(8);

            Assert.AreEqual(BagChangeResult.Ok, Equip(0, 0, 3));

            Assert.AreEqual(BagA, m_Slots[0].TemplateId, "the old bag lies where the new one came from");
            Assert.AreEqual(7, m_Slots[4].TemplateId);
            Assert.AreEqual(8, m_Slots[5].TemplateId);
            Assert.AreEqual(BagB, m_Bags[0].TemplateId);
            Assert.AreEqual(3, m_Sizes[0]);
        }

        [Test]
        public void Equip_OverASmallerBag_MovesTheItemsOfTheLostSlotsToTheLowestFreeSlots()
        {
            Wear(0, BagA, 3);
            m_Slots[0] = Item(BagB);
            m_Slots[1] = Item(5);
            m_Slots[4] = Item(7);
            m_Slots[5] = Item(8);
            m_Slots[6] = Item(9);

            Assert.AreEqual(BagChangeResult.Ok, Equip(0, 0, 1));

            Assert.AreEqual(new[] { BagA, 5, 8, 9, 7, 0, 0 }, Ids(7));
            Assert.AreEqual(1, m_Sizes[0]);
        }

        [Test]
        public void Equip_OverASmallerBag_WithoutRoomForTheLostItems_ChangesNothing()
        {
            Wear(0, BagA, 3);
            m_Slots[0] = Item(BagB);
            m_Slots[1] = Item(5);
            m_Slots[2] = Item(6);
            m_Slots[4] = Item(7);
            m_Slots[5] = Item(8);
            m_Slots[6] = Item(9);
            int[] slotsBefore = Ids();

            Assert.AreEqual(BagChangeResult.NoRoomForSmallerBag, Equip(0, 0, 1));

            AssertUnchanged(slotsBefore, new[] { 3, 0, 0 });
            Assert.AreEqual(BagA, m_Bags[0].TemplateId);
            Assert.AreEqual(BagRules.SmallerBagMessage, BagRules.Message(BagChangeResult.NoRoomForSmallerBag));
        }

        [Test]
        public void Equip_ABagLyingInTheBagItReplaces_PutsTheOldBagIntoTheNewOne()
        {
            Wear(0, BagA, 3);
            m_Slots[5] = Item(BagB);
            m_Slots[6] = Item(9);

            Assert.AreEqual(BagChangeResult.Ok, Equip(5, 0, 2));

            Assert.AreEqual(new[] { 9, 0, 0, 0, 0, BagA }, Ids(6), "the item of the lost slot moved to slot 0");
            Assert.AreEqual(BagB, m_Bags[0].TemplateId);
        }

        [Test]
        public void Equip_RefusesWhatIsNoBagOrNamesNoValidSlot()
        {
            Wear(0, BagA, 2);
            m_Slots[0] = Item(7);
            m_Slots[1] = Item(BagB, 2);
            m_Slots[2] = Item(BagB);
            int[] slotsBefore = Ids();

            Assert.AreEqual(BagChangeResult.NotABag, Equip(0, 1, 0));
            Assert.AreEqual(BagChangeResult.NotABag, Equip(1, 1, 4), "a stack is not one bag");
            Assert.AreEqual(BagChangeResult.Invalid, Equip(3, 1, 4), "empty slot");
            Assert.AreEqual(BagChangeResult.Invalid, Equip(2, -1, 4));
            Assert.AreEqual(BagChangeResult.Invalid, Equip(2, 3, 4));
            Assert.AreEqual(BagChangeResult.Invalid, Equip(-1, 1, 4));
            Assert.AreEqual(BagChangeResult.Invalid, Equip(Backpack + 2, 1, 4), "beyond the capacity");
            AssertUnchanged(slotsBefore, new[] { 2, 0, 0 });
            Assert.AreEqual(BagRules.NotABagMessage, BagRules.Message(BagChangeResult.NotABag));
            Assert.AreEqual(string.Empty, BagRules.Message(BagChangeResult.Invalid));
        }

        [Test]
        public void Unequip_WithRoom_MovesTheContentsLowestFreeSlotFirstAndPutsTheBagIntoTheNamedSlot()
        {
            Wear(0, BagA, 2);
            m_Slots[0] = Item(5);
            m_Slots[4] = Item(7);
            m_Slots[5] = Item(8);

            Assert.AreEqual(BagChangeResult.Ok, Unequip(0, 3));

            Assert.AreEqual(new[] { 5, 7, 8, BagA, 0, 0 }, Ids(6));
            Assert.IsTrue(m_Bags[0].IsEmpty);
            Assert.AreEqual(Backpack, BagLayout.Capacity(Backpack, m_Sizes));
        }

        [Test]
        public void Unequip_WithoutRoomForTheContents_IsRefusedAndChangesNothing()
        {
            Wear(0, BagA, 2);
            m_Slots[0] = Item(5);
            m_Slots[1] = Item(6);
            m_Slots[4] = Item(7);
            m_Slots[5] = Item(8);
            int[] slotsBefore = Ids();

            Assert.AreEqual(BagChangeResult.NoRoomForContents, Unequip(0, 3), "two items, one free slot besides the bag's");

            AssertUnchanged(slotsBefore, new[] { 2, 0, 0 });
            Assert.AreEqual(BagA, m_Bags[0].TemplateId);
            Assert.AreEqual("That bag is not empty and there is no room for its contents.",
                BagRules.Message(BagChangeResult.NoRoomForContents));
        }

        [Test]
        public void Unequip_RefusesItsOwnSectionAnOccupiedSlotAndInvalidSlots()
        {
            Wear(0, BagA, 2);
            m_Slots[0] = Item(5);
            int[] slotsBefore = Ids();

            Assert.AreEqual(BagChangeResult.TargetInsideBag, Unequip(0, 4));
            Assert.AreEqual(BagChangeResult.TargetOccupied, Unequip(0, 0));
            Assert.AreEqual(BagChangeResult.Invalid, Unequip(1, 1), "no bag in that slot");
            Assert.AreEqual(BagChangeResult.Invalid, Unequip(3, 1));
            Assert.AreEqual(BagChangeResult.Invalid, Unequip(0, -1));
            Assert.AreEqual(BagChangeResult.Invalid, Unequip(0, Backpack + 2), "beyond the capacity");
            AssertUnchanged(slotsBefore, new[] { 2, 0, 0 });
            Assert.AreEqual(BagRules.InsideItselfMessage, BagRules.Message(BagChangeResult.TargetInsideBag));
            Assert.AreEqual(BagRules.TargetOccupiedMessage, BagRules.Message(BagChangeResult.TargetOccupied));
        }

        [Test]
        public void Unequip_AMiddleBag_ShiftsTheFollowingBagsAndKeepsEveryItemInItsBag()
        {
            Wear(0, BagA, 2);
            Wear(1, BagB, 2);
            Wear(2, BagC, 2);
            m_Slots[4] = Item(10);
            m_Slots[5] = Item(11);
            m_Slots[9] = Item(12);

            Assert.AreEqual(BagChangeResult.Ok, Unequip(1, 8), "slot 8 = first slot of the third bag");

            Assert.AreEqual(new[] { 0, 0, 0, 0, 10, 11, BagB, 12, 0, 0 }, Ids(10));
            Assert.AreEqual(new[] { 2, 0, 2 }, m_Sizes);
            Assert.AreEqual(BagC, m_Bags[2].TemplateId);
            Assert.AreEqual(6, BagLayout.Section(Backpack, m_Sizes, 2).Start);
        }

        [Test]
        public void Equip_IntoAMiddleBagSlot_ShiftsTheFollowingBagsAndKeepsEveryItemInItsBag()
        {
            Wear(0, BagA, 2);
            Wear(2, BagC, 2);
            m_Slots[0] = Item(BagB);
            m_Slots[5] = Item(11);
            m_Slots[7] = Item(12);

            Assert.AreEqual(BagChangeResult.Ok, Equip(0, 1, 3));

            Assert.AreEqual(new[] { 0, 0, 0, 0, 0, 11, 0, 0, 0, 0, 12 }, Ids(11));
            Assert.AreEqual(new[] { 2, 3, 2 }, m_Sizes);
        }

        [Test]
        public void EquipNew_NeedsAnEmptyBagSlotAndABag()
        {
            ItemInstance bag = ItemInstance.FromTemplate(BagA);

            Assert.AreEqual(BagChangeResult.Ok, BagRules.EquipNew(m_Slots, m_Bags, m_Sizes, Backpack, 0, bag, 6));
            Assert.AreEqual(Backpack + 6, BagLayout.Capacity(Backpack, m_Sizes));
            Assert.AreEqual(BagChangeResult.Invalid, BagRules.EquipNew(m_Slots, m_Bags, m_Sizes, Backpack, 0, bag, 6), "occupied");
            Assert.AreEqual(BagChangeResult.Invalid, BagRules.EquipNew(m_Slots, m_Bags, m_Sizes, Backpack, 3, bag, 6));
            Assert.AreEqual(BagChangeResult.NotABag, BagRules.EquipNew(m_Slots, m_Bags, m_Sizes, Backpack, 1, bag, 0));
        }

        [Test]
        public void Take_RemovesEmptiedBagsSoThatOnlyTheBackpackIsLeft()
        {
            Wear(0, BagA, 2);
            Wear(2, BagC, 2);

            Assert.AreEqual(BagChangeResult.Ok, BagRules.Take(m_Slots, m_Bags, m_Sizes, Backpack, 0, out ItemInstance first));
            Assert.AreEqual(BagChangeResult.Invalid, BagRules.Take(m_Slots, m_Bags, m_Sizes, Backpack, 1, out _));
            Assert.AreEqual(BagChangeResult.Ok, BagRules.Take(m_Slots, m_Bags, m_Sizes, Backpack, 2, out ItemInstance last));

            Assert.AreEqual(BagA, first.TemplateId);
            Assert.AreEqual(BagC, last.TemplateId);
            Assert.AreEqual(Backpack, BagLayout.Capacity(Backpack, m_Sizes));
        }

        [Test]
        public void Pickup_FindsNoRoomBeyondTheCapacity()
        {
            const int capacity = 3;
            for (int slot = 0; slot < capacity; slot++)
            {
                m_Slots[slot] = Item(5);
            }

            int added = InventoryStacking.Add(m_Slots, capacity, ItemInstance.FromTemplate(7), 1, 1);

            Assert.AreEqual(0, added, "the list is longer than the capacity, but those slots are never filled");
            Assert.IsTrue(m_Slots[capacity].IsEmpty);
            Assert.AreEqual("Inventory is full.", GroundLootRules.Message(LootPickupResult.InventoryFull));
        }
    }
}
