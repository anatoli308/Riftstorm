using System;
using System.Collections.Generic;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Items
{
    /// <summary>Where one starting item of a fresh character goes.</summary>
    public readonly struct StartingItemPlacement
    {
        /// <summary>Value of <see cref="BagSlot"/> for an item that is no equipped bag.</summary>
        public const int NoBagSlot = -1;

        /// <summary>Entry of the item template.</summary>
        public int Item { get; }

        /// <summary>Number of pieces.</summary>
        public int Count { get; }

        /// <summary>Slot the item is equipped in; <see cref="EquipSlot.None"/> = inventory or bag slot.</summary>
        public EquipSlot Slot { get; }

        /// <summary>Bag slot a bag is equipped in; <see cref="NoBagSlot"/> otherwise.</summary>
        public int BagSlot { get; }

        /// <summary>Creates the placement.</summary>
        public StartingItemPlacement(int item, int count, EquipSlot slot, int bagSlot = NoBagSlot)
        {
            Item = item;
            Count = count;
            Slot = slot;
            BagSlot = bagSlot;
        }
    }

    /// <summary>
    /// Distributes the starting items of a character: an equippable item is equipped when its slot is
    /// still free and the character meets its requirements, a bag goes into the next free bag slot;
    /// everything else goes to the inventory.
    /// </summary>
    public static class StartingItemRules
    {
        /// <summary>Plans the placement of <paramref name="items"/> in list order.</summary>
        /// <param name="items">Starting items of a character.</param>
        /// <param name="findTemplate">Resolves an item entry; unknown entries are skipped.</param>
        /// <param name="characterLevel">Level of the character.</param>
        /// <param name="isSlotOccupied">True for slots that already hold an item; may be <c>null</c>.</param>
        /// <param name="results">Receives one placement per known item; cleared first.</param>
        /// <param name="bagSlotCount">Bag slots of the fresh character, all empty; bags fill them in list order.</param>
        public static void Plan(IReadOnlyList<StartingItem> items, Func<int, ItemTemplate> findTemplate,
            int characterLevel, Func<EquipSlot, bool> isSlotOccupied, List<StartingItemPlacement> results, int bagSlotCount = 0)
        {
            results.Clear();
            if (items == null)
            {
                return;
            }
            int takenSlots = 0;
            int takenBagSlots = 0;
            for (int index = 0; index < items.Count; index++)
            {
                StartingItem item = items[index];
                ItemTemplate template = item.Count > 0 ? findTemplate(item.Item) : null;
                if (template == null)
                {
                    continue;
                }
                bool mayWear = item.Count == 1
                    && ItemRequirementRules.Check(template, characterLevel) == ItemRequirementResult.Ok;
                EquipSlot slot = EquipSlot.None;
                if (template.IsEquippable && mayWear)
                {
                    slot = FirstFreeSlot(template.EquipType, takenSlots, isSlotOccupied);
                }
                if (slot != EquipSlot.None)
                {
                    takenSlots |= 1 << (int)slot;
                }
                int bagSlot = template.IsBag && mayWear && takenBagSlots < bagSlotCount
                    ? takenBagSlots++
                    : StartingItemPlacement.NoBagSlot;
                results.Add(new StartingItemPlacement(item.Item, item.Count, slot, bagSlot));
            }
        }

        private static EquipSlot FirstFreeSlot(EquipType type, int takenSlots, Func<EquipSlot, bool> isSlotOccupied)
        {
            EquipSlot slot = type.ToEquipSlot();
            if (IsFree(slot, takenSlots, isSlotOccupied))
            {
                return slot;
            }
            return slot == EquipSlot.Ring1 && IsFree(EquipSlot.Ring2, takenSlots, isSlotOccupied) ? EquipSlot.Ring2 : EquipSlot.None;
        }

        private static bool IsFree(EquipSlot slot, int takenSlots, Func<EquipSlot, bool> isSlotOccupied)
        {
            return slot != EquipSlot.None
                && (takenSlots & (1 << (int)slot)) == 0
                && (isSlotOccupied == null || !isSlotOccupied(slot));
        }
    }
}
