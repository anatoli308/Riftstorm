using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.UI.Character;
using Riftstorm.Game.UI.Inventory;
using Riftstorm.Game.UI.Vendors;
using Riftstorm.Game.Vendors;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Turns mouse actions on item slots into requests of the local player: click, right click
    /// and the end of a drag from an inventory slot or an equipment slot. It only decides which
    /// request to send; every rule stays on the server. While the player trades with a vendor
    /// (<see cref="VendorSession.IsOpen"/>) a right click and a drop onto the vendor window sell.
    /// </summary>
    internal sealed class ItemDropRouter
    {
        private const int OnePiece = 1;

        private PlayerInventory m_Inventory;
        private PlayerBags m_Bags;
        private PlayerEquipment m_Equipment;
        private PlayerItemActions m_Actions;
        private PlayerVendor m_Vendor;

        /// <summary>Uses the item components of <paramref name="player"/>; <c>null</c> unbinds.</summary>
        /// <param name="player">Local player object.</param>
        public void Bind(NetworkObject player)
        {
            m_Inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            m_Bags = player != null ? player.GetComponent<PlayerBags>() : null;
            m_Equipment = player != null ? player.GetComponent<PlayerEquipment>() : null;
            m_Actions = player != null ? player.GetComponent<PlayerItemActions>() : null;
            m_Vendor = player != null ? player.GetComponent<PlayerVendor>() : null;
        }

        /// <summary>Left click on an inventory slot: equips an equippable item; a bag goes into the first free bag slot.</summary>
        /// <param name="slot">Inventory slot.</param>
        public void QuickEquip(int slot)
        {
            ItemTemplate template = TemplateOf(slot);
            if (template != null && template.IsBag && m_Bags != null && m_Actions != null)
            {
                int bagSlot = m_Bags.FirstFreeBagSlot();
                if (bagSlot >= 0) { m_Actions.RequestEquipBag(slot, bagSlot); }
                else { m_Actions.ShowOwnerMessage(PlayerBags.NoFreeBagSlotMessage); }
                return;
            }
            if (template != null && template.IsEquippable && m_Equipment != null)
            {
                m_Equipment.RequestEquipFromInventoryServerRpc(slot);
            }
        }

        /// <summary>
        /// Right click on an inventory slot: uses an item that has a use effect; while the player
        /// trades with a vendor it sells the whole stack instead (<see cref="VendorWindowRules.InventoryRightClick"/>).
        /// </summary>
        /// <param name="slot">Inventory slot.</param>
        public void Use(int slot)
        {
            if (VendorWindowRules.InventoryRightClick(IsTrading) == InventoryRightClickAction.Sell)
            {
                SellToVendor(slot, false);
                return;
            }
            ItemTemplate template = TemplateOf(slot);
            if (template != null && template.HasUseEffect && m_Actions != null)
            {
                m_Actions.RequestUseSlot(slot);
            }
        }

        private bool IsTrading => m_Vendor != null && m_Vendor.Session.IsOpen;

        /// <summary>Asks the vendor the player trades with to buy the stack of an inventory slot, or one piece of it.</summary>
        private void SellToVendor(int slot, bool onePiece)
        {
            InventoryItem item = m_Inventory != null ? m_Inventory.GetSlot(slot) : InventoryItem.Empty;
            if (!item.IsEmpty)
            {
                m_Vendor.RequestSell(m_Vendor.Session.VendorId, slot, item.TemplateId, onePiece ? OnePiece : item.Count);
            }
        }

        /// <summary>Left click on an equipment slot: takes the item off.</summary>
        /// <param name="slot">Equipment slot.</param>
        public void Unequip(EquipSlot slot)
        {
            if (m_Equipment != null && m_Equipment.IsEquipped(slot))
            {
                m_Equipment.RequestUnequipServerRpc(slot);
            }
        }

        /// <summary>
        /// End of a drag that started on an inventory slot: another inventory slot moves, merges
        /// or swaps; a matching equipment slot equips; the open vendor window sells; an action bar
        /// slot takes a usable item (the stack stays in the inventory); outside every HUD element
        /// the stack drops to the ground.
        /// </summary>
        /// <param name="fromSlot">Inventory slot the drag started on.</param>
        /// <param name="panelPosition">Panel position of the release.</param>
        /// <param name="onePiece">True to drop or sell a single piece instead of the stack.</param>
        public void DropFromInventory(int fromSlot, Vector2 panelPosition, bool onePiece)
        {
            ItemTemplate template = TemplateOf(fromSlot);
            if (template == null || m_Actions == null)
            {
                return;
            }
            if (TryFindInventorySlot(panelPosition, out int toSlot))
            {
                m_Actions.RequestMoveSlot(fromSlot, toSlot);
                return;
            }
            if (TryFindBagSlot(panelPosition, out int bagSlot))
            {
                if (template.IsBag) { m_Actions.RequestEquipBag(fromSlot, bagSlot); }
                else { m_Actions.ShowOwnerMessage(BagRules.NotABagMessage); }
                return;
            }
            if (TryFindEquipSlot(panelPosition, out EquipSlot equipSlot))
            {
                if (EquipRules.SlotAccepts(equipSlot, template.EquipType) && m_Equipment != null)
                {
                    m_Equipment.RequestEquipFromInventoryServerRpc(fromSlot);
                }
                else
                {
                    m_Actions.ShowOwnerMessage(EquipRules.CannotUseMessage);
                }
                return;
            }
            if (IsTrading && IsOverVendorWindow(panelPosition))
            {
                SellToVendor(fromSlot, onePiece);
                return;
            }
            if (TryFindActionSlot(panelPosition, out ActionBarHUD actionBar, out ActionSlotRef actionSlot))
            {
                if (template.HasUseEffect)
                {
                    actionBar.Assign(actionSlot, ActionSlotContent.Item(template.Entry));
                }
                else
                {
                    m_Actions.ShowOwnerMessage(PlayerItemActions.NotUsableMessage);
                }
                return;
            }
            if (!HudPointerProbe.IsPointerOverHud())
            {
                m_Actions.RequestDropSlot(fromSlot, onePiece ? OnePiece : m_Inventory.GetSlot(fromSlot).Count);
            }
        }

        /// <summary>
        /// End of a drag that started on an equipment slot: an empty inventory slot receives the
        /// item; a slot holding an item for the same equipment slot swaps the two.
        /// </summary>
        /// <param name="slot">Equipment slot the drag started on.</param>
        /// <param name="panelPosition">Panel position of the release.</param>
        public void DropFromEquipment(EquipSlot slot, Vector2 panelPosition)
        {
            if (m_Actions == null || m_Equipment == null || m_Inventory == null || !m_Equipment.IsEquipped(slot)
                || !TryFindInventorySlot(panelPosition, out int toSlot))
            {
                return;
            }
            ItemTemplate occupant = TemplateOf(toSlot);
            if (occupant == null)
            {
                m_Actions.RequestUnequipToSlot(slot, toSlot);
            }
            else if (occupant.EquipType.ToEquipSlot() == slot)
            {
                m_Equipment.RequestEquipFromInventoryServerRpc(toSlot);
            }
        }

        /// <summary>End of a drag that started on a bag slot: an inventory slot takes the bag off into that slot.</summary>
        /// <param name="bagSlot">Bag slot the drag started on.</param>
        /// <param name="panelPosition">Panel position of the release.</param>
        public void DropFromBagSlot(int bagSlot, Vector2 panelPosition)
        {
            if (m_Actions != null && TryFindInventorySlot(panelPosition, out int toSlot))
            {
                m_Actions.RequestUnequipBag(bagSlot, toSlot);
            }
        }

        private ItemTemplate TemplateOf(int inventorySlot)
        {
            if (m_Inventory == null)
            {
                return null;
            }
            InventoryItem item = m_Inventory.GetSlot(inventorySlot);
            return item.IsEmpty ? null : ItemCatalogLoader.GetTemplateOrNull(item.TemplateId);
        }

        private static bool TryFindInventorySlot(Vector2 panelPosition, out int slot)
        {
            InventoryHUD hud = Object.FindFirstObjectByType<InventoryHUD>();
            slot = -1;
            return hud != null && hud.TryGetSlotAt(panelPosition, out slot);
        }

        private static bool TryFindBagSlot(Vector2 panelPosition, out int bagSlot)
        {
            InventoryHUD hud = Object.FindFirstObjectByType<InventoryHUD>();
            bagSlot = -1;
            return hud != null && hud.TryGetBagSlotAt(panelPosition, out bagSlot);
        }

        private static bool IsOverVendorWindow(Vector2 panelPosition)
        {
            VendorHUD hud = Object.FindFirstObjectByType<VendorHUD>();
            return hud != null && hud.ContainsPanelPosition(panelPosition);
        }

        private static bool TryFindActionSlot(Vector2 panelPosition, out ActionBarHUD hud, out ActionSlotRef slot)
        {
            hud = Object.FindFirstObjectByType<ActionBarHUD>();
            slot = default;
            return hud != null && hud.TryGetSlotAt(panelPosition, out slot);
        }

        private static bool TryFindEquipSlot(Vector2 panelPosition, out EquipSlot slot)
        {
            CharacterHUD hud = Object.FindFirstObjectByType<CharacterHUD>();
            slot = EquipSlot.None;
            return hud != null && hud.TryGetSlotAt(panelPosition, out slot);
        }
    }
}
