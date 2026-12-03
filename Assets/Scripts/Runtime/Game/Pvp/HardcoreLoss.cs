using System.Collections.Generic;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Pvp
{
    /// <summary>A stack of one item a player carried.</summary>
    public readonly struct CarriedStack
    {
        /// <summary>The item with its rarity and affixes.</summary>
        public readonly ItemInstance Item;

        /// <summary>Number of pieces.</summary>
        public readonly int Count;

        /// <summary>Creates a stack.</summary>
        public CarriedStack(ItemInstance item, int count)
        {
            Item = item;
            Count = count;
        }
    }

    /// <summary>
    /// A place where a player carries items (inventory, equipment; later bags). Taking a slot
    /// removes its content from the player.
    /// </summary>
    public interface ICarriedContainer
    {
        /// <summary>Number of slots.</summary>
        int SlotCount { get; }

        /// <summary>Removes the content of <paramref name="slot"/> from the player. False when the slot is empty.</summary>
        /// <param name="slot">Slot index, 0..<see cref="SlotCount"/> - 1.</param>
        /// <param name="stack">What was in the slot.</param>
        bool TryTake(int slot, out CarriedStack stack);
    }

    /// <summary>The gold a player carries.</summary>
    public interface ICarriedGold
    {
        /// <summary>Removes all gold from the player and returns the amount.</summary>
        int TakeAll();
    }

    /// <summary>Pure rule of the hardcore death: the player loses everything his containers and purse hold.</summary>
    public static class HardcoreLoss
    {
        /// <summary>
        /// Empties every container and the purse. <paramref name="taken"/> receives one entry per
        /// item stack in container order.
        /// </summary>
        /// <param name="containers">Everything that holds items of the player.</param>
        /// <param name="gold">Purse of the player, or <c>null</c> when gold is kept.</param>
        /// <param name="taken">Receives the removed stacks; not cleared.</param>
        /// <returns>Amount of gold removed.</returns>
        public static int TakeEverything(IReadOnlyList<ICarriedContainer> containers, ICarriedGold gold, List<CarriedStack> taken)
        {
            for (int index = 0; index < containers.Count; index++)
            {
                ICarriedContainer container = containers[index];
                int slotCount = container.SlotCount;
                for (int slot = 0; slot < slotCount; slot++)
                {
                    if (container.TryTake(slot, out CarriedStack stack) && stack.Count > 0)
                    {
                        taken.Add(stack);
                    }
                }
            }
            return gold != null ? gold.TakeAll() : 0;
        }
    }
}
