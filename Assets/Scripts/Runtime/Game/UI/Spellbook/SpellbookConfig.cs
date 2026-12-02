using System;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// Datengetriebene Konfiguration fuer das Spellbook-Overlay.
    /// Quelle: <c>StreamingAssets/interface/spellbook_config.json</c>.
    /// Felder tragen Defaults; fehlende Keys uebernehmen diese.
    /// </summary>
    [Serializable]
    public sealed class SpellbookConfig
    {
        /// <summary>InputSystem-Binding zum Oeffnen und Schliessen.</summary>
        public string toggleBinding = "<Keyboard>/p";

        /// <summary>Abstand des Panels vom linken Bildschirmrand.</summary>
        public float anchorLeft = 16f;
        /// <summary>Abstand des Panels vom oberen Bildschirmrand.</summary>
        public float anchorTop = 140f;
        /// <summary>Panel-Hoehe in Pixeln; die Spell-Liste scrollt darin.</summary>
        public float panelHeight = 380f;
        /// <summary>Innenabstand des Panels in Pixeln.</summary>
        public float padding = 12f;

        /// <summary>Spell-Icons pro Zeile.</summary>
        public int columns = 7;
        /// <summary>Kantenlaenge eines Spell-Slots in Pixeln.</summary>
        public float slotSize = 40f;
        /// <summary>Abstand zwischen zwei Spell-Slots in Pixeln.</summary>
        public float slotSpacing = 6f;

        /// <summary>Hoehe der Zeile unter einem Spell-Icon (Rang-Text bzw. "Learn"-Button).</summary>
        public float captionHeight = 16f;
        /// <summary>Abstand zwischen Spell-Icon und der Zeile darunter.</summary>
        public float captionSpacing = 2f;
        /// <summary>Schriftgroesse von Rang-Text, "Learn"- und "+"-Button.</summary>
        public float captionFontSize = 10f;
        /// <summary>Kantenlaenge des "+"-Buttons (Rang erhoehen) in der oberen rechten Ecke eines Spell-Icons.</summary>
        public float rankButtonSize = 14f;

        /// <summary>Schriftgroesse des Panel-Titels.</summary>
        public float titleFontSize = 18f;
        /// <summary>Schriftgroesse der Abschnitts-Ueberschriften und des Hinweises.</summary>
        public float sectionFontSize = 12f;

        /// <summary>Slot-Rahmen im Idle-Zustand (Textur-Key unter <c>Art</c>).</summary>
        public string slotIdleTexture = "interface/icons/gameicon40_idle";
        /// <summary>Slot-Rahmen beim Hover.</summary>
        public string slotHoverTexture = "interface/icons/gameicon40_hover";
        /// <summary>Slot-Rahmen beim Press.</summary>
        public string slotPressTexture = "interface/icons/gameicon40_press";
    }
}
