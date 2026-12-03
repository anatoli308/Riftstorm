using System.Collections.Generic;

namespace Riftstorm.Game.Items
{
    /// <summary>Outcome of equipping or taking off a bag.</summary>
    public enum BagChangeResult
    {
        /// <summary>The bags and the inventory were changed.</summary>
        Ok = 0,
        /// <summary>The request names no valid slot or no item; refused without a message.</summary>
        Invalid = 1,
        /// <summary>The item in the inventory slot is no bag.</summary>
        NotABag = 2,
        /// <summary>The character's level is below the bag's required level.</summary>
        LevelTooLow = 3,
        /// <summary>The inventory slot that should receive the bag holds an item.</summary>
        TargetOccupied = 4,
        /// <summary>The inventory slot that should receive the bag belongs to that bag.</summary>
        TargetInsideBag = 5,
        /// <summary>The contents of a bag that is taken off do not fit into the rest of the inventory.</summary>
        NoRoomForContents = 6,
        /// <summary>The items of the slots a smaller bag no longer has do not fit elsewhere.</summary>
        NoRoomForSmallerBag = 7,
    }

    /// <summary>
    /// Rules of equipping and taking off bags. Pure: they work on copies of the inventory slots
    /// and the bag slots and change them only when the whole change succeeds. Sections are
    /// contiguous (<see cref="BagLayout"/>), so every item moves with its bag and keeps its position
    /// inside it; items of slots that disappear go to the lowest free slots.
    /// </summary>
    public static class BagRules
    {
        /// <summary>Message when the contents of a bag that is taken off have no room.</summary>
        public const string NotEmptyMessage = "That bag is not empty and there is no room for its contents.";

        /// <summary>Message when a smaller bag would leave items without a slot.</summary>
        public const string SmallerBagMessage = "There is no room for the items that do not fit into the smaller bag.";

        /// <summary>Message when a bag should go into one of its own slots.</summary>
        public const string InsideItselfMessage = "A bag cannot be put into itself.";

        /// <summary>Message when the item is no bag.</summary>
        public const string NotABagMessage = "That is not a bag.";

        /// <summary>Message when the target inventory slot holds an item.</summary>
        public const string TargetOccupiedMessage = "That slot is not empty.";

        private const int NoSlot = -1;

        private static readonly List<InventoryItem> s_Displaced = new();
        private static InventoryItem[] s_Work = System.Array.Empty<InventoryItem>();

        /// <summary>Message for the player; empty for <see cref="BagChangeResult.Ok"/>, invalid requests and the level (see <see cref="ItemRequirementRules"/>).</summary>
        /// <param name="result">Outcome of a bag change.</param>
        public static string Message(BagChangeResult result) => result switch
        {
            BagChangeResult.NotABag => NotABagMessage,
            BagChangeResult.TargetOccupied => TargetOccupiedMessage,
            BagChangeResult.TargetInsideBag => InsideItselfMessage,
            BagChangeResult.NoRoomForContents => NotEmptyMessage,
            BagChangeResult.NoRoomForSmallerBag => SmallerBagMessage,
            _ => string.Empty,
        };

        /// <summary>
        /// Equips the bag lying in <paramref name="inventorySlot"/> into <paramref name="bagSlot"/>.
        /// A bag already there is swapped: it goes into the inventory slot the new bag came from.
        /// A smaller new bag is allowed only when the items of the lost slots fit elsewhere.
        /// </summary>
        /// <param name="slots">Inventory slots, at least as long as the largest capacity; changed on success.</param>
        /// <param name="bags">Bag in each bag slot; changed on success.</param>
        /// <param name="sizes">Slots of the bag in each bag slot, 0 = none; changed on success.</param>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="inventorySlot">Inventory slot of the loose bag.</param>
        /// <param name="bagSlot">Bag slot that receives it.</param>
        /// <param name="bagSize">Slots the loose bag adds; 0 or less = it is no bag.</param>
        public static BagChangeResult Equip(InventoryItem[] slots, ItemInstance[] bags, int[] sizes, int backpackSlots,
            int inventorySlot, int bagSlot, int bagSize)
        {
            if (bagSlot < 0 || bagSlot >= bags.Length)
            {
                return BagChangeResult.Invalid;
            }
            int container = BagLayout.ContainerOf(backpackSlots, sizes, inventorySlot, out int offset);
            if (container == BagLayout.Outside || slots[inventorySlot].IsEmpty)
            {
                return BagChangeResult.Invalid;
            }
            if (bagSize <= 0 || slots[inventorySlot].Count != 1)
            {
                return BagChangeResult.NotABag;
            }
            ItemInstance newBag = slots[inventorySlot].Instance;
            InventoryItem oldBag = bags[bagSlot].IsEmpty ? InventoryItem.Empty : new InventoryItem(bags[bagSlot], 1);
            if (!Relayout(slots, sizes, backpackSlots, bagSlot, bagSize, inventorySlot, oldBag, container, offset))
            {
                return BagChangeResult.NoRoomForSmallerBag;
            }
            bags[bagSlot] = newBag;
            sizes[bagSlot] = bagSize;
            return BagChangeResult.Ok;
        }

        /// <summary>Equips a bag that lies in no inventory slot (starting items) into an empty bag slot.</summary>
        /// <param name="slots">Inventory slots, at least as long as the largest capacity; changed on success.</param>
        /// <param name="bags">Bag in each bag slot; changed on success.</param>
        /// <param name="sizes">Slots of the bag in each bag slot, 0 = none; changed on success.</param>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSlot">Empty bag slot that receives the bag.</param>
        /// <param name="bag">The bag.</param>
        /// <param name="bagSize">Slots the bag adds.</param>
        public static BagChangeResult EquipNew(InventoryItem[] slots, ItemInstance[] bags, int[] sizes, int backpackSlots,
            int bagSlot, in ItemInstance bag, int bagSize)
        {
            if (bagSlot < 0 || bagSlot >= bags.Length || bag.IsEmpty || !bags[bagSlot].IsEmpty)
            {
                return BagChangeResult.Invalid;
            }
            if (bagSize <= 0)
            {
                return BagChangeResult.NotABag;
            }
            if (!Relayout(slots, sizes, backpackSlots, bagSlot, bagSize, NoSlot, InventoryItem.Empty, BagLayout.Backpack, 0))
            {
                return BagChangeResult.Invalid;
            }
            bags[bagSlot] = bag;
            sizes[bagSlot] = bagSize;
            return BagChangeResult.Ok;
        }

        /// <summary>
        /// Takes the bag in <paramref name="bagSlot"/> off into the empty <paramref name="inventorySlot"/>
        /// outside its own section. Its contents move to the lowest free slots of the remaining
        /// inventory; without room for all of them nothing changes.
        /// </summary>
        /// <param name="slots">Inventory slots, at least as long as the largest capacity; changed on success.</param>
        /// <param name="bags">Bag in each bag slot; changed on success.</param>
        /// <param name="sizes">Slots of the bag in each bag slot, 0 = none; changed on success.</param>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSlot">Bag slot to empty.</param>
        /// <param name="inventorySlot">Inventory slot that receives the bag.</param>
        public static BagChangeResult Unequip(InventoryItem[] slots, ItemInstance[] bags, int[] sizes, int backpackSlots,
            int bagSlot, int inventorySlot)
        {
            if (bagSlot < 0 || bagSlot >= bags.Length || bags[bagSlot].IsEmpty)
            {
                return BagChangeResult.Invalid;
            }
            int container = BagLayout.ContainerOf(backpackSlots, sizes, inventorySlot, out int offset);
            if (container == BagLayout.Outside)
            {
                return BagChangeResult.Invalid;
            }
            if (container == bagSlot)
            {
                return BagChangeResult.TargetInsideBag;
            }
            if (!slots[inventorySlot].IsEmpty)
            {
                return BagChangeResult.TargetOccupied;
            }
            InventoryItem bag = new(bags[bagSlot], 1);
            if (!Relayout(slots, sizes, backpackSlots, bagSlot, 0, NoSlot, bag, container, offset))
            {
                return BagChangeResult.NoRoomForContents;
            }
            bags[bagSlot] = ItemInstance.Empty;
            sizes[bagSlot] = 0;
            return BagChangeResult.Ok;
        }

        /// <summary>
        /// Removes the bag in <paramref name="bagSlot"/> from the character (it is lost, not put into
        /// the inventory). Contents still in it move to free slots; without room nothing changes.
        /// </summary>
        /// <param name="slots">Inventory slots, at least as long as the largest capacity; changed on success.</param>
        /// <param name="bags">Bag in each bag slot; changed on success.</param>
        /// <param name="sizes">Slots of the bag in each bag slot, 0 = none; changed on success.</param>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSlot">Bag slot to empty.</param>
        /// <param name="bag">The removed bag.</param>
        public static BagChangeResult Take(InventoryItem[] slots, ItemInstance[] bags, int[] sizes, int backpackSlots,
            int bagSlot, out ItemInstance bag)
        {
            bag = ItemInstance.Empty;
            if (bagSlot < 0 || bagSlot >= bags.Length || bags[bagSlot].IsEmpty)
            {
                return BagChangeResult.Invalid;
            }
            if (!Relayout(slots, sizes, backpackSlots, bagSlot, 0, NoSlot, InventoryItem.Empty, BagLayout.Backpack, 0))
            {
                return BagChangeResult.NoRoomForContents;
            }
            bag = bags[bagSlot];
            bags[bagSlot] = ItemInstance.Empty;
            sizes[bagSlot] = 0;
            return BagChangeResult.Ok;
        }

        /// <summary>
        /// Rebuilds <paramref name="slots"/> for the layout in which <paramref name="changedBag"/> has
        /// <paramref name="newSize"/> slots. The content of <paramref name="removedSlot"/> is dropped,
        /// <paramref name="loose"/> lands at its container position, items without a slot go to the
        /// lowest free slots. Returns false and changes nothing when they do not fit.
        /// </summary>
        private static bool Relayout(InventoryItem[] slots, int[] sizes, int backpackSlots, int changedBag, int newSize,
            int removedSlot, InventoryItem loose, int looseContainer, int looseOffset)
        {
            if (s_Work.Length < slots.Length)
            {
                s_Work = new InventoryItem[slots.Length];
            }
            System.Array.Clear(s_Work, 0, slots.Length);
            s_Displaced.Clear();
            for (int slot = 0; slot < backpackSlots; slot++)
            {
                s_Work[slot] = slot == removedSlot ? InventoryItem.Empty : slots[slot];
            }
            int oldStart = backpackSlots;
            int newStart = backpackSlots;
            int looseIndex = looseContainer == BagLayout.Backpack ? looseOffset : NoSlot;
            for (int bag = 0; bag < sizes.Length; bag++)
            {
                int size = bag == changedBag ? newSize : sizes[bag];
                for (int offset = 0; offset < sizes[bag]; offset++)
                {
                    InventoryItem item = oldStart + offset == removedSlot ? InventoryItem.Empty : slots[oldStart + offset];
                    if (item.IsEmpty)
                    {
                        continue;
                    }
                    if (offset < size)
                    {
                        s_Work[newStart + offset] = item;
                    }
                    else
                    {
                        s_Displaced.Add(item);
                    }
                }
                if (bag == looseContainer && looseOffset < size)
                {
                    looseIndex = newStart + looseOffset;
                }
                oldStart += sizes[bag];
                newStart += size;
            }
            if (newStart > slots.Length)
            {
                return false;
            }
            if (!loose.IsEmpty)
            {
                if (looseIndex == NoSlot)
                {
                    s_Displaced.Add(loose);
                }
                else
                {
                    s_Work[looseIndex] = loose;
                }
            }
            int free = 0;
            for (int index = 0; index < s_Displaced.Count; index++)
            {
                while (free < newStart && !s_Work[free].IsEmpty)
                {
                    free++;
                }
                if (free >= newStart)
                {
                    return false;
                }
                s_Work[free] = s_Displaced[index];
            }
            System.Array.Copy(s_Work, slots, slots.Length);
            return true;
        }
    }
}
