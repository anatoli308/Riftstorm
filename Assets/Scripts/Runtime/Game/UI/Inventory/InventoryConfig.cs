using System;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>
    /// Datengetriebene Konfiguration fuer das Inventar-Panel.
    /// Quelle: <c>StreamingAssets/interface/inventory_config.json</c>.
    /// Felder tragen Defaults; fehlende Keys uebernehmen diese.
    /// </summary>
    /// <remarks>
    /// Textur-Keys sind relative Pfade unter <c>Application.dataPath/Art</c>
    /// ohne Extension (z. B. <c>"interface/inventory"</c>), aufgeloest ueber
    /// den <see cref="Management.TextureManagement.TextureManager"/>.
    /// </remarks>
    [Serializable]
    public sealed class InventoryConfig
    {
        // ---------------------------------------------------------------------
        // Panel-Anchor (rechts-unten verankert, wie WoW-Default)
        // ---------------------------------------------------------------------

        /// <summary>Panel-Breite in Pixeln (sollte zur Aspect-Ratio der Hintergrund-Textur passen).</summary>
        public float panelWidth = 380f;
        /// <summary>Panel-Hoehe in Pixeln.</summary>
        public float panelHeight = 460f;
        /// <summary>Abstand des Panels vom rechten Bildschirmrand.</summary>
        public float anchorRight = 16f;
        /// <summary>Abstand des Panels vom unteren Bildschirmrand.</summary>
        public float anchorBottom = 220f;

        // ---------------------------------------------------------------------
        // Grid-Layout (7x7 = 49 Slots, deckt PlayerInventory.Capacity)
        // ---------------------------------------------------------------------

        /// <summary>Spalten im Slot-Grid.</summary>
        public int columns = 7;
        /// <summary>Zeilen im Slot-Grid.</summary>
        public int rows = 7;
        /// <summary>Linker Inset des Grids im Panel.</summary>
        public float gridLeft = 22f;
        /// <summary>Oberer Inset des Grids im Panel.</summary>
        public float gridTop = 60f;
        /// <summary>Kantenlaenge eines Slots in Pixeln.</summary>
        public float slotSize = 40f;
        /// <summary>Abstand zwischen zwei Slots in Pixeln.</summary>
        public float slotSpacing = 4f;

        /// <summary>
        /// Optionaler horizontaler Pixel-Offset pro Spalte (Laenge sollte
        /// <see cref="columns"/> entsprechen). Wird per <c>style.translate</c>
        /// angewandt und veraendert das Layout-Flow nicht. Leer = kein Offset.
        /// Analog zu <c>hud_config.actionBarBottomSlotOffsetsX</c>.
        /// </summary>
        public float[] slotOffsetsX = System.Array.Empty<float>();

        /// <summary>
        /// Optionaler vertikaler Pixel-Offset pro Zeile (Laenge sollte
        /// <see cref="rows"/> entsprechen). Wird per <c>style.translate</c>
        /// angewandt und veraendert das Layout-Flow nicht. Leer = kein Offset.
        /// </summary>
        public float[] slotOffsetsY = System.Array.Empty<float>();

        // ---------------------------------------------------------------------
        // Texturen
        // ---------------------------------------------------------------------

        /// <summary>Hintergrund-Textur des Inventar-Panels.</summary>
        public string backgroundTexture = "interface/inventory";
        /// <summary>Idle-Frame fuer leere Slots (optional).</summary>
        public string slotIdleTexture = "interface/icons/gameicon40_idle";
        /// <summary>Hover-Frame, wird beim Mouseover ueber den Idle-Frame gelegt.</summary>
        public string slotHoverTexture = "interface/icons/gameicon40_hover";
        /// <summary>Press-Frame, wird waehrend gedruecktem Pointer ueber Idle/Hover gelegt.</summary>
        public string slotPressTexture = "interface/icons/gameicon40_press";

        // ---------------------------------------------------------------------
        // Stack-Count-Label
        // ---------------------------------------------------------------------

        /// <summary>Schriftgroesse des Stack-Count-Labels rechts-unten im Slot.</summary>
        public float countFontSize = 11f;

        /// <summary>Breite des Rahmens in der Qualitaetsfarbe um einen belegten Slot (Pixel).</summary>
        public float qualityBorderWidth = 2f;

        // ---------------------------------------------------------------------
        // Gold-Anzeige (Phase 17 Placeholder; PlayerWallet folgt spaeter)
        // ---------------------------------------------------------------------

        /// <summary>Linker Inset des Gold-Labels im Panel.</summary>
        public float goldLeft = 22f;
        /// <summary>Abstand des Gold-Labels vom unteren Panel-Rand.</summary>
        public float goldBottom = 22f;
        /// <summary>Schriftgroesse des Gold-Labels.</summary>
        public float goldFontSize = 16f;
        /// <summary>Muenz-Icon links neben dem Gold-Label; leer oder fehlend = kein Icon.</summary>
        public string goldIconTexture = "item_icons/icon_item_coin01";
        /// <summary>Kantenlaenge des Muenz-Icons in Pixeln.</summary>
        public float goldIconSize = 28f;
        /// <summary>Abstand zwischen Muenz-Icon und Gold-Label.</summary>
        public float goldIconSpacing = 6f;

        // ---------------------------------------------------------------------
        // Input
        // ---------------------------------------------------------------------

        /// <summary>InputSystem-Binding-Path fuer den Toggle (Default: <c>I</c>).</summary>
        public string toggleBinding = "<Keyboard>/i";

        // ---------------------------------------------------------------------
        // Item-Icon-Resolution
        // ---------------------------------------------------------------------

        /// <summary>Praefix unter dem <see cref="Items.ItemTemplate.Icon"/> aufgeloest wird (z. B. <c>item_icons/icon_item_potion_hp02_1</c>).</summary>
        public string itemIconKeyPrefix = "item_icons/";
    }
}
