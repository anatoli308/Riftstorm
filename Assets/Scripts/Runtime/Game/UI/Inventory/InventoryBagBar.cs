using System.Collections.Generic;
using Riftstorm.Game.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>
    /// The bag bar of the inventory window: a backpack marker and one slot per bag slot showing
    /// the equipped bag. A bag dragged from the grid onto a bag slot is equipped there; an
    /// equipped bag dragged onto a free grid slot is taken off.
    /// </summary>
    internal sealed class InventoryBagBar
    {
        private const string BackpackName = "Backpack";
        private const string EmptySlotText = "Bag";
        private const int NoSlot = -1;
        private const int BackpackHover = -2;

        private readonly InventoryConfig m_Config;
        private readonly ItemIconDrag m_Drag;
        private readonly ItemDropRouter m_Router;
        private readonly TooltipPanel m_Tooltip;
        private readonly ItemTooltipSource m_TooltipSource;
        private readonly VisualElement m_Row;
        private readonly VisualElement m_Backpack;
        private readonly List<ItemSlotView> m_Slots = new();
        private PlayerBags m_Bags;
        private int m_Hovered = NoSlot;

        /// <summary>Builds the bar with the backpack marker as a child of <paramref name="parent"/>.</summary>
        /// <param name="parent">Content area of the window.</param>
        /// <param name="config">Layout of the inventory window.</param>
        /// <param name="drag">Pointer handling shared by all item slots of the window.</param>
        /// <param name="router">Turns drops into requests.</param>
        /// <param name="tooltip">Tooltip overlay of the window.</param>
        /// <param name="tooltipSource">Builds item tooltips for the local player.</param>
        public InventoryBagBar(VisualElement parent, InventoryConfig config, ItemIconDrag drag, ItemDropRouter router,
            TooltipPanel tooltip, ItemTooltipSource tooltipSource)
        {
            m_Config = config;
            m_Drag = drag;
            m_Router = router;
            m_Tooltip = tooltip;
            m_TooltipSource = tooltipSource;

            m_Row = new VisualElement { name = "inventory-bag-bar" };
            m_Row.style.flexDirection = FlexDirection.Row;
            m_Row.style.flexShrink = 0f;
            m_Row.style.marginBottom = config.bagBarSpacing;
            parent.Add(m_Row);

            m_Backpack = ItemSlotFrame.Build("inventory-backpack", config.slotSize, config.window);
            m_Backpack.style.marginRight = config.slotSpacing * 2f;
            Texture2D icon = InventoryConfigLoader.LoadTextureOrNull(config.backpackIconTexture);
            if (icon != null)
            {
                m_Backpack.style.backgroundImage = new StyleBackground(icon);
            }
            m_Backpack.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(BackpackHover));
            m_Backpack.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
            m_Row.Add(m_Backpack);
        }

        /// <summary>Shows the bags of <paramref name="bags"/>; <c>null</c> empties the bar.</summary>
        public void Bind(PlayerBags bags)
        {
            m_Bags = bags;
            Refresh();
        }

        /// <summary>Redraws every bag slot from the bound bags.</summary>
        public void Refresh()
        {
            int count = m_Bags != null ? m_Bags.BagSlotCount : 0;
            while (m_Slots.Count < count)
            {
                m_Slots.Add(BuildSlot(m_Slots.Count));
            }
            for (int bagSlot = 0; bagSlot < m_Slots.Count; bagSlot++)
            {
                bool exists = bagSlot < count;
                m_Slots[bagSlot].Root.style.display = exists ? DisplayStyle.Flex : DisplayStyle.None;
                m_Slots[bagSlot].Render(exists ? m_Bags.GetBag(bagSlot).TemplateId : 0, 1);
            }
            if (m_Hovered != NoSlot)
            {
                ShowTooltip(m_Hovered);
            }
        }

        /// <summary>The bag slot under a panel position, e.g. the end of a drag.</summary>
        public bool TryGetBagSlotAt(Vector2 panelPosition, out int bagSlot)
        {
            int count = m_Bags != null ? Mathf.Min(m_Bags.BagSlotCount, m_Slots.Count) : 0;
            for (int index = 0; index < count; index++)
            {
                if (m_Slots[index].Root.worldBound.Contains(panelPosition))
                {
                    bagSlot = index;
                    return true;
                }
            }
            bagSlot = NoSlot;
            return false;
        }

        /// <summary>Hides the tooltip, e.g. when the window closes.</summary>
        public void HideTooltip()
        {
            m_Hovered = NoSlot;
            m_Tooltip?.Hide();
        }

        private ItemSlotView BuildSlot(int bagSlot)
        {
            VisualElement slot = ItemSlotFrame.Build($"inventory-bag-slot-{bagSlot}", m_Config.slotSize, m_Config.window);
            slot.style.marginRight = m_Config.slotSpacing;
            ItemSlotView view = new(slot, m_Config.itemIconKeyPrefix, m_Config.qualityBorderWidth, countFontSize: 0f,
                EmptySlotText, m_Config.window.MutedText);
            m_Drag.Register(slot, () => view.HasItem, () => view.Icon,
                onClicked: null,
                onRightClicked: null,
                (position, _) => m_Router.DropFromBagSlot(bagSlot, position));
            slot.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(bagSlot));
            slot.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
            m_Row.Add(slot);
            return view;
        }

        private void ShowTooltip(int hovered)
        {
            m_Hovered = hovered;
            if (m_Tooltip == null || m_Bags == null)
            {
                return;
            }
            if (hovered == BackpackHover)
            {
                m_Tooltip.Show(BackpackName, ItemTooltipText.BagSlotsLine(m_Bags.BackpackSlots), string.Empty,
                    m_Backpack.worldBound, TooltipPlacement.Above);
                return;
            }
            ItemInstance bag = m_Bags.GetBag(hovered);
            if (bag.IsEmpty)
            {
                m_Tooltip.Hide();
                return;
            }
            m_TooltipSource.Show(m_Tooltip, bag, 1, m_Slots[hovered].Root.worldBound);
        }
    }
}
