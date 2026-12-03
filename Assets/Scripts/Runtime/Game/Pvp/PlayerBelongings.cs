using System.Collections.Generic;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Gameplay.Pvp;
using UnityEngine;

namespace Riftstorm.Game.Pvp
{
    /// <summary>
    /// Everything a player carries, as the hardcore death sees it: the inventory, the equipped bags,
    /// the equipment and the purse. A new place for items is added in <see cref="Collect"/>.
    /// </summary>
    public static class PlayerBelongings
    {
        private static readonly List<ICarriedContainer> s_Containers = new();
        private static readonly List<CarriedStack> s_Taken = new();

        /// <summary>The containers and the purse of <paramref name="player"/> that the settings let a hardcore death take.</summary>
        /// <param name="player">Player object.</param>
        /// <param name="settings">PvP settings.</param>
        /// <param name="containers">Receives the containers; not cleared.</param>
        /// <returns>The purse, or <c>null</c> when gold is kept or the player has none.</returns>
        public static ICarriedGold Collect(GameObject player, PvpSettings settings, List<ICarriedContainer> containers)
        {
            if (settings.DropInventory && player.TryGetComponent(out PlayerInventory inventory))
            {
                containers.Add(new InventoryContainer(inventory));
                // Nach ihrem Inhalt: eine geleerte Tasche laesst sich ohne Umlagern entfernen.
                if (player.TryGetComponent(out PlayerBags bags))
                {
                    containers.Add(new BagContainer(bags));
                }
            }
            if (settings.DropEquipment && player.TryGetComponent(out PlayerEquipment equipment))
            {
                containers.Add(new EquipmentContainer(equipment));
            }
            return settings.DropGold && player.TryGetComponent(out PlayerWallet wallet) ? new Purse(wallet) : null;
        }

        /// <summary>
        /// Server: takes everything <paramref name="player"/> carries and puts it on the ground
        /// around him. Nothing is taken while no ground loot registry exists.
        /// </summary>
        /// <param name="player">Player object.</param>
        /// <param name="reservedFor">Client the drops are reserved for, or <see cref="GroundLootEntry.NoOwner"/>.</param>
        /// <param name="settings">PvP settings.</param>
        /// <returns>True when the belongings were dropped.</returns>
        public static bool ServerDropEverything(GameObject player, ulong reservedFor, PvpSettings settings)
        {
            GroundLoot loot = GroundLoot.Instance;
            if (loot == null || !loot.IsServer)
            {
                return false;
            }
            ICarriedGold purse = Collect(player, settings, s_Containers);
            int gold = HardcoreLoss.TakeEverything(s_Containers, purse, s_Taken);
            LootBatch batch = new(player.transform.position, settings.ScatterCells, settings.LootLifetimeSeconds,
                settings.LootReservedSeconds, reservedFor);
            for (int index = 0; index < s_Taken.Count; index++)
            {
                loot.ServerDropItem(ref batch, s_Taken[index].Item, s_Taken[index].Count);
            }
            loot.ServerDropGold(ref batch, gold);
            s_Containers.Clear();
            s_Taken.Clear();
            return true;
        }

        private sealed class InventoryContainer : ICarriedContainer
        {
            private readonly PlayerInventory m_Inventory;

            public InventoryContainer(PlayerInventory inventory) => m_Inventory = inventory;

            public int SlotCount => m_Inventory.Count;

            public bool TryTake(int slot, out CarriedStack stack)
            {
                InventoryItem item = m_Inventory.GetSlot(slot);
                stack = new CarriedStack(item.Instance, item.Count);
                return !item.IsEmpty && m_Inventory.TryRemoveAtServer(slot, item.Count);
            }
        }

        private sealed class BagContainer : ICarriedContainer
        {
            private readonly PlayerBags m_Bags;

            public BagContainer(PlayerBags bags) => m_Bags = bags;

            public int SlotCount => m_Bags.BagSlotCount;

            public bool TryTake(int slot, out CarriedStack stack)
            {
                bool taken = m_Bags.ServerTake(slot, out ItemInstance bag);
                stack = new CarriedStack(bag, taken ? 1 : 0);
                return taken;
            }
        }

        private sealed class EquipmentContainer : ICarriedContainer
        {
            private readonly PlayerEquipment m_Equipment;

            public EquipmentContainer(PlayerEquipment equipment) => m_Equipment = equipment;

            public int SlotCount => PlayerEquipment.SlotCount;

            public bool TryTake(int slot, out CarriedStack stack)
            {
                // Equip-Slots zaehlen ab 1.
                bool taken = m_Equipment.TryTakeServer((EquipSlot)(slot + 1), out ItemInstance instance);
                stack = new CarriedStack(instance, taken ? 1 : 0);
                return taken;
            }
        }

        private sealed class Purse : ICarriedGold
        {
            private readonly PlayerWallet m_Wallet;

            public Purse(PlayerWallet wallet) => m_Wallet = wallet;

            public int TakeAll()
            {
                int gold = m_Wallet.Gold;
                return m_Wallet.ServerTrySpend(gold) ? gold : 0;
            }
        }
    }
}
