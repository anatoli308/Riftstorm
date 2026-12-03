using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Items;
using Riftstorm.Game.Persistence;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Items and the inventory of a saved character: <see cref="SnapshotItems"/>,
    /// <see cref="SnapshotInventory"/> and the refusals of <see cref="CharacterPersistence.Apply"/>.
    /// </summary>
    public sealed class SnapshotInventoryTests
    {
        private const int Backpack = 4;
        private const int Sword = 16;
        private const int Helm = 14;
        private const int Potion = 7;
        private const int PotionStack = 20;
        private const int RemovedItem = 999;
        private const int RemovedAffix = 55;

        private static readonly Dictionary<int, ItemTemplate> s_Templates = new()
        {
            [Sword] = new ItemTemplate { Entry = Sword, StackCount = 1, EquipType = EquipType.Weapon },
            [Helm] = new ItemTemplate { Entry = Helm, StackCount = 1, EquipType = EquipType.Helm },
            [Potion] = new ItemTemplate { Entry = Potion, StackCount = PotionStack },
        };

        private SnapshotApplyResult m_Result;

        [SetUp]
        public void SetUp()
        {
            m_Result = new SnapshotApplyResult();
        }

        private static ItemTemplate Find(int entry) => s_Templates.TryGetValue(entry, out ItemTemplate template) ? template : null;

        private static bool AffixExists(int affixId) => affixId != RemovedAffix;

        private static InventoryItem Stack(int templateId, int count = 1) => new(ItemInstance.FromTemplate(templateId), count);

        private static ItemInstance RolledSword()
        {
            ItemInstance sword = ItemInstance.FromTemplate(Sword);
            sword.Rarity = ItemRarity.Epic;
            sword.EnchantLevel = 3;
            sword.Gem1Id = 4001;
            sword.Gem3Id = 4003;
            sword.SetAffix(0, 120001, 77);
            sword.SetAffix(3, 301, 0);
            sword.SetAffix(5, 302, 100);
            return sword;
        }

        private InventoryItem[] Restore(List<SnapshotStack> stacks, params int[] bagSizes)
        {
            InventoryItem[] slots = new InventoryItem[Backpack + 12];
            SnapshotInventory.Restore(stacks, slots, Backpack, bagSizes, Find, AffixExists, m_Result);
            return slots;
        }

        private static string[] Layout(InventoryItem[] slots, int count)
        {
            string[] layout = new string[count];
            for (int index = 0; index < count; index++)
            {
                layout[index] = slots[index].IsEmpty ? "-" : slots[index].TemplateId + "x" + slots[index].Count;
            }
            return layout;
        }

        // ---- items ----

        [Test]
        public void RolledItem_SurvivesSnapshotAndJson()
        {
            CharacterSnapshot snapshot = new();
            snapshot.Equipment.Add(new SnapshotSlotItem { Slot = (int)EquipSlot.MainHand, Item = SnapshotItems.FromInstance(RolledSword()) });
            Assert.That(CharacterSnapshotCodec.TryFromJson(CharacterSnapshotCodec.ToJson(snapshot), out CharacterSnapshot read, out string error), Is.True, error);

            bool restored = SnapshotItems.TryToInstance(read.Equipment[0].Item, Find, AffixExists, m_Result,
                out ItemInstance instance, out ItemTemplate template);

            Assert.That(restored, Is.True);
            Assert.That(instance, Is.EqualTo(RolledSword()));
            Assert.That(template.Entry, Is.EqualTo(Sword));
            Assert.That(m_Result.Warnings, Is.Empty);
        }

        [Test]
        public void PlainItem_IsSavedWithoutOptionalParts()
        {
            SnapshotItem item = SnapshotItems.FromInstance(ItemInstance.FromTemplate(Potion));

            Assert.That(new[] { item.Template, item.Rarity, item.Enchant }, Is.EqualTo(new[] { Potion, 0, 0 }));
            Assert.That(item.Affixes, Is.Null);
            Assert.That(item.Gems, Is.Null);
        }

        [Test]
        public void ItemWhoseTemplateNoLongerExists_IsDroppedAndCounted()
        {
            bool restored = SnapshotItems.TryToInstance(new SnapshotItem { Template = RemovedItem }, Find, AffixExists, m_Result,
                out ItemInstance instance, out ItemTemplate template);

            Assert.That(restored, Is.False);
            Assert.That(instance.IsEmpty, Is.True);
            Assert.That(template, Is.Null);
            Assert.That(m_Result.DroppedItems, Is.EqualTo(1));
            Assert.That(m_Result.Warnings[0], Does.Contain(RemovedItem.ToString()));
            Assert.That(SnapshotItems.TryToInstance(null, Find, AffixExists, m_Result, out ItemInstance _, out ItemTemplate _), Is.False);
        }

        [Test]
        public void AffixThatNoLongerExistsOrHasNoSlot_IsDroppedAlone()
        {
            SnapshotItem item = new()
            {
                Template = Sword,
                Affixes = new List<SnapshotAffix>
                {
                    new() { Slot = 0, Id = RemovedAffix, Score = 50 },
                    new() { Slot = 1, Id = 120002, Score = 60 },
                    new() { Slot = 6, Id = 120003, Score = 70 },
                    new() { Slot = 2, Id = 0, Score = 80 },
                    null,
                },
            };

            Assert.That(SnapshotItems.TryToInstance(item, Find, AffixExists, m_Result, out ItemInstance instance, out ItemTemplate _), Is.True);

            Assert.That(instance.AffixCount, Is.EqualTo(1));
            Assert.That(instance.GetAffix(1), Is.EqualTo((120002, (byte)60)));
            Assert.That(m_Result.Warnings.Count, Is.EqualTo(2));
            Assert.That(m_Result.DroppedItems, Is.EqualTo(0));
        }

        [Test]
        public void WithoutAnAffixCatalog_EveryAffixIsKept()
        {
            SnapshotItem item = new() { Template = Sword, Affixes = new List<SnapshotAffix> { new() { Slot = 4, Id = RemovedAffix, Score = 9 } } };

            Assert.That(SnapshotItems.TryToInstance(item, Find, null, m_Result, out ItemInstance instance, out ItemTemplate _), Is.True);

            Assert.That(instance.GetAffix(4), Is.EqualTo((RemovedAffix, (byte)9)));
        }

        [Test]
        public void OutOfRangeRolls_AreClamped()
        {
            SnapshotItem item = new()
            {
                Template = Sword, Rarity = 99, Enchant = 999, Gems = new[] { 70000, -5 },
                Affixes = new List<SnapshotAffix> { new() { Slot = 0, Id = 120001, Score = 250 } },
            };

            Assert.That(SnapshotItems.TryToInstance(item, Find, AffixExists, m_Result, out ItemInstance instance, out ItemTemplate _), Is.True);

            Assert.That(instance.Rarity, Is.EqualTo(ItemRarity.Legendary));
            Assert.That(instance.EnchantLevel, Is.EqualTo(byte.MaxValue));
            Assert.That(instance.GetAffix(0).score, Is.EqualTo(100));
            Assert.That(new[] { instance.Gem0Id, instance.Gem1Id, instance.Gem2Id, instance.Gem3Id }, Is.EqualTo(new ushort[] { ushort.MaxValue, 0, 0, 0 }));
        }

        // ---- inventory layout ----

        [Test]
        public void Capture_AddressesEverySlotRelativeToItsBag()
        {
            InventoryItem[] slots = new InventoryItem[Backpack + 12];
            slots[1] = Stack(Potion, 5);
            slots[Backpack + 3] = Stack(Helm);
            slots[Backpack + 4 + 2] = new InventoryItem(RolledSword(), 1);
            slots[Backpack + 11] = Stack(Helm);
            List<SnapshotStack> stacks = new() { new SnapshotStack() };

            SnapshotInventory.Capture(slots, Backpack, new[] { 4, 0, 6 }, stacks);

            Assert.That(stacks.ConvertAll(stack => stack.Bag + "/" + stack.Slot + ":" + stack.Item.Template + "x" + stack.Count),
                Is.EqualTo(new[] { "-1/1:7x5", "0/3:14x1", "2/2:16x1" }), "slot 15 lies beyond the capacity of 14");
        }

        [Test]
        public void CaptureJsonRestore_WithTheSameBags_GivesTheSameSlots()
        {
            InventoryItem[] slots = new InventoryItem[Backpack + 12];
            slots[0] = Stack(Potion, PotionStack);
            slots[3] = Stack(Helm);
            slots[Backpack + 1] = new InventoryItem(RolledSword(), 1);
            slots[Backpack + 4 + 5] = Stack(Potion, 2);
            CharacterSnapshot snapshot = new();
            SnapshotInventory.Capture(slots, Backpack, new[] { 4, 0, 6 }, snapshot.Inventory);
            Assert.That(CharacterSnapshotCodec.TryFromJson(CharacterSnapshotCodec.ToJson(snapshot), out CharacterSnapshot read, out string error), Is.True, error);

            InventoryItem[] restored = Restore(read.Inventory, 4, 0, 6);

            Assert.That(restored, Is.EqualTo(slots));
            Assert.That(m_Result.Warnings, Is.Empty);
        }

        [Test]
        public void ItemOfAMissingBag_GoesToTheLowestFreeSlot_OtherBagsKeepTheirContent()
        {
            List<SnapshotStack> stacks = new()
            {
                new SnapshotStack { Bag = SnapshotStack.Backpack, Slot = 0, Item = new SnapshotItem { Template = Helm } },
                new SnapshotStack { Bag = 0, Slot = 2, Item = new SnapshotItem { Template = Sword } },
                new SnapshotStack { Bag = 2, Slot = 1, Count = 3, Item = new SnapshotItem { Template = Potion } },
            };

            InventoryItem[] restored = Restore(stacks, 0, 0, 6);

            Assert.That(Layout(restored, 10), Is.EqualTo(new[] { "14x1", "16x1", "-", "-", "-", "7x3", "-", "-", "-", "-" }));
            Assert.That(m_Result.Warnings.Count, Is.EqualTo(1));
            Assert.That(m_Result.Warnings[0], Does.Contain(Sword.ToString()));
            Assert.That(m_Result.LostItems, Is.EqualTo(0));
        }

        [Test]
        public void ItemBeyondASmallerBagOrOutsideEveryContainer_GoesToAFreeSlot()
        {
            List<SnapshotStack> stacks = new()
            {
                new SnapshotStack { Bag = 0, Slot = 5, Item = new SnapshotItem { Template = Sword } },
                new SnapshotStack { Bag = 7, Slot = 0, Item = new SnapshotItem { Template = Helm } },
                new SnapshotStack { Bag = SnapshotStack.Backpack, Slot = -1, Count = 2, Item = new SnapshotItem { Template = Potion } },
                new SnapshotStack { Bag = SnapshotStack.Backpack, Slot = 0, Item = new SnapshotItem { Template = Helm } },
            };

            InventoryItem[] restored = Restore(stacks, 3, 0, 0);

            Assert.That(Layout(restored, 7), Is.EqualTo(new[] { "14x1", "16x1", "14x1", "7x2", "-", "-", "-" }));
            Assert.That(m_Result.Warnings.Count, Is.EqualTo(3));
        }

        [Test]
        public void ItemWithoutAnyFreeSlot_IsLostAndCounted()
        {
            List<SnapshotStack> stacks = new();
            for (int slot = 0; slot < Backpack; slot++)
            {
                stacks.Add(new SnapshotStack { Bag = SnapshotStack.Backpack, Slot = slot, Item = new SnapshotItem { Template = Helm } });
            }
            stacks.Add(new SnapshotStack { Bag = 1, Slot = 0, Item = new SnapshotItem { Template = Sword } });

            InventoryItem[] restored = Restore(stacks, 0, 0, 0);

            Assert.That(Layout(restored, 5), Is.EqualTo(new[] { "14x1", "14x1", "14x1", "14x1", "-" }), "nothing beyond the capacity");
            Assert.That(m_Result.LostItems, Is.EqualTo(1));
            Assert.That(m_Result.Warnings[0], Does.Contain(Sword.ToString()));
        }

        [Test]
        public void ItemWhoseTemplateNoLongerExists_LeavesItsSlotEmpty()
        {
            List<SnapshotStack> stacks = new()
            {
                new SnapshotStack { Slot = 0, Item = new SnapshotItem { Template = RemovedItem } },
                new SnapshotStack { Slot = 2, Item = new SnapshotItem { Template = Helm } },
            };

            InventoryItem[] restored = Restore(stacks, 0, 0, 0);

            Assert.That(Layout(restored, Backpack), Is.EqualTo(new[] { "-", "-", "14x1", "-" }));
            Assert.That(m_Result.DroppedItems, Is.EqualTo(1));
            Assert.That(m_Result.LostItems, Is.EqualTo(0));
        }

        [Test]
        public void StackAboveTheStackSizeAndTwoStacksOnOneSlot_AreSpread()
        {
            List<SnapshotStack> stacks = new()
            {
                new SnapshotStack { Slot = 1, Count = (2 * PotionStack) + 5, Item = new SnapshotItem { Template = Potion } },
                new SnapshotStack { Slot = 1, Count = 0, Item = new SnapshotItem { Template = Helm } },
            };

            InventoryItem[] restored = Restore(stacks, 2, 0, 0);

            Assert.That(Layout(restored, 6), Is.EqualTo(new[] { "7x20", "7x20", "7x5", "14x1", "-", "-" }));
            Assert.That(m_Result.LostItems, Is.EqualTo(0));
        }

        [Test]
        public void BrokenCount_FillsTheInventoryAndReportsTheRest()
        {
            List<SnapshotStack> stacks = new() { new SnapshotStack { Slot = 0, Count = int.MaxValue, Item = new SnapshotItem { Template = Helm } } };

            InventoryItem[] restored = Restore(stacks, 0, 0, 0);

            Assert.That(Layout(restored, 5), Is.EqualTo(new[] { "14x1", "14x1", "14x1", "14x1", "-" }));
            Assert.That(m_Result.LostItems, Is.GreaterThan(0));
        }

        // ---- position and refusals ----

        [TestCase(0f, 0f, true)]
        [TestCase(63.9f, 12f, true)]
        [TestCase(64f, 12f, false)]
        [TestCase(12f, 64f, false)]
        [TestCase(-0.1f, 5f, false)]
        [TestCase(float.NaN, 5f, false)]
        [TestCase(5f, float.PositiveInfinity, false)]
        public void SavedCell_IsOnTheMapOnlyInsideItsCells(float x, float y, bool expected)
        {
            Assert.That(CharacterPersistence.IsOnMap(new SnapshotPosition { Map = 1, X = x, Y = y }, 64), Is.EqualTo(expected));
            Assert.That(CharacterPersistence.IsOnMap(null, 64), Is.False);
        }

        [Test]
        public void Apply_RefusesANewerSnapshotAndAnUnspawnedPlayer_WithoutTouchingAnything()
        {
            GameObject player = new("SnapshotTestPlayer") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                SnapshotApplyResult newer = CharacterPersistence.Apply(player, new CharacterSnapshot { Version = CharacterSnapshot.CurrentVersion + 1 });
                SnapshotApplyResult unspawned = CharacterPersistence.Apply(player, new CharacterSnapshot());
                SnapshotApplyResult nothing = CharacterPersistence.Apply(null, new CharacterSnapshot());
                SnapshotApplyResult noSnapshot = CharacterPersistence.Apply(player, null);

                Assert.That(newer.Applied, Is.False);
                Assert.That(newer.Error, Does.Contain("version"));
                Assert.That(unspawned.Applied, Is.False);
                Assert.That(unspawned.Error, Does.Contain("spawned"));
                Assert.That(nothing.Applied, Is.False);
                Assert.That(noSnapshot.Applied, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void ApplyResult_CountsDroppedAndLostItems()
        {
            m_Result.Warn("repaired");
            m_Result.Dropped("dropped");
            m_Result.Lost("lost");

            Assert.That(m_Result.Applied, Is.True);
            Assert.That(m_Result.Error, Is.Null);
            Assert.That(m_Result.Warnings, Is.EqualTo(new[] { "repaired", "dropped", "lost" }));
            Assert.That(new[] { m_Result.DroppedItems, m_Result.LostItems }, Is.EqualTo(new[] { 1, 1 }));
            Assert.That(SnapshotApplyResult.Refused("why").Error, Is.EqualTo("why"));
        }
    }
}
