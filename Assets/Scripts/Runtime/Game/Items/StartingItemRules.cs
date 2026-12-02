using System;
using System.Collections.Generic;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Items
{
    /// <summary>Where one starting item of a fresh character goes.</summary>
    public readonly struct StartingItemPlacement
    {
        /// <summary>Entry of the item template.</summary>
        public int Item { get; }

        /// <summary>Number of pieces.</summary>
        public int Count { get; }

        /// <summary>Slot the item is equipped in; <see cref="EquipSlot.None"/> = inventory.</summary>
        public EquipSlot Slot { get; }

        /// <summary>Creates the placement.</summary>
        public StartingItemPlacement(int item, int count, EquipSlot slot)
        {
            Item = item;
            Count = count;
            Slot = slot;
        }
    }

    /// <summary>
    /// Distributes the starting items of a class: an equippable item is equipped when its slot is
    /// still free and the character meets its requirements; everything else goes to the inventory.
    /// </summary>
    public static class StartingItemRules
    {
        /// <summary>Plans the placement of <paramref name="items"/> in list order.</summary>
        /// <param name="items">Starting items of the class.</param>
        /// <param name="findTemplate">Resolves an item entry; unknown entries are skipped.</param>
        /// <param name="characterLevel">Level of the character.</param>
        /// <param name="characterClassId">Class id of the character.</param>
        /// <param name="isSlotOccupied">True for slots that already hold an item; may be <c>null</c>.</param>
        /// <param name="results">Receives one placement per known item; cleared first.</param>
        public static void Plan(IReadOnlyList<StartingItem> items, Func<int, ItemTemplate> findTemplate,
            int characterLevel, int characterClassId, Func<EquipSlot, bool> isSlotOccupied, List<StartingItemPlacement> results)
        {
            results.Clear();
            if (items == null)
            {
                return;
            }
            int takenSlots = 0;
            for (int index = 0; index < items.Count; index++)
            {
                StartingItem item = items[index];
                ItemTemplate template = item.Count > 0 ? findTemplate(item.Item) : null;
                if (template == null)
                {
                    continue;
                }
                EquipSlot slot = EquipSlot.None;
                if (template.IsEquippable && item.Count == 1
                    && ItemRequirementRules.Check(template, characterLevel, characterClassId) == ItemRequirementResult.Ok)
                {
                    slot = FirstFreeSlot(template.EquipType, takenSlots, isSlotOccupied);
                }
                if (slot != EquipSlot.None)
                {
                    takenSlots |= 1 << (int)slot;
                }
                results.Add(new StartingItemPlacement(item.Item, item.Count, slot));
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
