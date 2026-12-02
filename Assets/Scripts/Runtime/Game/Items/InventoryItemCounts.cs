using System;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Questions about all stacks of one item template in an inventory, for consumables on the
    /// action bar: how many pieces there are and which slot is used first.
    /// </summary>
    public static class InventoryItemCounts
    {
        /// <summary>Result of <see cref="FirstSlotOf"/> when the inventory holds no such item.</summary>
        public const int NoSlot = -1;

        /// <summary>Sum of the pieces of <paramref name="templateId"/> over all slots.</summary>
        /// <param name="slotAt">Content of an inventory slot.</param>
        /// <param name="slotCount">Number of inventory slots.</param>
        /// <param name="templateId">Item template to count.</param>
        public static int TotalOf(Func<int, InventoryItem> slotAt, int slotCount, int templateId)
        {
            int total = 0;
            for (int index = 0; index < slotCount; index++)
            {
                InventoryItem item = slotAt(index);
                if (!item.IsEmpty && item.TemplateId == templateId)
                {
                    total += item.Count;
                }
            }
            return total;
        }

        /// <summary>Lowest slot that holds <paramref name="templateId"/>, or <see cref="NoSlot"/>.</summary>
        /// <param name="slotAt">Content of an inventory slot.</param>
        /// <param name="slotCount">Number of inventory slots.</param>
        /// <param name="templateId">Item template to find.</param>
        public static int FirstSlotOf(Func<int, InventoryItem> slotAt, int slotCount, int templateId)
        {
            for (int index = 0; index < slotCount; index++)
            {
                InventoryItem item = slotAt(index);
                if (!item.IsEmpty && item.TemplateId == templateId)
                {
                    return index;
                }
            }
            return NoSlot;
        }
    }
}
