using System;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>
    /// Datengetriebene Konfiguration fuer das Inventar-Fenster.
    /// Quelle: <c>StreamingAssets/interface/inventory_config.json</c>.
    /// Felder tragen Defaults; fehlende Keys uebernehmen diese, unbekannte Keys werden ignoriert.
    /// </summary>
    /// <remarks>
    /// Textur-Keys sind relative Pfade unter <c>Application.dataPath/Art</c>
    /// ohne Extension, aufgeloest ueber den
    /// <see cref="Management.TextureManagement.TextureManager"/>.
    /// </remarks>
    [Serializable]
    public sealed class InventoryConfig
    {
        // ---------------------------------------------------------------------
        // Fenster (oben rechts verankert; waechst mit den Taschen nach unten)
        // ---------------------------------------------------------------------

        /// <summary>Abstand des Fensters vom rechten Bildschirmrand (haelt die rechte Action-Bar frei).</summary>
        public float anchorRight = 85f;
        /// <summary>Abstand des Fensters vom oberen Bildschirmrand.</summary>
        public float anchorTop = 130f;
        /// <summary>Rahmen, Titelzeile, Farben und Slot-Optik des Fensters.</summary>
        public HudWindowStyle window = new();

        // ---------------------------------------------------------------------
        // Grid (Abschnitte: Rucksack, dann jede angelegte Tasche)
        // ---------------------------------------------------------------------

        /// <summary>Spalten im Slot-Grid.</summary>
        public int columns = 10;
        /// <summary>Kantenlaenge eines Slots in Pixeln.</summary>
        public float slotSize = 44f;
        /// <summary>Abstand zwischen zwei Slots in Pixeln.</summary>
        public float slotSpacing = 4f;
        /// <summary>Hoehe der Ueberschrift eines Abschnitts ("Backpack — 20").</summary>
        public float sectionCaptionHeight = 20f;
        /// <summary>Abstand zwischen zwei Abschnitten.</summary>
        public float sectionSpacing = 8f;
        /// <summary>Groesste Hoehe des Grids; laengerer Inhalt scrollt.</summary>
        public float gridMaxHeight = 470f;

        // ---------------------------------------------------------------------
        // Taschenleiste
        // ---------------------------------------------------------------------

        /// <summary>Icon der Rucksack-Markierung links in der Taschenleiste; leer = nur Rahmen.</summary>
        public string backpackIconTexture = "item_icons/icon_item_sack03";
        /// <summary>Abstand zwischen Taschenleiste und Grid.</summary>
        public float bagBarSpacing = 10f;

        // ---------------------------------------------------------------------
        // Slot-Inhalt
        // ---------------------------------------------------------------------

        /// <summary>Schriftgroesse des Stack-Count-Labels rechts-unten im Slot.</summary>
        public float countFontSize = 13f;
        /// <summary>Breite des Rahmens in der Qualitaetsfarbe um einen belegten Slot (Pixel).</summary>
        public float qualityBorderWidth = 2f;
        /// <summary>Praefix unter dem <see cref="Items.ItemTemplate.Icon"/> aufgeloest wird (z. B. <c>item_icons/icon_item_potion_hp02_1</c>).</summary>
        public string itemIconKeyPrefix = "item_icons/";

        // ---------------------------------------------------------------------
        // Fusszeile (Gold, belegte / vorhandene Slots)
        // ---------------------------------------------------------------------

        /// <summary>Schriftgroesse von Gold und Slot-Zaehler.</summary>
        public float goldFontSize = 15f;
        /// <summary>Muenz-Icon links neben dem Gold-Label; leer oder fehlend = kein Icon.</summary>
        public string goldIconTexture = "item_icons/icon_item_coin01";
        /// <summary>Kantenlaenge des Muenz-Icons in Pixeln.</summary>
        public float goldIconSize = 22f;
        /// <summary>Abstand zwischen Muenz-Icon und Gold-Label.</summary>
        public float goldIconSpacing = 6f;
        /// <summary>Abstand zwischen Grid und Fusszeile.</summary>
        public float footerSpacing = 10f;
    }
}
