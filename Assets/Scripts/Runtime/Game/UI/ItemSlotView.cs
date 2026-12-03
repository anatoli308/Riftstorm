using Riftstorm.Game.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Content of an item slot of the inventory or the character window: icon, stack count in
    /// the lower right corner and a thin border in the quality colour. The slot frame itself
    /// (idle / hover / press) belongs to the element this view decorates.
    /// </summary>
    internal sealed class ItemSlotView
    {
        private const float CountInset = 2f;
        private const float PlaceholderFontSize = 10f;

        private readonly VisualElement m_Icon;
        private readonly VisualElement m_Border;
        private readonly Label m_Count;
        private readonly Label m_Placeholder;
        private readonly string m_IconKeyPrefix;

        /// <summary>The slot element; pointer handlers and tooltips attach here.</summary>
        public VisualElement Root { get; }

        /// <summary>True while the slot shows an item with a known template.</summary>
        public bool HasItem { get; private set; }

        /// <summary>Icon of the shown item, or <c>null</c>.</summary>
        public Texture2D Icon { get; private set; }

        /// <summary>Adds icon, quality border and count label to <paramref name="root"/>.</summary>
        /// <param name="root">Slot element with the frame.</param>
        /// <param name="iconKeyPrefix">Texture key prefix of item icons, e.g. <c>item_icons/</c>.</param>
        /// <param name="borderWidth">Width of the quality border in pixels.</param>
        /// <param name="countFontSize">Font size of the stack count.</param>
        /// <param name="placeholder">Dimmed text an empty slot shows, e.g. the name of an equipment slot; <c>null</c> for none.</param>
        /// <param name="placeholderColor">Colour of <paramref name="placeholder"/>.</param>
        public ItemSlotView(VisualElement root, string iconKeyPrefix, float borderWidth, float countFontSize,
            string placeholder = null, Color placeholderColor = default)
        {
            Root = root;
            m_IconKeyPrefix = iconKeyPrefix;
            if (!string.IsNullOrEmpty(placeholder))
            {
                m_Placeholder = BuildPlaceholder(placeholder, placeholderColor);
            }

            m_Icon = BuildOverlay("item-slot-icon");
            m_Border = BuildOverlay("item-slot-quality");
            HudStyle.ApplyBorder(m_Border, Color.white, borderWidth);
            m_Border.style.display = DisplayStyle.None;

            m_Count = new Label { name = "item-slot-count" };
            m_Count.style.position = Position.Absolute;
            m_Count.style.right = CountInset;
            m_Count.style.bottom = CountInset;
            m_Count.style.fontSize = countFontSize;
            m_Count.style.color = Color.white;
            m_Count.style.unityTextAlign = TextAnchor.MiddleRight;
            m_Count.pickingMode = PickingMode.Ignore;
            m_Count.style.display = DisplayStyle.None;
            root.Add(m_Count);
        }

        /// <summary>Shows the item <paramref name="templateId"/>; 0, an unknown template or no pieces empties the slot.</summary>
        /// <param name="templateId">Entry of the item template.</param>
        /// <param name="count">Pieces in the slot.</param>
        public void Render(int templateId, int count)
        {
            ItemTemplate template = templateId > 0 && count > 0 ? ItemCatalogLoader.GetTemplateOrNull(templateId) : null;
            HasItem = template != null;
            Icon = HasItem ? ConfigTextureResolver.LoadItemIconOrNull(nameof(ItemSlotView), template.Icon, m_IconKeyPrefix) : null;
            m_Icon.style.backgroundImage = Icon != null ? new StyleBackground(Icon) : new StyleBackground(StyleKeyword.Null);
            m_Border.style.display = HasItem ? DisplayStyle.Flex : DisplayStyle.None;
            if (m_Placeholder != null)
            {
                m_Placeholder.style.display = HasItem ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (HasItem)
            {
                Color color = ItemTooltipSource.QualityColor(template.Quality);
                m_Border.style.borderTopColor = color;
                m_Border.style.borderBottomColor = color;
                m_Border.style.borderLeftColor = color;
                m_Border.style.borderRightColor = color;
            }
            bool showCount = HasItem && template.IsStackable && count > 1;
            m_Count.style.display = showCount ? DisplayStyle.Flex : DisplayStyle.None;
            if (showCount)
            {
                m_Count.text = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        private Label BuildPlaceholder(string text, Color color)
        {
            Label label = new(text) { name = "item-slot-placeholder" };
            label.style.position = Position.Absolute;
            label.style.left = 0;
            label.style.right = 0;
            label.style.top = 0;
            label.style.bottom = 0;
            label.style.marginLeft = 0;
            label.style.marginRight = 0;
            label.style.paddingLeft = 0;
            label.style.paddingRight = 0;
            label.style.fontSize = PlaceholderFontSize;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.pickingMode = PickingMode.Ignore;
            Root.Add(label);
            return label;
        }

        private VisualElement BuildOverlay(string name)
        {
            VisualElement overlay = new() { name = name };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.right = 0;
            overlay.style.top = 0;
            overlay.style.bottom = 0;
            overlay.pickingMode = PickingMode.Ignore;
            Root.Add(overlay);
            return overlay;
        }
    }
}
