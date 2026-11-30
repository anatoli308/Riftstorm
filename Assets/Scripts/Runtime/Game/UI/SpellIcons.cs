using Riftstorm.Game.Spells;
using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Loest das <c>icon</c>-Feld eines Spell-Templates auf eine Textur auf.
    /// Blanke Dateinamen (z. B. <c>"Whirlwind.png"</c>) liegen unter
    /// <c>Art/spell_icons</c>; Item- und Scroll-Spells unter <c>Art/item_icons</c>.
    /// </summary>
    internal static class SpellIcons
    {
        /// <summary>Liefert die Icon-Textur des Spells oder <c>null</c>, wenn keine vorhanden ist.</summary>
        public static Texture2D LoadOrNull(SpellTemplate template)
        {
            if (template == null || string.IsNullOrWhiteSpace(template.Icon))
            {
                return null;
            }
            return ConfigTextureResolver.LoadTextureOrNull("SpellIcons", ToTextureKey(template.Icon));
        }

        /// <summary>Wandelt einen Icon-Dateinamen in den Textur-Key des TextureManagers um.</summary>
        public static string ToTextureKey(string icon)
        {
            string normalized = icon.Replace('\\', '/');
            int dot = normalized.LastIndexOf('.');
            int slash = normalized.LastIndexOf('/');
            if (dot > slash)
            {
                normalized = normalized[..dot];
            }
            if (normalized.IndexOf('/') < 0)
            {
                // Item-Use-Effekte sind Spells, deren Icon-Datei mit "item_" oder
                // "icon_item_" beginnt (Traenke, Scrolls).
                bool isItem = normalized.StartsWith("item_", System.StringComparison.OrdinalIgnoreCase)
                              || normalized.StartsWith("icon_item_", System.StringComparison.OrdinalIgnoreCase);
                normalized = (isItem ? "item_icons/" : "spell_icons/") + normalized;
            }
            return normalized;
        }
    }
}
