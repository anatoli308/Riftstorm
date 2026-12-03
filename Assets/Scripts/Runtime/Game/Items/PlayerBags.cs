using System;
using Riftstorm.Game.Progression;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// The bags a player has equipped. They decide the capacity of <see cref="PlayerInventory"/>:
    /// the backpack plus the slots of every bag, laid out as in <see cref="BagLayout"/>. The bag
    /// list is replicated to the owner only; the server alone changes it (<see cref="BagRules"/>,
    /// all or nothing). Must sit on the PlayerCharacter prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    public sealed class PlayerBags : NetworkBehaviour
    {
        /// <summary>Owner message when no bag slot is free for a quick equip.</summary>
        public const string NoFreeBagSlotMessage = "All bag slots are in use.";

        private const int NoSlot = -1;

        private readonly NetworkList<ItemInstance> m_Bags = new(
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        private PlayerInventory m_Inventory;
        private PlayerItemActions m_Actions;
        private PlayerProgression m_Progression;
        private int[] m_Sizes = Array.Empty<int>();
        private int m_BagSlotsTotal;
        private InventoryItem[] m_SlotScratch;
        private ItemInstance[] m_BagScratch;
        private int[] m_SizeScratch;

        /// <summary>Server and owner: the capacity of the inventory changed; argument is the new capacity.</summary>
        public event Action<int> CapacityChanged;

        /// <summary>Server and owner: the bag in a bag slot changed; argument is the bag slot.</summary>
        public event Action<int> BagsChanged;

        /// <summary>Slots of the backpack, the first section of the inventory.</summary>
        public int BackpackSlots => InventorySettings.Current.BackpackSlots;

        /// <summary>Number of bag slots (0 on foreign clients).</summary>
        public int BagSlotCount => m_Bags.Count;

        /// <summary>Usable inventory slots: the backpack plus every equipped bag.</summary>
        public int Capacity => BackpackSlots + m_BagSlotsTotal;

        /// <summary>Bag in <paramref name="bagSlot"/>; empty when the slot holds none or does not exist.</summary>
        /// <param name="bagSlot">Bag slot, 0..<see cref="BagSlotCount"/> - 1.</param>
        public ItemInstance GetBag(int bagSlot)
        {
            return bagSlot >= 0 && bagSlot < m_Bags.Count ? m_Bags[bagSlot] : ItemInstance.Empty;
        }

        /// <summary>Slots the bag in <paramref name="bagSlot"/> adds; 0 without a bag.</summary>
        /// <param name="bagSlot">Bag slot.</param>
        public int GetBagSize(int bagSlot)
        {
            return bagSlot >= 0 && bagSlot < m_Sizes.Length ? m_Sizes[bagSlot] : 0;
        }

        /// <summary>Inventory slots of the bag in <paramref name="bagSlot"/>; length 0 without a bag.</summary>
        /// <param name="bagSlot">Bag slot, or <see cref="BagLayout.Backpack"/> for the backpack.</param>
        public BagSection GetSection(int bagSlot) => BagLayout.Section(BackpackSlots, m_Sizes, bagSlot);

        /// <summary>First bag slot without a bag, or -1.</summary>
        public int FirstFreeBagSlot()
        {
            for (int bagSlot = 0; bagSlot < m_Bags.Count; bagSlot++)
            {
                if (m_Bags[bagSlot].IsEmpty)
                {
                    return bagSlot;
                }
            }
            return NoSlot;
        }

        /// <summary>Owner: asks the server to equip the bag lying in an inventory slot (<see cref="BagRules.Equip"/>).</summary>
        /// <param name="inventorySlot">Inventory slot of the bag.</param>
        /// <param name="bagSlot">Bag slot that receives it; a bag already there is swapped.</param>
        public void RequestEquip(int inventorySlot, int bagSlot)
        {
            if (IsSpawned && IsOwner)
            {
                EquipServerRpc(inventorySlot, bagSlot);
            }
        }

        /// <summary>Owner: asks the server to take a bag off into an empty inventory slot (<see cref="BagRules.Unequip"/>).</summary>
        /// <param name="bagSlot">Bag slot to empty.</param>
        /// <param name="inventorySlot">Empty inventory slot outside that bag.</param>
        public void RequestUnequip(int bagSlot, int inventorySlot)
        {
            if (IsSpawned && IsOwner)
            {
                UnequipServerRpc(bagSlot, inventorySlot);
            }
        }

        /// <summary>Server: equips the bag in <paramref name="inventorySlot"/> into <paramref name="bagSlot"/>.</summary>
        /// <param name="inventorySlot">Inventory slot of the bag.</param>
        /// <param name="bagSlot">Bag slot that receives it.</param>
        public BagChangeResult ServerEquip(int inventorySlot, int bagSlot)
        {
            if (!IsServer || !IsSpawned)
            {
                return BagChangeResult.Invalid;
            }
            InventoryItem item = m_Inventory.GetSlot(inventorySlot);
            ItemTemplate template = item.IsEmpty ? null : ItemCatalogLoader.GetTemplateOrNull(item.TemplateId);
            if (template == null)
            {
                return BagChangeResult.Invalid;
            }
            if (template.IsBag && ItemRequirementRules.Check(template, CharacterLevel) != ItemRequirementResult.Ok)
            {
                return BagChangeResult.LevelTooLow;
            }
            LoadScratch();
            return Commit(BagRules.Equip(m_SlotScratch, m_BagScratch, m_SizeScratch, BackpackSlots,
                inventorySlot, bagSlot, InventorySettings.Current.BagSize(template)));
        }

        /// <summary>Server: takes the bag in <paramref name="bagSlot"/> off into <paramref name="inventorySlot"/>.</summary>
        /// <param name="bagSlot">Bag slot to empty.</param>
        /// <param name="inventorySlot">Empty inventory slot outside that bag.</param>
        public BagChangeResult ServerUnequip(int bagSlot, int inventorySlot)
        {
            if (!IsServer || !IsSpawned)
            {
                return BagChangeResult.Invalid;
            }
            LoadScratch();
            return Commit(BagRules.Unequip(m_SlotScratch, m_BagScratch, m_SizeScratch, BackpackSlots, bagSlot, inventorySlot));
        }

        /// <summary>Server: equips a bag that is in no inventory slot (starting items) into an empty bag slot.</summary>
        /// <param name="bag">Instance of a bag template.</param>
        /// <param name="bagSlot">Empty bag slot.</param>
        /// <returns>True when the bag is equipped now.</returns>
        public bool ServerEquipNew(ItemInstance bag, int bagSlot)
        {
            ItemTemplate template = IsServer && IsSpawned ? ItemCatalogLoader.GetTemplateOrNull(bag.TemplateId) : null;
            if (template == null || ItemRequirementRules.Check(template, CharacterLevel) != ItemRequirementResult.Ok)
            {
                return false;
            }
            LoadScratch();
            return Commit(BagRules.EquipNew(m_SlotScratch, m_BagScratch, m_SizeScratch, BackpackSlots,
                bagSlot, bag, InventorySettings.Current.BagSize(template))) == BagChangeResult.Ok;
        }

        /// <summary>Server: removes a bag from the player without putting it into the inventory (loss on a hardcore death).</summary>
        /// <param name="bagSlot">Bag slot to empty.</param>
        /// <param name="bag">The removed bag.</param>
        /// <returns>False when the slot holds no bag or its contents have no room elsewhere.</returns>
        public bool ServerTake(int bagSlot, out ItemInstance bag)
        {
            bag = ItemInstance.Empty;
            if (!IsServer || !IsSpawned)
            {
                return false;
            }
            LoadScratch();
            return Commit(BagRules.Take(m_SlotScratch, m_BagScratch, m_SizeScratch, BackpackSlots, bagSlot, out bag)) == BagChangeResult.Ok;
        }

        private void Awake()
        {
            m_Inventory = GetComponent<PlayerInventory>();
            m_Actions = GetComponent<PlayerItemActions>();
            m_Progression = GetComponent<PlayerProgression>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (IsServer && m_Bags.Count == 0)
            {
                int bagSlotCount = InventorySettings.Current.BagSlotCount;
                for (int bagSlot = 0; bagSlot < bagSlotCount; bagSlot++)
                {
                    m_Bags.Add(ItemInstance.Empty);
                }
            }
            RefreshSizes();
            m_Bags.OnListChanged += OnBagListChanged;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_Bags.OnListChanged -= OnBagListChanged;
        }

        private int CharacterLevel => m_Progression != null ? m_Progression.Level : int.MaxValue;

        private void OnBagListChanged(NetworkListEvent<ItemInstance> change)
        {
            int previousCapacity = Capacity;
            RefreshSizes();
            BagsChanged?.Invoke(change.Index);
            if (Capacity != previousCapacity)
            {
                CapacityChanged?.Invoke(Capacity);
            }
        }

        private void RefreshSizes()
        {
            if (m_Sizes.Length != m_Bags.Count)
            {
                m_Sizes = new int[m_Bags.Count];
            }
            InventorySettings settings = InventorySettings.Current;
            m_BagSlotsTotal = 0;
            for (int bagSlot = 0; bagSlot < m_Sizes.Length; bagSlot++)
            {
                ItemInstance bag = m_Bags[bagSlot];
                m_Sizes[bagSlot] = bag.IsEmpty ? 0 : settings.BagSize(ItemCatalogLoader.GetTemplateOrNull(bag.TemplateId));
                m_BagSlotsTotal += m_Sizes[bagSlot];
            }
        }

        private void LoadScratch()
        {
            int slotCount = InventorySettings.Current.MaxSlots;
            if (m_SlotScratch == null || m_SlotScratch.Length != slotCount || m_BagScratch.Length != m_Bags.Count)
            {
                m_SlotScratch = new InventoryItem[slotCount];
                m_BagScratch = new ItemInstance[m_Bags.Count];
                m_SizeScratch = new int[m_Bags.Count];
            }
            for (int slot = 0; slot < slotCount; slot++)
            {
                m_SlotScratch[slot] = m_Inventory.GetSlot(slot);
            }
            for (int bagSlot = 0; bagSlot < m_BagScratch.Length; bagSlot++)
            {
                m_BagScratch[bagSlot] = m_Bags[bagSlot];
                m_SizeScratch[bagSlot] = m_Sizes[bagSlot];
            }
        }

        /// <summary>Writes the changed slots and bags of a successful rule into the replicated lists.</summary>
        private BagChangeResult Commit(BagChangeResult result)
        {
            if (result != BagChangeResult.Ok)
            {
                return result;
            }
            for (int slot = 0; slot < m_SlotScratch.Length; slot++)
            {
                if (!m_SlotScratch[slot].Equals(m_Inventory.GetSlot(slot)))
                {
                    m_Inventory.TrySetSlotServer(slot, m_SlotScratch[slot]);
                }
            }
            for (int bagSlot = 0; bagSlot < m_BagScratch.Length; bagSlot++)
            {
                if (!m_BagScratch[bagSlot].Equals(m_Bags[bagSlot]))
                {
                    m_Bags[bagSlot] = m_BagScratch[bagSlot];
                }
            }
            return result;
        }

        [ServerRpc]
        private void EquipServerRpc(int inventorySlot, int bagSlot)
        {
            BagChangeResult result = ServerEquip(inventorySlot, bagSlot);
            if (result == BagChangeResult.LevelTooLow)
            {
                ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(m_Inventory.GetSlot(inventorySlot).TemplateId);
                Notify(ItemRequirementRules.Message(ItemRequirementResult.LevelTooLow, template));
                return;
            }
            Notify(BagRules.Message(result));
        }

        [ServerRpc]
        private void UnequipServerRpc(int bagSlot, int inventorySlot)
        {
            Notify(BagRules.Message(ServerUnequip(bagSlot, inventorySlot)));
        }

        private void Notify(string message)
        {
            if (m_Actions != null)
            {
                m_Actions.ServerNotify(message);
            }
        }
    }
}
