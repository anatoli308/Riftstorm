using System;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Datengetriebene HUD-Konfiguration fuer Player- und Target-Frame.
    /// Quelle: <c>StreamingAssets/interface/hud_config.json</c>. Die Felder
    /// tragen sinnvolle Defaults — fehlt das JSON oder einzelne Keys, gelten
    /// diese Defaults. Es gibt keinen zweiten Default-Pfad mehr in den
    /// MonoBehaviour-Komponenten; <c>HudConfig</c> ist die alleinige
    /// Quelle der Wahrheit fuer Layout, Schrift und Texturen.
    /// </summary>
    [Serializable]
    public sealed class HudConfig
    {
        // ---------------------------------------------------------------------
        // Layout (geteilt zwischen Player- und Target-Frame; symmetrisch)
        // ---------------------------------------------------------------------

        /// <summary>Gesamtbreite des Frame-Sprites in Pixeln.</summary>
        public float frameWidth = 360f;
        /// <summary>Gesamthoehe des Frame-Sprites in Pixeln.</summary>
        public float frameHeight = 96f;
        /// <summary>Durchmesser des runden Portraits.</summary>
        public float portraitSize = 84f;
        /// <summary>Abstand des Portraits vom linken/rechten Frame-Rand.</summary>
        public float portraitInset = 6f;
        /// <summary>Abstand des Portraits vom oberen Frame-Rand.</summary>
        public float portraitTop = 6f;
        /// <summary>Durchmesser der Level-Badge.</summary>
        public float levelBadgeSize = 28f;
        /// <summary>Horizontaler Versatz der Level-Badge vom Portrait-Rand, als Anteil der Badge-Groesse (0.15 = 15% nach aussen).</summary>
        public float levelBadgeOffsetXRatio = 0.15f;
        /// <summary>Vertikaler Versatz der Level-Badge ueber die Portrait-Unterkante hinaus, als Anteil der Badge-Groesse (0.5 = halb ueberlappt).</summary>
        public float levelBadgeOffsetYRatio = 0.5f;
        /// <summary>Inset der HP-Bar zum portraitseitigen Frame-Rand.</summary>
        public float hpBarInset = 92f;
        /// <summary>Breite der HP-Bar.</summary>
        public float hpBarWidth = 256f;
        /// <summary>Inset der Mana-Bar zum portraitseitigen Frame-Rand.</summary>
        public float manaBarInset = 100f;
        /// <summary>Breite der Mana-Bar.</summary>
        public float manaBarWidth = 240f;
        /// <summary>Hoehe der HP-Bar.</summary>
        public float hpBarHeight = 20f;
        /// <summary>Hoehe der Mana-Bar.</summary>
        public float manaBarHeight = 16f;
        /// <summary>Oberer Beginn der HP-Bar.</summary>
        public float hpTop = 38f;
        /// <summary>Oberer Beginn der Mana-Bar.</summary>
        public float manaTop = 62f;
        /// <summary>Oberer Beginn des Name-Labels (absolute Y). Darf negativ sein (Label oberhalb des Frames).</summary>
        public float nameTop = 18f;
        /// <summary>Schriftgroesse des Name-Labels in Pixeln.</summary>
        public float nameFontSize = 13f;
        /// <summary>Oberer Beginn der Zeile mit dem Rang-Titel im Player-Frame (unter der Mana-Bar).</summary>
        public float playerClassTop = 80f;
        /// <summary>Schriftgroesse der Zeile mit dem Rang-Titel im Player-Frame.</summary>
        public float playerClassFontSize = 12f;

        // ---------------------------------------------------------------------
        // Anchor (Screen-Position der Frames)
        // ---------------------------------------------------------------------

        /// <summary>Y-Position beider Frames vom oberen Bildschirmrand.</summary>
        public float anchorTop = 16f;
        /// <summary>X-Position des Player-Frames (vom linken Bildschirmrand).</summary>
        public float playerAnchorLeft = 16f;
        /// <summary>X-Position des Target-Frames (vom linken Bildschirmrand).</summary>
        public float targetAnchorLeft = 388f;

        // ---------------------------------------------------------------------
        // Texturen (Pfade relativ zu Application.streamingAssetsPath)
        // ---------------------------------------------------------------------

        public string frameTexture = "interface/unit_frame";
        public string frameTextureReverse = "interface/unit_frame_reverse";
        /// <summary>Optionaler Boss-Rahmen fuer das Target-Frame (NPC mit <c>bool_boss</c>). Leer ⇒ Default-Rahmen.</summary>
        public string frameTextureBoss = "interface/unit_frame_boss";
        /// <summary>Optionaler Elite-Rahmen fuer das Target-Frame (NPC mit <c>bool_elite</c>). Leer ⇒ Default-Rahmen.</summary>
        public string frameTextureElite = "interface/unit_frame_elite";
        public string hpFillTexture = "interface/unit_frame_hp";
        public string hpFillTextureReverse = "interface/unit_frame_hp_reverse";
        public string manaFillTexture = "interface/unit_frame_mp";
        public string manaFillTextureReverse = "interface/unit_frame_mp_reverse";
        public string levelBadgeTexture = "interface/unit_frame_level_bg";
        /// <summary>Optionale Rarity-Ring-Textur (z. B. <c>interface/unit_frame_bronze</c>). Wird beim Target-Frame ausschliesslich um den Portrait-Kreis gelegt (skalierter Overlay). Player-Frame ignoriert dieses Feld.</summary>
        public string targetBorderTexture = "interface/unit_frame_bronze";
        /// <summary>Skalierungsfaktor des Target-Border-Rings relativ zum Portrait-Durchmesser (1.35 = Ring ist 35% groesser).</summary>
        public float targetBorderScale = 1.35f;
        /// <summary>Vertikaler Pixel-Offset des Target-Border-Rings (positiv = nach unten).</summary>
        public float targetBorderYOffset = 6f;

        // ---------------------------------------------------------------------
        // Cursor (Hardware-Cursor, getauscht je nach Hover-Zustand)
        // ---------------------------------------------------------------------

        /// <summary>Default-Cursor-Textur (wenn kein Gegner unter der Maus).</summary>
        public string defaultCursorTexture = "interface/cursor";
        /// <summary>Attack-Cursor-Textur (wird gesetzt, sobald ein anderer Spieler / eine andere Einheit gehovert wird).</summary>
        public string attackCursorTexture = "interface/cursor_attack";
        /// <summary>Interact-Cursor-Textur (Haendler oder Loot unter der Maus).</summary>
        public string interactCursorTexture = "interface/cursor_interact";
        /// <summary>Cursor-Hotspot X in Pixeln (relativ zur Cursor-Textur, 0 = links).</summary>
        public float cursorHotspotX = 0f;
        /// <summary>Cursor-Hotspot Y in Pixeln (relativ zur Cursor-Textur, 0 = oben).</summary>
        public float cursorHotspotY = 0f;
        /// <summary>Skalierungsfaktor der Cursor-Textur (1 = Originalgroesse, 0.5 = halbe Groesse). Hotspot wird automatisch mitskaliert.</summary>
        public float cursorScale = 0.5f;

        // ---------------------------------------------------------------------
        // Selection-Indicator (Boden-Decal um die gelockte Einheit)
        // ---------------------------------------------------------------------

        /// <summary>Textur fuer den Selection-Indicator am Boden (League-of-Legends-Style Ring). Wird ueber dem alten LineRenderer-Kreis im <c>HitboxIndicator</c> als flaches Quad gerendert. Leerer String oder fehlende Textur \u2192 Fallback auf den Vektor-Ring.</summary>
        public string selectionIndicatorTexture = "interface/unit_selected";
        /// <summary>Skalierungsfaktor des Selection-Indicator-Quads relativ zum Durchmesser (2 * HitRadius). 1 = exakt am Hitradius, 1.2 = 20% groesser.</summary>
        public float selectionIndicatorScale = 1f;

        // ---------------------------------------------------------------------
        // Action Bar (unten + rechte vertikale Bars)
        // ---------------------------------------------------------------------

        /// <summary>Hintergrund-Textur der Action-Bar (horizontal gezeichnete Holz-/Stein-Platte mit 12 eingebrannten Slot-Wells). Leer \u2192 Fallback auf prozedurale Slot-Tiles.</summary>
        public string actionBarBaseTexture = "interface/actionbar_base";
        /// <summary>Fuelltextur der XP-Bar unter der Action-Bar (horizontaler Streifen).</summary>
        public string actionBarXpFillTexture = "interface/xp_bar";
        /// <summary>Breite der unteren Action-Bar in Pixeln. Sollte dem Seitenverhaeltnis der <see cref="actionBarBaseTexture"/> entsprechen.</summary>
        public float actionBarBottomWidth = 720f;
        /// <summary>Hoehe der unteren Action-Bar in Pixeln.</summary>
        public float actionBarBottomHeight = 80f;
        /// <summary>Kantenlaenge eines Slot-Quadrats in der unteren Action-Bar.</summary>
        public float actionBarBottomSlotSize = 44f;
        /// <summary>Horizontaler Innen-Inset der Slot-Reihe zur Action-Bar-Basis (links + rechts). Entfernt die ausgefranste Pinsel-Kante aus dem Slot-Bereich.</summary>
        public float actionBarBottomSlotInsetX = 36f;
        /// <summary>Fester Pixel-Abstand zwischen zwei Slots in der unteren Action-Bar. Wird statt <c>justify-content: space-between</c> verwendet, damit der Abstand unabhaengig von Bar-Breite und Slot-Anzahl gleich bleibt.</summary>
        public float actionBarBottomSlotGap = 7f;
        /// <summary>Horizontaler Feinjustage-Offset der gesamten Slot-Reihe (positiv → nach rechts). Wird zur zentrierten Position addiert, um leichte Asymmetrien in der eingebrannten Action-Bar-Basis-Textur auszugleichen.</summary>
        public float actionBarBottomSlotsRowOffsetX = 0f;
        /// <summary>Pro-Slot-Korrektur in Pixeln (X), wird zur berechneten Position des jeweiligen Slots addiert. Index 0 = erster Slot. Werte sind <b>kumulativ wirksam</b>, weil jeder Slot seine eigene Korrektur erhaelt: setzt man z.B. <c>[0, 0, 2, 4, 6, ...]</c>, schiebt jeder Folge-Slot um weitere 2px nach rechts. Nuetzlich wenn die eingebrannten Wells der Basis-Textur nicht exakt aequidistant sind. Index 11 gehoert dem Slot am linken Ende (eine Slot-Breite vor Slot 0). Array darf kuerzer als 12 sein; fehlende Eintraege = 0.</summary>
        public float[] actionBarBottomSlotOffsetsX = System.Array.Empty<float>();
        /// <summary>Vertikaler Offset der Slot-Reihe zum oberen Rand der Action-Bar-Basis.</summary>
        public float actionBarBottomSlotInsetY = 12f;
        /// <summary>Hoehe der XP-Bar unter der Action-Bar.</summary>
        public float actionBarBottomXpHeight = 12f;
        /// <summary>Vertikaler Spalt zwischen Action-Bar-Unterkante und XP-Bar-Oberkante (negativ \u2192 XP-Bar ueberlappt die Basis). \u00DCberholt von <see cref="actionBarBottomXpInsetBottom"/> seit XP-Bar Overlay innerhalb der Basis ist; bleibt fuer Rueckwaertskompatibilitaet erhalten.</summary>
        public float actionBarBottomXpGap = -2f;
        /// <summary>Pixel-Abstand der XP-Bar-Unterkante zur Unterkante der Action-Bar-Basis (Overlay-Position INNERHALB der Basis-Textur).</summary>
        public float actionBarBottomXpInsetBottom = 6f;
        /// <summary>Horizontaler Innen-Inset der XP-Bar zur Action-Bar-Basis (links + rechts). Begrenzt den XP-Streifen auf den gemalten Innenbereich, damit er nicht ueber die ausgefranste Pinsel-Kante hinauslaeuft.</summary>
        public float actionBarBottomXpInsetX = 90f;
        /// <summary>Pixel-Abstand der unteren Action-Bar zum unteren Bildschirmrand.</summary>
        public float actionBarBottomMargin = 16f;
        /// <summary>Abstand zwischen XP-Bar und dem Hinweis auf unverteilte Punkte rechts daneben.</summary>
        public float experienceHintGap = 6f;
        /// <summary>Schriftgroesse des Hinweises auf unverteilte Punkte neben der XP-Bar.</summary>
        public float experienceHintFontSize = 11f;
        /// <summary>Breite einer rechten vertikalen Bar (kurze Achse \u2014 nach 90deg-Rotation der Basis-Textur).</summary>
        public float actionBarRightWidth = 64f;
        /// <summary>Hoehe einer rechten vertikalen Bar (lange Achse).</summary>
        public float actionBarRightHeight = 560f;
        /// <summary>Kantenlaenge eines Slot-Quadrats in der rechten Action-Bar.</summary>
        public float actionBarRightSlotSize = 40f;
        /// <summary>Pixel-Abstand der ersten rechten Action-Bar zum rechten Bildschirmrand.</summary>
        public float actionBarRightMargin = 16f;
        /// <summary>Horizontaler Spalt zwischen erster und zweiter rechter Action-Bar.</summary>
        public float actionBarRightSpacing = 8f;
        /// <summary>Anzahl der rechten vertikalen Action-Bars (1 oder 2).</summary>
        public int actionBarRightCount = 1;
        /// <summary>Rotationswinkel der Basis-Textur fuer rechte vertikale Action-Bars in Grad. -90 = oberes Textur-Ende zeigt nach unten, +90 = oberes Textur-Ende zeigt nach oben.</summary>
        public float actionBarRightRotationDegrees = -90f;
        /// <summary>Fester Pixel-Abstand zwischen zwei Slots in einer rechten vertikalen Action-Bar (Analog zu <see cref="actionBarBottomSlotGap"/>).</summary>
        public float actionBarRightSlotGap = 7f;
        /// <summary>Vertikaler Feinjustage-Offset der gesamten Slot-Spalte (positiv \u2192 nach unten). Wird zur zentrierten Position addiert.</summary>
        public float actionBarRightSlotsColOffsetY = 0f;
        /// <summary>Pro-Slot-Korrektur in Pixeln (Y) fuer die rechte Action-Bar, wird zur berechneten Position des jeweiligen Slots addiert. Index 0 = oberster Slot. Werte sind absolut (bereits kumuliert), Array darf kuerzer als 12 sein.</summary>
        public float[] actionBarRightSlotOffsetsY = System.Array.Empty<float>();
        /// <summary>Schriftgroesse der Item-Anzahl unten rechts in einem Action-Bar-Slot.</summary>
        public float actionSlotCountFontSize = 11f;
        /// <summary>Sekunden zwischen zwei Auswertungen von Slot-Zustand (Mana, Ziel, Reichweite), Item-Anzahl und Hervorhebung.</summary>
        public float actionSlotStateInterval = 0.2f;
        /// <summary>Breite des Sperr-Buttons der Action-Bars.</summary>
        public float actionBarLockButtonWidth = 18f;
        /// <summary>Hoehe des Sperr-Buttons der Action-Bars.</summary>
        public float actionBarLockButtonHeight = 18f;
        /// <summary>Abstand des Sperr-Buttons rechts neben dem Maus-Slot der unteren Bar.</summary>
        public float actionBarLockButtonGap = 18f;
        /// <summary>Schriftgroesse des Sperr-Buttons.</summary>
        public float actionBarLockButtonFontSize = 11f;

        /// <summary>Slot-Icon-Cell im Idle-Zustand (gemalter 40px Rahmen fuer leere Slots). Leer \u2192 kein Icon-Cell-Overlay.</summary>
        public string actionSlotIconIdleTexture = "interface/icons/gameicon40_idle";
        /// <summary>Slot-Icon-Cell beim Hover (Maus ueber dem Slot).</summary>
        public string actionSlotIconHoverTexture = "interface/icons/gameicon40_hover";
        /// <summary>Slot-Icon-Cell beim Press (Maus-Down auf dem Slot).</summary>
        public string actionSlotIconPressTexture = "interface/icons/gameicon40_press";

        // ---- CastBar (Owner-HUD) ------------------------------------------------

        /// <summary>Breite der CastBar in Pixeln (Container-Hoehe = Hintergrund + Fill).</summary>
        public float castBarWidth = 280f;
        /// <summary>Hoehe der CastBar in Pixeln.</summary>
        public float castBarHeight = 22f;
        /// <summary>Pixel-Abstand der CastBar zum unteren Bildschirmrand (ueber der Action-Bar).</summary>
        public float castBarBottomMargin = 110f;
        /// <summary>Streaming-Pfad der Hintergrund-Textur (leerer Rahmen). Leer → kein Hintergrund.</summary>
        public string castBarBackgroundTexture = "interface/castbar";
        /// <summary>Streaming-Pfad der Fill-Textur (progressiv von links nach rechts).</summary>
        public string castBarFillTexture = "interface/castbar_fill";
        /// <summary>Font-Size des Spell-Namens (Label, mittig auf der CastBar).</summary>
        public float castBarNameFontSize = 13f;
        /// <summary>Font-Size des Prozent-Labels (rechts auf der CastBar).</summary>
        public float castBarPercentFontSize = 12f;

        // ---- Level-Up-Banner (Owner-HUD) ----------------------------------------

        /// <summary>Abstand des Level-Up-Banners vom oberen Bildschirmrand.</summary>
        public float levelUpBannerTop = 240f;
        /// <summary>Schriftgroesse des Level-Up-Banners.</summary>
        public float levelUpBannerFontSize = 40f;
        /// <summary>Sekunden, die der Level-Up-Banner voll sichtbar bleibt.</summary>
        public float levelUpBannerVisibleSeconds = 3f;
        /// <summary>Sekunden, ueber die der Level-Up-Banner ausblendet.</summary>
        public float levelUpBannerFadeSeconds = 1f;

        // ---- PvP (Panel, Portrait-Menue, Totenkopf an den Unit-Frames) -----------

        /// <summary>Abstand des PvP-Panels vom linken Bildschirmrand.</summary>
        public float pvpPanelLeft = 420f;
        /// <summary>Abstand des PvP-Panels vom oberen Bildschirmrand.</summary>
        public float pvpPanelTop = 130f;
        /// <summary>Breite des PvP-Panels.</summary>
        public float pvpPanelWidth = 400f;
        /// <summary>Innenabstand des PvP-Panels.</summary>
        public float pvpPanelPadding = 14f;
        /// <summary>Schriftgroesse des Panel-Titels.</summary>
        public float pvpPanelTitleFontSize = 20f;
        /// <summary>Schriftgroesse der Zeilen des PvP-Panels und des Portrait-Menues.</summary>
        public float pvpPanelFontSize = 13f;
        /// <summary>Breite der Schalter-Buttons des PvP-Panels.</summary>
        public float pvpSwitchWidth = 64f;
        /// <summary>Hoehe einer Schalter-Zeile des PvP-Panels und einer Zeile des Portrait-Menues.</summary>
        public float pvpRowHeight = 26f;
        /// <summary>Hoehe der Liste "Players nearby".</summary>
        public float pvpNearbyListHeight = 140f;
        /// <summary>Breite des Portrait-Menues am Spieler-Frame.</summary>
        public float pvpMenuWidth = 210f;
        /// <summary>Kantenlaenge des Totenkopfs neben dem Namen im Spieler- und Ziel-Frame.</summary>
        public float pvpFrameSkullSize = 18f;
        /// <summary>Abstand zwischen Totenkopf und Namen im Spieler- und Ziel-Frame.</summary>
        public float pvpFrameSkullGap = 4f;
    }
}
