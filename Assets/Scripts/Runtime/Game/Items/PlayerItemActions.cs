using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Console;
using Riftstorm.Gameplay.Progression;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Item requests of a player: pick loot up, drop an inventory slot, use an inventory slot.
    /// The owner sends intentions; the server validates each one and answers refusals with a
    /// short message (<see cref="MessageReceived"/>) or, for item spells, the cast-failed message
    /// of <see cref="PlayerCombat"/>. Must sit on the PlayerCharacter prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    public sealed class PlayerItemActions : NetworkBehaviour
    {
        /// <summary>Message when the used slot holds nothing usable.</summary>
        public const string NotUsableMessage = "You cannot use that.";

        private static readonly List<StartingItemPlacement> s_Placements = new();

        private readonly ulong[] m_OwnerClientIds = new ulong[1];
        private ClientRpcParams m_OwnerRpcParams;
        private PlayerInventory m_Inventory;
        private PlayerBags m_Bags;
        private PlayerEquipment m_Equipment;
        private PlayerCombat m_Combat;
        private PlayerProgression m_Progression;
        private UnitStats m_Stats;
        private TargetSelection m_TargetSelection;
        private Action<bool> m_OnItemCastFinished;
        private Func<EquipSlot, bool> m_IsSlotOccupied;
        private int m_UsedSlot = -1;
        private int m_UsedTemplate;

        /// <summary>Owner: the server refused an item request, or the client refused it before asking; argument is the text for the player.</summary>
        public event Action<string> MessageReceived;

        /// <summary>Owner: shows a refusal the client decided itself, the same way as a server message.</summary>
        /// <param name="message">Short text; ignored when empty.</param>
        public void ShowOwnerMessage(string message)
        {
            if (IsOwner && !string.IsNullOrEmpty(message))
            {
                MessageReceived?.Invoke(message);
            }
        }

        /// <summary>Owner: asks the server to pick up the ground loot entry <paramref name="lootId"/>.</summary>
        /// <param name="lootId">Id of the entry in <see cref="GroundLoot"/>.</param>
        public void RequestPickup(uint lootId)
        {
            if (IsSpawned && IsOwner && lootId != 0)
            {
                PickupServerRpc(lootId);
            }
        }

        /// <summary>Owner: asks the server to drop <paramref name="count"/> pieces of an inventory slot at the player's feet.</summary>
        /// <param name="slotIndex">Inventory slot.</param>
        /// <param name="count">Pieces to drop; the whole stack when larger than the stack.</param>
        public void RequestDropSlot(int slotIndex, int count)
        {
            if (IsSpawned && IsOwner && count > 0)
            {
                DropSlotServerRpc(slotIndex, count);
            }
        }

        /// <summary>
        /// Owner: asks the server to use the item in an inventory slot. Its spell is cast on the
        /// player, or on the current target when the spell needs one; one piece is consumed when
        /// the spell took effect.
        /// </summary>
        /// <param name="slotIndex">Inventory slot.</param>
        public void RequestUseSlot(int slotIndex)
        {
            if (IsSpawned && IsOwner)
            {
                ulong targetId = m_TargetSelection != null ? m_TargetSelection.CurrentTargetId : 0UL;
                UseSlotServerRpc(slotIndex, targetId);
            }
        }

        /// <summary>
        /// Owner: asks the server to put the content of one inventory slot onto another
        /// (<see cref="InventoryStacking.Move"/>: move, merge stacks or swap).
        /// </summary>
        /// <param name="fromSlot">Slot the item is taken from.</param>
        /// <param name="toSlot">Slot the item is put on.</param>
        public void RequestMoveSlot(int fromSlot, int toSlot)
        {
            if (IsSpawned && IsOwner && InventoryStacking.IsValidMove(fromSlot, toSlot, m_Inventory.Count))
            {
                MoveSlotServerRpc(fromSlot, toSlot);
            }
        }

        /// <summary>Owner: asks the server to take off an equipped item and put it into an empty inventory slot.</summary>
        /// <param name="slot">Equipment slot to empty.</param>
        /// <param name="inventorySlot">Inventory slot that receives the item; it must be empty.</param>
        public void RequestUnequipToSlot(EquipSlot slot, int inventorySlot)
        {
            if (IsSpawned && IsOwner)
            {
                UnequipToSlotServerRpc(slot, inventorySlot);
            }
        }

        /// <summary>Owner: asks the server to equip the bag lying in an inventory slot; a bag already in the bag slot is swapped (<see cref="BagRules.Equip"/>).</summary>
        /// <param name="inventorySlot">Inventory slot of the bag.</param>
        /// <param name="bagSlot">Bag slot that receives it.</param>
        public void RequestEquipBag(int inventorySlot, int bagSlot)
        {
            if (m_Bags != null) { m_Bags.RequestEquip(inventorySlot, bagSlot); }
        }

        /// <summary>Owner: asks the server to take a bag off into an empty inventory slot outside that bag (<see cref="BagRules.Unequip"/>).</summary>
        /// <param name="bagSlot">Bag slot to empty.</param>
        /// <param name="inventorySlot">Inventory slot that receives the bag.</param>
        public void RequestUnequipBag(int bagSlot, int inventorySlot)
        {
            if (m_Bags != null) { m_Bags.RequestUnequip(bagSlot, inventorySlot); }
        }

        /// <summary>Server: shows <paramref name="message"/> to the owning player.</summary>
        /// <param name="message">Short text; ignored when empty.</param>
        public void ServerNotify(string message)
        {
            if (IsServer && IsSpawned && !string.IsNullOrEmpty(message))
            {
                MessageClientRpc(new FixedString128Bytes(message), m_OwnerRpcParams);
            }
        }

        /// <summary>
        /// Server: hands a fresh character its starting items (<see cref="StartingItemRules"/>):
        /// equippable items are equipped while their slot is free and the rules allow it, bags go
        /// into the bag slots, the rest goes to the inventory.
        /// </summary>
        /// <param name="items">Items of a new character, e.g. <see cref="CharacterStart.StartingItems"/>.</param>
        public void ServerGiveStartingItems(IReadOnlyList<StartingItem> items)
        {
            if (!IsServer || !IsSpawned || m_Inventory == null)
            {
                return;
            }
            StartingItemRules.Plan(items, ItemCatalogLoader.GetTemplateOrNull, CharacterLevel,
                m_IsSlotOccupied, s_Placements, m_Bags != null ? m_Bags.BagSlotCount : 0);
            for (int index = 0; index < s_Placements.Count; index++)
            {
                StartingItemPlacement placement = s_Placements[index];
                ItemInstance instance = ItemFactory.CreateNew(placement.Item);
                bool equipped = placement.Slot != EquipSlot.None && m_Equipment != null && m_Equipment.TryEquipNewServer(instance);
                equipped |= placement.BagSlot != StartingItemPlacement.NoBagSlot && m_Bags.ServerEquipNew(instance, placement.BagSlot);
                if (!equipped)
                {
                    m_Inventory.TryAddItemServer(placement.Item, placement.Count);
                }
            }
            s_Placements.Clear();
        }

        private void Awake()
        {
            m_Inventory = GetComponent<PlayerInventory>();
            m_Bags = GetComponent<PlayerBags>();
            m_Equipment = GetComponent<PlayerEquipment>();
            m_Combat = GetComponent<PlayerCombat>();
            m_Progression = GetComponent<PlayerProgression>();
            m_Stats = GetComponent<UnitStats>();
            m_TargetSelection = GetComponent<TargetSelection>();
            m_OnItemCastFinished = OnItemCastFinished;
            m_IsSlotOccupied = IsSlotOccupied;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_OwnerClientIds[0] = OwnerClientId;
            m_OwnerRpcParams = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = m_OwnerClientIds } };
        }

        private int CharacterLevel => m_Progression != null ? m_Progression.Level : int.MaxValue;

        private bool IsAlive => m_Stats == null || !m_Stats.IsDead;

        private bool IsSlotOccupied(EquipSlot slot) => m_Equipment != null && m_Equipment.IsEquipped(slot);

        [ServerRpc]
        private void PickupServerRpc(uint lootId)
        {
            GroundLoot loot = GroundLoot.Instance;
            if (loot == null)
            {
                return;
            }
            ServerNotify(GroundLootRules.Message(loot.ServerPickUp(NetworkObject, lootId)));
        }

        [ServerRpc]
        private void DropSlotServerRpc(int slotIndex, int count)
        {
            GroundLoot loot = GroundLoot.Instance;
            InventoryItem slot = m_Inventory.GetSlot(slotIndex);
            if (loot == null || slot.IsEmpty || count <= 0 || !IsAlive)
            {
                return;
            }
            int dropped = Math.Min(count, slot.Count);
            if (m_Inventory.TryRemoveAtServer(slotIndex, dropped))
            {
                loot.ServerDropItem(transform.position, slot.Instance, dropped, GroundLootEntry.NoOwner);
            }
        }

        [ServerRpc]
        private void MoveSlotServerRpc(int fromSlot, int toSlot)
        {
            if (!InventoryStacking.IsValidMove(fromSlot, toSlot, m_Inventory.Count))
            {
                return;
            }
            InventoryItem from = m_Inventory.GetSlot(fromSlot);
            InventoryItem to = m_Inventory.GetSlot(toSlot);
            ItemTemplate template = from.IsEmpty ? null : ItemCatalogLoader.GetTemplateOrNull(from.TemplateId);
            if (template == null || !InventoryStacking.Move(ref from, ref to, template.IsStackable ? template.StackCount : 1))
            {
                return;
            }
            m_Inventory.TrySetSlotServer(fromSlot, from);
            m_Inventory.TrySetSlotServer(toSlot, to);
        }

        [ServerRpc]
        private void UnequipToSlotServerRpc(EquipSlot slot, int inventorySlot)
        {
            if (m_Equipment == null || inventorySlot < 0 || inventorySlot >= m_Inventory.Count
                || !m_Inventory.GetSlot(inventorySlot).IsEmpty)
            {
                return;
            }
            // Das Ablegen nimmt den ersten freien Slot; von dort wandert das Item in den gewuenschten.
            int landingSlot = m_Inventory.FindFirstEmptySlot();
            if (!m_Equipment.TryUnequipServer(slot) || landingSlot == inventorySlot)
            {
                return;
            }
            m_Inventory.TrySetSlotServer(inventorySlot, m_Inventory.GetSlot(landingSlot));
            m_Inventory.TrySetSlotServer(landingSlot, InventoryItem.Empty);
        }

        [ServerRpc]
        private void UseSlotServerRpc(int slotIndex, ulong targetNetworkObjectId)
        {
            InventoryItem slot = m_Inventory.GetSlot(slotIndex);
            ItemTemplate template = slot.IsEmpty ? null : ItemCatalogLoader.GetTemplateOrNull(slot.TemplateId);
            if (template == null || m_Combat == null)
            {
                return;
            }
            if (!template.HasUseEffect || SpellCatalogLoader.GetTemplateOrNull(template.Spell1) == null)
            {
                ServerNotify(NotUsableMessage);
                return;
            }
            ItemRequirementResult requirement = ItemRequirementRules.Check(template, CharacterLevel);
            if (requirement != ItemRequirementResult.Ok)
            {
                ServerNotify(ItemRequirementRules.Message(requirement, template));
                return;
            }
            m_UsedSlot = slotIndex;
            m_UsedTemplate = template.Entry;
            m_Combat.ServerCastFromItem(template.Spell1, targetNetworkObjectId, m_OnItemCastFinished);
        }

        /// <summary>Server: consumes one piece of the used item once its spell took effect.</summary>
        private void OnItemCastFinished(bool consumed)
        {
            int slotIndex = m_UsedSlot;
            int templateId = m_UsedTemplate;
            m_UsedSlot = -1;
            m_UsedTemplate = 0;
            if (!consumed || templateId == 0)
            {
                return;
            }
            // Der Slot kann sich waehrend einer Cast-Zeit geaendert haben: dann ein anderes Stueck desselben Items.
            if (m_Inventory.GetSlot(slotIndex).TemplateId != templateId)
            {
                slotIndex = FindSlotWith(templateId);
            }
            m_Inventory.TryRemoveAtServer(slotIndex, 1);
        }

        private int FindSlotWith(int templateId)
        {
            for (int index = 0; index < m_Inventory.Count; index++)
            {
                InventoryItem slot = m_Inventory.GetSlot(index);
                if (!slot.IsEmpty && slot.TemplateId == templateId)
                {
                    return index;
                }
            }
            return -1;
        }

        [ClientRpc]
        private void MessageClientRpc(FixedString128Bytes message, ClientRpcParams rpcParams = default)
        {
            string text = message.ToString();
            ConsoleLog.Warning(text);
            MessageReceived?.Invoke(text);
        }
    }
}
