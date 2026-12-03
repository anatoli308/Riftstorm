namespace Riftstorm.Game.Items
{
    /// <summary>The slots one container of the inventory (the backpack or an equipped bag) occupies in the slot list.</summary>
    public readonly struct BagSection
    {
        /// <summary>First inventory slot of the section.</summary>
        public int Start { get; }

        /// <summary>Number of slots; 0 for an empty bag slot.</summary>
        public int Length { get; }

        /// <summary>Creates the section.</summary>
        public BagSection(int start, int length)
        {
            Start = start;
            Length = length;
        }

        /// <summary>True when inventory slot <paramref name="slot"/> lies in the section.</summary>
        public bool Contains(int slot) => slot >= Start && slot < Start + Length;
    }

    /// <summary>
    /// Layout of the inventory slot list: the backpack first, then the slots of each equipped bag
    /// in bag-slot order, without gaps. Pure.
    /// </summary>
    public static class BagLayout
    {
        /// <summary>Container id of the backpack; bag slots are 0 and above.</summary>
        public const int Backpack = -1;

        /// <summary>Container id of an inventory slot beyond the capacity.</summary>
        public const int Outside = -2;

        /// <summary>Usable slots: the backpack plus every equipped bag.</summary>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSizes">Slots of the bag in each bag slot; 0 = no bag.</param>
        public static int Capacity(int backpackSlots, int[] bagSizes)
        {
            int capacity = backpackSlots;
            for (int index = 0; index < bagSizes.Length; index++)
            {
                capacity += bagSizes[index];
            }
            return capacity;
        }

        /// <summary>Slots of the bag in <paramref name="bagSlot"/>; an unknown bag slot has none.</summary>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSizes">Slots of the bag in each bag slot; 0 = no bag.</param>
        /// <param name="bagSlot">Bag slot, or <see cref="Backpack"/>.</param>
        public static BagSection Section(int backpackSlots, int[] bagSizes, int bagSlot)
        {
            if (bagSlot == Backpack)
            {
                return new BagSection(0, backpackSlots);
            }
            if (bagSlot < 0 || bagSlot >= bagSizes.Length)
            {
                return default;
            }
            int start = backpackSlots;
            for (int index = 0; index < bagSlot; index++)
            {
                start += bagSizes[index];
            }
            return new BagSection(start, bagSizes[bagSlot]);
        }

        /// <summary>Container an inventory slot belongs to and its position inside that container.</summary>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSizes">Slots of the bag in each bag slot; 0 = no bag.</param>
        /// <param name="slot">Inventory slot.</param>
        /// <param name="offset">Position inside the container; 0 for <see cref="Outside"/>.</param>
        /// <returns><see cref="Backpack"/>, a bag slot, or <see cref="Outside"/>.</returns>
        public static int ContainerOf(int backpackSlots, int[] bagSizes, int slot, out int offset)
        {
            offset = slot;
            if (slot >= 0 && slot < backpackSlots)
            {
                return Backpack;
            }
            int start = backpackSlots;
            for (int index = 0; index < bagSizes.Length && slot >= start; index++)
            {
                if (slot < start + bagSizes[index])
                {
                    offset = slot - start;
                    return index;
                }
                start += bagSizes[index];
            }
            offset = 0;
            return Outside;
        }
    }
}
