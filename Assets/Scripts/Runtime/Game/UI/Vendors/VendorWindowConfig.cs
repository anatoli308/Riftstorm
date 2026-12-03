using System;
using UnityEngine;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>
    /// Layout of the vendor window. Source: <c>StreamingAssets/interface/vendor_config.json</c>;
    /// missing keys keep these defaults, unknown keys are ignored. Texture keys are paths below
    /// <c>Art</c> without extension.
    /// </summary>
    [Serializable]
    public sealed class VendorWindowConfig
    {
        /// <summary>Distance of the window from the left screen edge.</summary>
        public float anchorLeft = 60f;
        /// <summary>Distance of the window from the top screen edge.</summary>
        public float anchorTop = 130f;
        /// <summary>Frame, title bar, colours and slot look of the window.</summary>
        public HudWindowStyle window = new();

        /// <summary>Offers per row.</summary>
        public int columns = 8;
        /// <summary>Edge length of a slot in pixels.</summary>
        public float slotSize = 44f;
        /// <summary>Horizontal distance between two slots; the price below a slot may use it.</summary>
        public float slotGap = 16f;
        /// <summary>Height of the price line below a slot.</summary>
        public float priceHeight = 16f;
        /// <summary>Font size of the price below a slot.</summary>
        public float priceFontSize = 12f;
        /// <summary>Distance between two rows of offers.</summary>
        public float rowSpacing = 6f;
        /// <summary>Height of the caption of a block ("Goods — 12").</summary>
        public float sectionCaptionHeight = 20f;
        /// <summary>Distance between two blocks.</summary>
        public float sectionSpacing = 8f;
        /// <summary>Largest height of the goods; longer content scrolls.</summary>
        public float stockMaxHeight = 420f;

        /// <summary>Font size of the stack count in the lower right corner of a slot.</summary>
        public float countFontSize = 13f;
        /// <summary>Width of the border in the quality colour around an item.</summary>
        public float qualityBorderWidth = 2f;
        /// <summary>Prefix of the texture key of an item icon.</summary>
        public string itemIconKeyPrefix = "item_icons/";

        /// <summary>Font size of the header line (subname, gold).</summary>
        public float headerFontSize = 15f;
        /// <summary>Distance between the header line and the goods.</summary>
        public float headerSpacing = 10f;
        /// <summary>Coin icon left of the gold; empty = no icon.</summary>
        public string goldIconTexture = "item_icons/icon_item_coin01";
        /// <summary>Edge length of the coin icon.</summary>
        public float goldIconSize = 22f;
        /// <summary>Distance between coin icon and gold.</summary>
        public float goldIconSpacing = 6f;

        /// <summary>Font size of the hint line below the goods.</summary>
        public float hintFontSize = 12f;
        /// <summary>Distance between the goods and the hint line.</summary>
        public float hintSpacing = 10f;
        /// <summary>Colour of a price the player cannot pay (<c>#RRGGBB</c>).</summary>
        public string unaffordableColor = "#FF4040";

        /// <summary>Colour of a price the player cannot pay.</summary>
        public Color Unaffordable => HudWindowStyle.Parse(unaffordableColor, Color.red);
    }
}
