using System;
using Newtonsoft.Json;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Look of loot on the ground and of its name labels. Source:
    /// <c>StreamingAssets/interface/loot_config.json</c>; a missing file or key keeps the default
    /// stated here. Pixel sizes are HUD pixels at the reference resolution, colours are HTML
    /// colour texts (<c>#RRGGBB</c> or <c>#RRGGBBAA</c>).
    /// </summary>
    [Serializable]
    public sealed class LootConfig
    {
        private const int QualityCount = 6;
        private const int FallbackQuality = 2;

        /// <summary>Distance in world units around the camera within which loot gets a renderer.</summary>
        public float viewDistance = 30f;

        /// <summary>Seconds between two checks which loot lies within <see cref="viewDistance"/>.</summary>
        public float viewCheckInterval = 0.25f;

        /// <summary>Sorting order of loot that lies on the ground: above the map ground layers, below units.</summary>
        public int restingSortingOrder = -600;

        /// <summary>Sorting order of loot during the drop animation: the order of units.</summary>
        public int flyingSortingOrder = 0;

        /// <summary>
        /// Size factor of the loot art. FLARE draws it for map tiles of 192 pixels, a Riftstorm cell
        /// has 64: one third keeps the item as large against a cell as in FLARE.
        /// </summary>
        public float spriteScale = 0.3333f;

        /// <summary>Extra world units around the resting sprite that still count as a click on it.</summary>
        public float spritePickPadding = 0.12f;

        /// <summary>Cells the player stops short of the pickup range, so the server sees him inside it.</summary>
        public float pickupRangeMarginCells = 0.4f;

        /// <summary>Font size of the name labels.</summary>
        public int labelFontSize = 13;

        /// <summary>Distance between the item's ground position and the bottom edge of its label.</summary>
        public float labelMargin = 30f;

        /// <summary>Horizontal padding between the text and the edge of the label background.</summary>
        public float labelPaddingX = 6f;

        /// <summary>Vertical padding between the text and the edge of the label background.</summary>
        public float labelPaddingY = 2f;

        /// <summary>Gap between two labels that were pushed apart.</summary>
        public float labelSpacing = 2f;

        /// <summary>Background of a label.</summary>
        public string labelBackground = "#000000B4";

        /// <summary>Background of the label under the mouse.</summary>
        public string labelHoverBackground = "#3A3320E6";

        /// <summary>Opacity factor of the label of loot that is reserved for another player.</summary>
        public float reservedLabelAlpha = 0.45f;

        /// <summary>
        /// Text colours by item quality 1..6 (junk, common, uncommon, rare, epic, legendary). The one
        /// colour table of item names; read it through <see cref="QualityColor"/>.
        /// </summary>
        public string[] qualityColors = { "#9D9D9D", "#FFFFFF", "#1EFF00", "#3B8CFF", "#FFD100", "#B048F8" };

        [NonSerialized] private Color[] m_QualityColors;
        [NonSerialized] private Color? m_LabelBackground;
        [NonSerialized] private Color? m_LabelHoverBackground;

        /// <summary>Background colour of a label.</summary>
        [JsonIgnore]
        public Color LabelBackgroundColor => m_LabelBackground ??= Parse(labelBackground, new Color(0f, 0f, 0f, 0.7f));

        /// <summary>Background colour of the label under the mouse.</summary>
        [JsonIgnore]
        public Color LabelHoverBackgroundColor =>
            m_LabelHoverBackground ??= Parse(labelHoverBackground, new Color(0.23f, 0.2f, 0.13f, 0.9f));

        /// <summary>
        /// Name colour of an item of <paramref name="quality"/>; a quality outside 1..6 (items
        /// without one, gold) uses the colour of common items.
        /// </summary>
        /// <param name="quality">Value of <c>ItemTemplate.Quality</c>.</param>
        public Color QualityColor(int quality)
        {
            m_QualityColors ??= ParseQualityColors();
            int index = quality >= 1 && quality <= QualityCount ? quality : FallbackQuality;
            return m_QualityColors[index - 1];
        }

        private Color[] ParseQualityColors()
        {
            LootConfig defaults = new();
            Color[] colors = new Color[QualityCount];
            for (int index = 0; index < QualityCount; index++)
            {
                Color fallback = Parse(defaults.qualityColors[index], Color.white);
                string text = qualityColors != null && index < qualityColors.Length ? qualityColors[index] : null;
                colors[index] = Parse(text, fallback);
            }
            return colors;
        }

        private static Color Parse(string html, Color fallback)
        {
            return !string.IsNullOrEmpty(html) && ColorUtility.TryParseHtmlString(html, out Color color) ? color : fallback;
        }
    }
}
