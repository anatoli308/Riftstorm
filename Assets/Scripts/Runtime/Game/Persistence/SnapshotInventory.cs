using System;
using System.Collections.Generic;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Persistence
{
    /// <summary>
    /// Mapping between the inventory slot list (<see cref="BagLayout"/>: backpack, then every
    /// equipped bag) and the inventory of a saved character. Slots are saved relative to their
    /// container, so an item returns to the same place of the same bag. Pure.
    /// </summary>
    public static class SnapshotInventory
    {
        private const int NoSlot = -1;

        private static readonly List<InventoryItem> s_Displaced = new();

        /// <summary>Writes every filled slot below the capacity of the layout into <paramref name="results"/>.</summary>
        /// <param name="slots">Inventory slots in list order.</param>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSizes">Slots of the bag in each bag slot; 0 = no bag.</param>
        /// <param name="results">Receives the stacks; cleared first.</param>
        public static void Capture(IReadOnlyList<InventoryItem> slots, int backpackSlots, int[] bagSizes, List<SnapshotStack> results)
        {
            results.Clear();
            int capacity = Math.Min(slots.Count, BagLayout.Capacity(backpackSlots, bagSizes));
            for (int slot = 0; slot < capacity; slot++)
            {
                InventoryItem item = slots[slot];
                if (item.IsEmpty)
                {
                    continue;
                }
                int container = BagLayout.ContainerOf(backpackSlots, bagSizes, slot, out int offset);
                results.Add(new SnapshotStack
                {
                    Bag = container,
                    Slot = offset,
                    Count = item.Count,
                    Item = SnapshotItems.FromInstance(item.Instance),
                });
            }
        }

        /// <summary>
        /// Fills <paramref name="slots"/> for the layout of the bags that are equipped now. A stack
        /// whose container or position no longer exists, whose slot is taken or that exceeds the
        /// stack size goes to the lowest free slots; without a free slot it is lost and reported.
        /// Items whose template no longer exists are dropped and reported.
        /// </summary>
        /// <param name="stacks">Saved inventory.</param>
        /// <param name="slots">Receives the inventory, at least as long as the capacity; cleared first.</param>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSizes">Slots of the bag equipped in each bag slot; 0 = no bag.</param>
        /// <param name="findTemplate">Resolves an item entry; <c>null</c> for an unknown one.</param>
        /// <param name="affixExists">True for an affix entry of the catalog; <c>null</c> accepts every affix.</param>
        /// <param name="result">Receives dropped and lost items.</param>
        public static void Restore(IReadOnlyList<SnapshotStack> stacks, InventoryItem[] slots, int backpackSlots, int[] bagSizes,
            Func<int, ItemTemplate> findTemplate, Func<int, bool> affixExists, SnapshotApplyResult result)
        {
            Array.Clear(slots, 0, slots.Length);
            s_Displaced.Clear();
            int capacity = Math.Min(slots.Length, BagLayout.Capacity(backpackSlots, bagSizes));
            for (int index = 0; index < stacks.Count; index++)
            {
                SnapshotStack stack = stacks[index];
                if (!SnapshotItems.TryToInstance(stack.Item, findTemplate, affixExists, result,
                        out ItemInstance instance, out ItemTemplate template))
                {
                    continue;
                }
                int target = TargetSlot(stack, backpackSlots, bagSizes, capacity);
                Place(instance, stack.Count, template.IsStackable ? template.StackCount : 1, target, capacity, slots, result);
            }
            PlaceDisplaced(slots, capacity, result);
            s_Displaced.Clear();
        }

        private static int TargetSlot(SnapshotStack stack, int backpackSlots, int[] bagSizes, int capacity)
        {
            BagSection section = BagLayout.Section(backpackSlots, bagSizes, stack.Bag);
            int slot = section.Start + stack.Slot;
            return stack.Slot >= 0 && stack.Slot < section.Length && slot < capacity ? slot : NoSlot;
        }

        /// <summary>Puts the first stack of the item on its saved slot and queues every further one.</summary>
        private static void Place(in ItemInstance instance, int count, int stackSize, int target, int capacity,
            InventoryItem[] slots, SnapshotApplyResult result)
        {
            int remaining = Math.Max(1, count);
            bool first = true;
            // More stacks than slots never fit: bounds the loop for a broken count.
            for (int stackIndex = 0; remaining > 0 && stackIndex <= capacity; stackIndex++)
            {
                int pieces = Math.Min(remaining, stackSize);
                InventoryItem item = new(instance, pieces);
                if (first && target != NoSlot && slots[target].IsEmpty)
                {
                    slots[target] = item;
                }
                else
                {
                    s_Displaced.Add(item);
                }
                first = false;
                remaining -= pieces;
            }
            if (remaining > 0)
            {
                result.Lost($"{remaining} pieces of item {instance.TemplateId} exceed the inventory and were lost.");
            }
        }

        private static void PlaceDisplaced(InventoryItem[] slots, int capacity, SnapshotApplyResult result)
        {
            int free = 0;
            for (int index = 0; index < s_Displaced.Count; index++)
            {
                while (free < capacity && !slots[free].IsEmpty)
                {
                    free++;
                }
                InventoryItem item = s_Displaced[index];
                if (free >= capacity)
                {
                    result.Lost($"Item {item.TemplateId} x{item.Count} found no free inventory slot and was lost.");
                    continue;
                }
                slots[free] = item;
                result.Warn($"Item {item.TemplateId} x{item.Count} was moved to inventory slot {free}.");
            }
        }
    }
}
