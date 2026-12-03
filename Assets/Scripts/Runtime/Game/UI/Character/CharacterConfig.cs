using System;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// JSON-Config fuer das Charakter-Fenster (Paper-Doll + Stats-Spalte).
    /// Geladen via <see cref="CharacterConfigLoader"/>; Werte sind reine
    /// Layout-/Asset-Defaults. Fehlende Keys uebernehmen die Defaults, unbekannte Keys werden ignoriert.
    /// </summary>
    [Serializable]
    public sealed class CharacterConfig
    {
        // ---------------------------------------------------------------------
        // Fenster (oben links verankert)
        // ---------------------------------------------------------------------

        /// <summary>Anker-Abstand zum linken Bildschirmrand.</summary>
        public int anchorLeft = 60;

        /// <summary>Anker-Abstand zum oberen Bildschirmrand.</summary>
        public int anchorTop = 130;

        /// <summary>Rahmen, Titelzeile, Farben und Slot-Optik des Fensters.</summary>
        public HudWindowStyle window = new();

        /// <summary>Abstand zwischen Paper-Doll und Stats-Spalte.</summary>
        public int columnSpacing = 18;

        // ---------------------------------------------------------------------
        // Paper-Doll (Slots um die Vorschau; Anordnung: PaperDollLayout)
        // ---------------------------------------------------------------------

        /// <summary>Kantenlaenge eines Equipment-Slots.</summary>
        public int slotSize = 48;

        /// <summary>Abstand zwischen zwei Slots einer Spalte bzw. der Waffenreihe.</summary>
        public int slotSpacing = 8;

        /// <summary>Abstand zwischen einer Slot-Spalte und der Vorschau.</summary>
        public int slotColumnGap = 10;

        /// <summary>Praefix fuer Item-Icon-Keys im TextureManager.</summary>
        public string itemIconKeyPrefix = "item_icons/";

        /// <summary>Breite des Rahmens in der Qualitaetsfarbe um einen belegten Slot (Pixel).</summary>
        public float qualityBorderWidth = 2f;

        /// <summary>Schriftgroesse des Charakternamens ueber der Vorschau.</summary>
        public int nameFontSize = 18;

        /// <summary>Schriftgroesse von Level/Titel, Erfahrung und Stat-Punkten.</summary>
        public int progressionFontSize = 14;

        // ---------------------------------------------------------------------
        // Stats-Spalte
        // ---------------------------------------------------------------------

        /// <summary>Breite der Stats-Spalte.</summary>
        public int statsWidth = 300;

        /// <summary>Schriftgroesse fuer Stats-Namen und -Werte.</summary>
        public int statsFontSize = 14;

        /// <summary>Breite der rechtsbuendigen Wert-Spalte.</summary>
        public int statsValueWidth = 96;

        /// <summary>Abstand zwischen den Bloecken der Stats-Spalte (Leben/Mana, Attribute, Kampfwerte).</summary>
        public int statsBlockSpacing = 12;

        /// <summary>Kantenlaenge des "+"-Buttons einer Attribut-Zeile.</summary>
        public int statButtonSize = 16;

        // ---------------------------------------------------------------------
        // Character Preview (Render-to-Texture)
        // ---------------------------------------------------------------------

        /// <summary>True ⇒ Live-Preview des Spielers im Fenster rendern.</summary>
        public bool previewEnabled = true;

        /// <summary>Breite des Preview-Rechtecks (UI px); die Hoehe folgt den Slot-Spalten.</summary>
        public int previewWidth = 200;

        /// <summary>Hoehe der RenderTexture in Texel; die Breite folgt dem Seitenverhaeltnis des Preview-Rechtecks.</summary>
        public int previewTextureSize = 384;

        /// <summary>
        /// Orthografische Halbhoehe der Preview-Kamera in World-Units. Bestimmt
        /// wie stark der Spieler herangezoomt wird (kleiner = naeher).
        /// </summary>
        public float previewOrthoSize = 0.55f;

        /// <summary>Offset der Preview-Kamera relativ zur Spielerposition (Local-XYZ).</summary>
        public float previewCameraOffsetX = 0f;
        public float previewCameraOffsetY = 0.35f;
        public float previewCameraOffsetZ = -3.2f;

        /// <summary>Pitch-Winkel der Preview-Kamera in Grad (0 = senkrecht auf die XY-Ebene).</summary>
        public float previewCameraPitchDeg = 0f;

        /// <summary>Hintergrundfarbe der Preview (RGBA 0..1), sichtbar wo die Kamera nichts trifft.</summary>
        public float previewBackgroundR = 0.05f;
        public float previewBackgroundG = 0.05f;
        public float previewBackgroundB = 0.07f;
        public float previewBackgroundA = 1f;
    }
}
