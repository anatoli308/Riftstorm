using System;
using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Look of a HUD window drawn by <see cref="HudWindowFrame"/> and of the item slots inside it
    /// (<see cref="ItemSlotFrame"/>). Lives as the object <c>window</c> in the config file of each
    /// window; missing keys keep these defaults. Colours are HTML strings (<c>#RRGGBB</c> or <c>#RRGGBBAA</c>).
    /// </summary>
    [Serializable]
    public sealed class HudWindowStyle
    {
        /// <summary>Distance between the window border and its content.</summary>
        public float padding = 14f;

        /// <summary>Height of the title bar.</summary>
        public float titleBarHeight = 34f;

        /// <summary>Font size of the window title.</summary>
        public float titleFontSize = 18f;

        /// <summary>Edge length of the close button.</summary>
        public float closeButtonSize = 20f;

        /// <summary>Width of the window border.</summary>
        public float borderWidth = 1f;

        /// <summary>Font size of captions and footer text inside the window.</summary>
        public float captionFontSize = 13f;

        /// <summary>Background of the window.</summary>
        public string panelColor = "#0A0A0FF2";

        /// <summary>Background of the title bar.</summary>
        public string titleBarColor = "#17141CFF";

        /// <summary>Border of the window, title text and captions.</summary>
        public string accentColor = "#C7A633";

        /// <summary>Normal text inside the window.</summary>
        public string textColor = "#E6E0CC";

        /// <summary>Hints and labels of empty slots.</summary>
        public string mutedTextColor = "#8A8A90";

        /// <summary>Background of an item slot.</summary>
        public string slotColor = "#101016FF";

        /// <summary>Border of an item slot.</summary>
        public string slotBorderColor = "#3B3626";

        /// <summary>Background of an item slot under the pointer.</summary>
        public string slotHoverColor = "#2C2512FF";

        /// <summary>Background of the window.</summary>
        public Color Panel => Parse(panelColor, HudStyle.PanelBackground);

        /// <summary>Background of the title bar.</summary>
        public Color TitleBar => Parse(titleBarColor, HudStyle.SlotBackground);

        /// <summary>Border, title and captions.</summary>
        public Color Accent => Parse(accentColor, HudStyle.AccentGold);

        /// <summary>Normal text.</summary>
        public Color Text => Parse(textColor, Color.white);

        /// <summary>Hints and labels of empty slots.</summary>
        public Color MutedText => Parse(mutedTextColor, Color.gray);

        /// <summary>Background of an item slot.</summary>
        public Color Slot => Parse(slotColor, HudStyle.SlotBackground);

        /// <summary>Border of an item slot.</summary>
        public Color SlotBorder => Parse(slotBorderColor, Color.black);

        /// <summary>Background of a hovered item slot.</summary>
        public Color SlotHover => Parse(slotHoverColor, HudStyle.ButtonHover);

        /// <summary>Reads an HTML colour; an empty or malformed text gives <paramref name="fallback"/>.</summary>
        /// <param name="html">Colour as <c>#RRGGBB</c> or <c>#RRGGBBAA</c>.</param>
        /// <param name="fallback">Colour used when the text cannot be read.</param>
        public static Color Parse(string html, Color fallback)
        {
            return !string.IsNullOrWhiteSpace(html) && ColorUtility.TryParseHtmlString(html, out Color color) ? color : fallback;
        }
    }
}
