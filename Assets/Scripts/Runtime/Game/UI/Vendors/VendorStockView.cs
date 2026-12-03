using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;
using Riftstorm.Game.UI.Inventory;
using Riftstorm.Game.Vendors;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>
    /// The goods of the vendor window: one captioned block per section inside a scroll view that
    /// grows with its content up to the configured height. Every offer is a slot with the item
    /// (<see cref="ItemSlotView"/>) and its price below. Slot elements are created once and reused
    /// when the stock changes. The view only reports clicks and the hovered offer.
    /// </summary>
    public sealed class VendorStockView
    {
        /// <summary>Element name of the slot of every offer.</summary>
        public const string SlotName = "vendor-slot";

        private const string PriceName = "vendor-price";
        private const int SectionCount = (int)VendorSection.Buyback + 1;

        /// <summary>One offer: the slot, its content and the price label.</summary>
        private sealed class Cell
        {
            public VisualElement Root;
            public VisualElement Slot;
            public ItemSlotView View;
            public Label PriceLabel;
            public VendorSection Section;
            public int Order;
            public int Index;
            public int Price;
        }

        private readonly VendorWindowConfig m_Config;
        private readonly HudWindowStyle m_Style;
        private readonly ScrollView m_Scroll;
        private readonly Label m_Empty;
        private readonly List<Cell> m_Cells = new();
        private readonly int[] m_Counts = new int[SectionCount];
        private Label m_RolledCaption;
        private Cell m_Pressed;
        private Cell m_Hovered;
        private int m_PressedButton;
        private int m_Used;
        private int m_Gold;
        private float m_ContentHeight;

        /// <summary>Section, index inside the section's arrays of the message, pointer button and whether Shift was held.</summary>
        public event Action<VendorSection, int, int, bool> Clicked;

        /// <summary>The pointer entered an offer: section, index and the panel rectangle of its slot.</summary>
        public event Action<VendorSection, int, Rect> Entered;

        /// <summary>The pointer left the hovered offer, or that offer is gone.</summary>
        public event Action Left;

        /// <summary>Builds the empty view as a child of <paramref name="parent"/>.</summary>
        /// <param name="parent">Content area of the window.</param>
        /// <param name="config">Layout of the vendor window.</param>
        public VendorStockView(VisualElement parent, VendorWindowConfig config)
        {
            m_Config = config;
            m_Style = config.window;

            m_Scroll = HudWindowFrame.BuildScrollView("vendor-stock", m_Style);
            m_Scroll.style.width = Width(config);
            m_Scroll.style.flexShrink = 0f;
            parent.Add(m_Scroll);

            m_Empty = HudWindowFrame.BuildText(VendorHudText.EmptyStock, config.headerFontSize, m_Style.MutedText);
            m_Empty.name = "vendor-empty";
            m_Empty.style.width = Width(config);
            m_Empty.style.whiteSpace = WhiteSpace.Normal;
            m_Empty.style.display = DisplayStyle.None;
            parent.Add(m_Empty);
        }

        /// <summary>Width of the goods including the room of the scroller.</summary>
        /// <param name="config">Layout of the vendor window.</param>
        public static float Width(VendorWindowConfig config)
        {
            return Mathf.Max(1, config.columns) * CellWidth(config) + HudWindowFrame.ScrollerReserve;
        }

        /// <summary>Element name of the slot area of a block, e.g. <c>vendor-section-goods</c>.</summary>
        /// <param name="section">Block of the window.</param>
        public static string BlockName(VendorSection section) => section switch
        {
            VendorSection.Goods => "vendor-section-goods",
            VendorSection.Rolled => "vendor-section-rolled",
            _ => "vendor-section-buyback",
        };

        /// <summary>Offers the view shows in <paramref name="section"/>; sold rolled items do not count.</summary>
        /// <param name="section">Block of the window.</param>
        public int SlotCount(VendorSection section) => m_Counts[(int)section];

        /// <summary>Lays the offers of <paramref name="message"/> out and colours the prices for <paramref name="gold"/>.</summary>
        /// <param name="message">Stock the server sent.</param>
        /// <param name="gold">Gold of the player.</param>
        public void Show(in VendorStockMessage message, int gold)
        {
            m_Scroll.Clear();
            m_Used = 0;
            m_Gold = gold;
            m_ContentHeight = 0f;
            m_RolledCaption = null;
            m_Pressed = null;

            int fixedCount = CountOf(message.FixedItems);
            VisualElement block = AddSection(VendorSection.Goods, fixedCount, VendorHudText.SectionCaption(VendorSection.Goods, fixedCount));
            for (int index = 0, offset = 0; block != null && index < message.FixedItems.Length; index++)
            {
                if (message.FixedItems[index] > 0)
                {
                    Place(block, offset++, VendorSection.Goods, index, message.FixedItems[index], 1, ValueAt(message.FixedPrices, index));
                }
            }

            int rolledCount = CountOf(message.Rolled, null);
            block = AddSection(VendorSection.Rolled, rolledCount, VendorHudText.RolledCaption(rolledCount, message.SecondsUntilRestock));
            for (int index = 0, offset = 0; block != null && index < message.Rolled.Length; index++)
            {
                if (!message.Rolled[index].IsEmpty)
                {
                    Place(block, offset++, VendorSection.Rolled, index, message.Rolled[index].TemplateId, 1, ValueAt(message.RolledPrices, index));
                }
            }

            int buybackCount = CountOf(message.Buyback, message.BuybackCounts);
            block = AddSection(VendorSection.Buyback, buybackCount, VendorHudText.SectionCaption(VendorSection.Buyback, buybackCount));
            for (int index = 0, offset = 0; block != null && index < message.Buyback.Length; index++)
            {
                int pieces = ValueAt(message.BuybackCounts, index);
                if (!message.Buyback[index].IsEmpty && pieces > 0)
                {
                    Place(block, offset++, VendorSection.Buyback, index, message.Buyback[index].TemplateId, pieces, ValueAt(message.BuybackPrices, index));
                }
            }

            bool hasOffers = m_ContentHeight > 0f;
            m_Scroll.style.height = Mathf.Min(m_ContentHeight, m_Config.stockMaxHeight);
            m_Scroll.style.display = hasOffers ? DisplayStyle.Flex : DisplayStyle.None;
            m_Empty.style.display = hasOffers ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshHover();
        }

        /// <summary>Colours every price for the player's gold: unaffordable prices turn red.</summary>
        /// <param name="gold">Gold of the player.</param>
        public void SetGold(int gold)
        {
            m_Gold = gold;
            for (int index = 0; index < m_Used; index++)
            {
                ApplyPriceColor(m_Cells[index]);
            }
        }

        /// <summary>Replaces the caption of the rolled items, e.g. while the restock time runs down.</summary>
        /// <param name="caption">New caption text.</param>
        public void SetRolledCaption(string caption)
        {
            if (m_RolledCaption != null)
            {
                m_RolledCaption.text = caption;
            }
        }

        private static float CellWidth(VendorWindowConfig config) => config.slotSize + config.slotGap;

        private float CellHeight => m_Config.slotSize + m_Config.priceHeight;

        private static int CountOf(int[] entries)
        {
            int count = 0;
            for (int index = 0; entries != null && index < entries.Length; index++)
            {
                if (entries[index] > 0)
                {
                    count++;
                }
            }
            return count;
        }

        private static int CountOf(ItemInstance[] items, int[] pieces)
        {
            int count = 0;
            for (int index = 0; items != null && index < items.Length; index++)
            {
                if (!items[index].IsEmpty && (pieces == null || ValueAt(pieces, index) > 0))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Value at <paramref name="index"/>; 0 when a malformed message has a shorter array.</summary>
        private static int ValueAt(int[] values, int index) => values != null && index < values.Length ? values[index] : 0;

        /// <summary>Adds caption and slot area of a block; <c>null</c> for a block without offers.</summary>
        private VisualElement AddSection(VendorSection section, int count, string captionText)
        {
            m_Counts[(int)section] = count;
            if (count == 0)
            {
                return null;
            }
            bool first = m_ContentHeight <= 0f;
            Label caption = HudWindowFrame.BuildCaption(captionText, m_Style);
            caption.name = "vendor-section-caption";
            caption.style.height = m_Config.sectionCaptionHeight;
            caption.style.marginTop = first ? 0f : m_Config.sectionSpacing;
            caption.style.unityTextAlign = TextAnchor.MiddleLeft;
            m_Scroll.Add(caption);
            if (section == VendorSection.Rolled)
            {
                m_RolledCaption = caption;
            }

            int columns = Mathf.Max(1, m_Config.columns);
            float height = InventoryGridLayout.Extent(InventoryGridLayout.Rows(count, columns), CellHeight, m_Config.rowSpacing);
            VisualElement block = new() { name = BlockName(section) };
            block.style.width = columns * CellWidth(m_Config);
            block.style.height = height;
            block.style.flexShrink = 0f;
            block.pickingMode = PickingMode.Ignore;
            m_Scroll.Add(block);
            m_ContentHeight += (first ? 0f : m_Config.sectionSpacing) + m_Config.sectionCaptionHeight + height;
            return block;
        }

        private void Place(VisualElement block, int offset, VendorSection section, int index, int templateId, int pieces, int price)
        {
            Cell cell = NextCell();
            cell.Section = section;
            cell.Index = index;
            cell.Price = price;
            InventoryGridLayout.CellOf(offset, Mathf.Max(1, m_Config.columns), out int row, out int column);
            cell.Root.style.left = column * CellWidth(m_Config);
            cell.Root.style.top = row * (CellHeight + m_Config.rowSpacing);
            cell.View.Render(templateId, pieces);
            cell.PriceLabel.text = VendorHudText.Price(price);
            ApplyPriceColor(cell);
            block.Add(cell.Root);
        }

        private void ApplyPriceColor(Cell cell)
        {
            bool affordable = VendorWindowRules.CanAfford(cell.Price, m_Gold);
            cell.PriceLabel.style.color = new StyleColor(affordable ? m_Style.Text : m_Config.Unaffordable);
        }

        private Cell NextCell()
        {
            if (m_Used == m_Cells.Count)
            {
                m_Cells.Add(BuildCell());
            }
            return m_Cells[m_Used++];
        }

        private Cell BuildCell()
        {
            Cell cell = new() { Order = m_Cells.Count };
            cell.Root = new VisualElement { name = "vendor-offer" };
            cell.Root.style.position = Position.Absolute;
            cell.Root.style.width = CellWidth(m_Config);
            cell.Root.style.height = CellHeight;
            cell.Root.pickingMode = PickingMode.Ignore;

            cell.Slot = ItemSlotFrame.Build(SlotName, m_Config.slotSize, m_Style);
            cell.Slot.style.position = Position.Absolute;
            cell.Slot.style.left = m_Config.slotGap * 0.5f;
            cell.Slot.style.top = 0f;
            cell.Root.Add(cell.Slot);
            cell.View = new ItemSlotView(cell.Slot, m_Config.itemIconKeyPrefix, m_Config.qualityBorderWidth, m_Config.countFontSize);

            cell.PriceLabel = HudWindowFrame.BuildText(string.Empty, m_Config.priceFontSize, m_Style.Text);
            cell.PriceLabel.name = PriceName;
            cell.PriceLabel.style.position = Position.Absolute;
            cell.PriceLabel.style.left = 0f;
            cell.PriceLabel.style.right = 0f;
            cell.PriceLabel.style.top = m_Config.slotSize;
            cell.PriceLabel.style.height = m_Config.priceHeight;
            cell.PriceLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            cell.Root.Add(cell.PriceLabel);

            cell.Slot.RegisterCallback<PointerDownEvent>(evt => OnPressed(cell, evt.button));
            cell.Slot.RegisterCallback<PointerUpEvent>(evt => OnReleased(cell, evt.button, evt.shiftKey));
            cell.Slot.RegisterCallback<PointerEnterEvent>(_ => OnEntered(cell));
            cell.Slot.RegisterCallback<PointerLeaveEvent>(_ => OnLeft(cell));
            return cell;
        }

        private bool IsShown(Cell cell) => cell != null && cell.Order < m_Used;

        private void OnPressed(Cell cell, int button)
        {
            m_Pressed = cell;
            m_PressedButton = button;
        }

        private void OnReleased(Cell cell, int button, bool shift)
        {
            bool clicked = m_Pressed == cell && m_PressedButton == button && IsShown(cell);
            m_Pressed = null;
            if (clicked)
            {
                Clicked?.Invoke(cell.Section, cell.Index, button, shift);
            }
        }

        private void OnEntered(Cell cell)
        {
            m_Hovered = cell;
            if (IsShown(cell))
            {
                Entered?.Invoke(cell.Section, cell.Index, cell.Slot.worldBound);
            }
        }

        private void OnLeft(Cell cell)
        {
            if (m_Pressed == cell)
            {
                m_Pressed = null;
            }
            if (m_Hovered == cell)
            {
                m_Hovered = null;
                Left?.Invoke();
            }
        }

        /// <summary>After a new stock the slot under the pointer may show another offer or none.</summary>
        private void RefreshHover()
        {
            if (m_Hovered == null)
            {
                return;
            }
            if (IsShown(m_Hovered))
            {
                Entered?.Invoke(m_Hovered.Section, m_Hovered.Index, m_Hovered.Slot.worldBound);
            }
            else
            {
                m_Hovered = null;
                Left?.Invoke();
            }
        }
    }
}
