namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Stacking rule of inventory slots: an item first tops up slots that hold the identical
    /// instance, then fills empty slots with up to one full stack each.
    /// </summary>
    public static class InventoryStacking
    {
        /// <summary>
        /// Adds <paramref name="count"/> pieces of <paramref name="instance"/> to the first
        /// <paramref name="slotCount"/> entries of <paramref name="slots"/>.
        /// </summary>
        /// <param name="slots">Slots to change in place.</param>
        /// <param name="slotCount">Number of slots in use.</param>
        /// <param name="instance">Item to add.</param>
        /// <param name="count">Pieces to add.</param>
        /// <param name="stackMax">Largest stack of this item; 1 for items that do not stack.</param>
        /// <returns>Pieces that found room; less than <paramref name="count"/> when the slots are full.</returns>
        public static int Add(InventoryItem[] slots, int slotCount, in ItemInstance instance, int count, int stackMax)
        {
            if (instance.IsEmpty || count <= 0)
            {
                return 0;
            }
            if (stackMax < 1)
            {
                stackMax = 1;
            }
            int remaining = count;
            for (int index = 0; index < slotCount && remaining > 0 && stackMax > 1; index++)
            {
                InventoryItem slot = slots[index];
                if (slot.IsEmpty || slot.Count >= stackMax || !slot.Instance.Equals(instance))
                {
                    continue;
                }
                int moved = System.Math.Min(remaining, stackMax - slot.Count);
                slots[index] = new InventoryItem(instance, slot.Count + moved);
                remaining -= moved;
            }
            for (int index = 0; index < slotCount && remaining > 0; index++)
            {
                if (!slots[index].IsEmpty)
                {
                    continue;
                }
                int moved = System.Math.Min(remaining, stackMax);
                slots[index] = new InventoryItem(instance, moved);
                remaining -= moved;
            }
            return count - remaining;
        }

        /// <summary>Number of empty slots among the first <paramref name="slotCount"/> entries.</summary>
        public static int CountEmpty(InventoryItem[] slots, int slotCount)
        {
            int empty = 0;
            for (int index = 0; index < slotCount; index++)
            {
                if (slots[index].IsEmpty)
                {
                    empty++;
                }
            }
            return empty;
        }

        /// <summary>True when a move names two different slots inside the inventory.</summary>
        /// <param name="fromSlot">Slot the item is taken from.</param>
        /// <param name="toSlot">Slot the item is put on.</param>
        /// <param name="slotCount">Number of slots of the inventory.</param>
        public static bool IsValidMove(int fromSlot, int toSlot, int slotCount)
        {
            return fromSlot != toSlot && fromSlot >= 0 && toSlot >= 0 && fromSlot < slotCount && toSlot < slotCount;
        }

        /// <summary>
        /// Puts the content of one slot onto another: an empty target takes the whole stack, a
        /// target holding the identical instance is topped up to <paramref name="stackMax"/> (the
        /// rest stays in the source), anything else swaps places.
        /// </summary>
        /// <param name="from">Source slot; changed in place.</param>
        /// <param name="to">Target slot; changed in place.</param>
        /// <param name="stackMax">Largest stack of the source item; 1 for items that do not stack.</param>
        /// <returns><c>false</c> without any change when the source is empty.</returns>
        public static bool Move(ref InventoryItem from, ref InventoryItem to, int stackMax)
        {
            if (from.IsEmpty)
            {
                return false;
            }
            bool merges = !to.IsEmpty && stackMax > 1 && to.Count < stackMax && to.Instance.Equals(from.Instance);
            if (merges)
            {
                int moved = System.Math.Min(from.Count, stackMax - to.Count);
                to = new InventoryItem(to.Instance, to.Count + moved);
                from = from.Count > moved ? new InventoryItem(from.Instance, from.Count - moved) : InventoryItem.Empty;
                return true;
            }
            InventoryItem previousTarget = to.IsEmpty ? InventoryItem.Empty : to;
            to = from;
            from = previousTarget;
            return true;
        }
    }
}
