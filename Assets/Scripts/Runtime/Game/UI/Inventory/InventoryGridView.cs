using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>
    /// The slot grid of the inventory window: one captioned block per section inside a scroll view
    /// that grows with its content up to the configured height. Slot elements are created once per
    /// slot index and only moved between blocks when the sections change.
    /// </summary>
    internal sealed class InventoryGridView
    {
        private readonly InventoryConfig m_Config;
        private readonly HudWindowStyle m_Style;
        private readonly ItemIconDrag m_Drag;
        private readonly ItemDropRouter m_Router;
        private readonly Action<int> m_OnEnter;
        private readonly Action<int> m_OnLeave;
        private readonly ScrollView m_Scroll;
        private readonly List<ItemSlotView> m_Slots = new();
        private int m_Capacity;

        /// <summary>Builds the empty grid as a child of <paramref name="parent"/>.</summary>
        /// <param name="parent">Content area of the window.</param>
        /// <param name="config">Layout of the inventory window.</param>
        /// <param name="drag">Pointer handling shared by all item slots of the window.</param>
        /// <param name="router">Turns clicks and drops into requests.</param>
        /// <param name="onEnter">Pointer entered the slot with this index.</param>
        /// <param name="onLeave">Pointer left the slot with this index.</param>
        public InventoryGridView(VisualElement parent, InventoryConfig config, ItemIconDrag drag, ItemDropRouter router,
            Action<int> onEnter, Action<int> onLeave)
        {
            m_Config = config;
            m_Style = config.window;
            m_Drag = drag;
            m_Router = router;
            m_OnEnter = onEnter;
            m_OnLeave = onLeave;

            m_Scroll = HudWindowFrame.BuildScrollView("inventory-grid", m_Style);
            m_Scroll.style.width = Width(config);
            m_Scroll.style.flexShrink = 0f;
            parent.Add(m_Scroll);
        }

        /// <summary>Usable slots the grid shows.</summary>
        public int Capacity => m_Capacity;

        /// <summary>Width of the grid including the room of its scroller.</summary>
        public static float Width(InventoryConfig config)
        {
            return InventoryGridLayout.Extent(config.columns, config.slotSize, config.slotSpacing) + HudWindowFrame.ScrollerReserve;
        }

        /// <summary>Lays the slots out in <paramref name="sections"/>.</summary>
        /// <param name="sections">Sections in display order.</param>
        /// <param name="nameOf">Display name of a container (<see cref="BagLayout.Backpack"/> or a bag slot).</param>
        public void Rebuild(IReadOnlyList<InventorySection> sections, Func<int, string> nameOf)
        {
            int columns = Mathf.Max(1, m_Config.columns);
            m_Scroll.Clear();
            m_Capacity = 0;
            for (int index = 0; index < sections.Count; index++)
            {
                InventorySection section = sections[index];
                m_Capacity = Mathf.Max(m_Capacity, section.Start + section.Length);

                Label caption = HudWindowFrame.BuildCaption(InventoryGridLayout.Caption(nameOf(section.Container), section.Length), m_Style);
                caption.name = "inventory-section-caption";
                caption.style.height = m_Config.sectionCaptionHeight;
                caption.style.marginTop = index == 0 ? 0f : m_Config.sectionSpacing;
                caption.style.unityTextAlign = TextAnchor.MiddleLeft;
                m_Scroll.Add(caption);

                VisualElement block = new() { name = "inventory-section" };
                block.style.width = InventoryGridLayout.Extent(columns, m_Config.slotSize, m_Config.slotSpacing);
                block.style.height = InventoryGridLayout.Extent(
                    InventoryGridLayout.Rows(section.Length, columns), m_Config.slotSize, m_Config.slotSpacing);
                block.style.flexShrink = 0f;
                m_Scroll.Add(block);

                for (int offset = 0; offset < section.Length; offset++)
                {
                    VisualElement slot = SlotAt(section.Start + offset).Root;
                    Vector2 position = InventoryGridLayout.SlotPosition(offset, columns, m_Config.slotSize, m_Config.slotSpacing);
                    slot.style.left = position.x;
                    slot.style.top = position.y;
                    block.Add(slot);
                }
            }
            float content = InventoryGridLayout.ContentHeight(sections, columns, m_Config.slotSize, m_Config.slotSpacing,
                m_Config.sectionCaptionHeight, m_Config.sectionSpacing);
            m_Scroll.style.height = Mathf.Min(content, m_Config.gridMaxHeight);
        }

        /// <summary>Draws <paramref name="item"/> into slot <paramref name="slot"/>; slots the grid does not show are ignored.</summary>
        public void Render(int slot, InventoryItem item)
        {
            if (slot >= 0 && slot < m_Capacity && slot < m_Slots.Count)
            {
                m_Slots[slot].Render(item.TemplateId, item.Count);
            }
        }

        /// <summary>Panel rectangle of a slot; empty for a slot the grid does not show.</summary>
        public Rect BoundsOf(int slot)
        {
            return slot >= 0 && slot < m_Capacity && slot < m_Slots.Count ? m_Slots[slot].Root.worldBound : default;
        }

        /// <summary>The visible slot under a panel position, e.g. the end of a drag.</summary>
        public bool TryGetSlotAt(Vector2 panelPosition, out int slot)
        {
            slot = -1;
            if (!m_Scroll.worldBound.Contains(panelPosition))
            {
                return false;
            }
            int usable = Mathf.Min(m_Capacity, m_Slots.Count);
            for (int index = 0; index < usable; index++)
            {
                if (m_Slots[index].Root.worldBound.Contains(panelPosition))
                {
                    slot = index;
                    return true;
                }
            }
            return false;
        }

        private ItemSlotView SlotAt(int index)
        {
            while (m_Slots.Count <= index)
            {
                m_Slots.Add(BuildSlot(m_Slots.Count));
            }
            return m_Slots[index];
        }

        private ItemSlotView BuildSlot(int slotIndex)
        {
            VisualElement slot = ItemSlotFrame.Build($"inventory-slot-{slotIndex}", m_Config.slotSize, m_Style);
            slot.style.position = Position.Absolute;
            ItemSlotView view = new(slot, m_Config.itemIconKeyPrefix, m_Config.qualityBorderWidth, m_Config.countFontSize);
            m_Drag.Register(slot, () => view.HasItem, () => view.Icon,
                () => m_Router.QuickEquip(slotIndex),
                () => m_Router.Use(slotIndex),
                (position, shift) => m_Router.DropFromInventory(slotIndex, position, shift));
            slot.RegisterCallback<PointerEnterEvent>(_ => m_OnEnter(slotIndex));
            slot.RegisterCallback<PointerLeaveEvent>(_ => m_OnLeave(slotIndex));
            return view;
        }
    }
}
