using Newtonsoft.Json;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Kit-Definition aus <c>StreamingAssets/spells/_visual_kits.json</c>.
    /// 1:1 Mirror der Source-Tabelle <c>spell_visual</c>: bis zu zwei
    /// Sprite-Layer (primaer + sekundaer) mit eigenen Offsets, Faerbungen
    /// und Blend-Modi, optional ein Partikel-System, ein Sound sowie
    /// Boden-/Unit-Glow.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Spranim</b>: Dateiname inklusive <c>.sa</c>-Endung
    /// (z. B. <c>"magic_008d.sa"</c>) oder ein FLARE-Power-Sheet als
    /// <c>"power:&lt;sheet&gt;"</c> (<see cref="SpellAnimationNames.PowerSheetPrefix"/>); dasselbe gilt fuer
    /// <c>spranim_2</c> und <c>directional_spranim</c>. Riftstorms
    /// <see cref="SpellAnimationCatalog"/> indexiert die portierten Animationen
    /// ohne Endung; deshalb in den Resolver-Helpern <see cref="PrimaryAnimationName"/>
    /// bzw. <see cref="SecondaryAnimationName"/> verwenden.
    /// </para>
    /// <para>
    /// <b>Y-Offsets</b>: <c>spranim_y</c> / <c>spranim_y_2</c> / <c>psystem_y</c> sind
    /// Pixel-Zahlen oder Ausdruecke wie <c>"-height/2+16"</c> und daher als String
    /// gehalten; ausgewertet werden sie von <see cref="SpellOffsetExpression"/>.
    /// </para>
    /// <para>
    /// <b>Glow-Farben</b>: 32-Bit ARGB im DB-Original; hier <see cref="long"/>,
    /// weil der DB-Export unsigned ist und sonst im int-Bereich ueberlaeuft.
    /// </para>
    /// </remarks>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SpellVisualKitDefinition
    {
        /// <summary>Primaerschluessel (= Kit-ID; auf diesen verweisen die <see cref="SpellVisualKitMapping"/>-Felder).</summary>
        [JsonProperty("id")] public int Id { get; set; }

        // ---- Primaerer Sprite-Layer ------------------------------------

        /// <summary>Sprite-Animation des primaeren Layers (Dateiname mit <c>.sa</c>).</summary>
        [JsonProperty("spranim")] public string Spranim { get; set; }

        /// <summary>X-Offset des primaeren Layers in Pixeln (Source-Koordinaten).</summary>
        [JsonProperty("spranim_x")] public int SpranimX { get; set; }

        /// <summary>Y-Offset des primaeren Layers; String, weil Ausdruecke wie <c>"-height/2"</c> erlaubt sind.</summary>
        [JsonProperty("spranim_y")] public string SpranimY { get; set; }

        /// <summary>Tint-Color (Source-Index) des primaeren Layers. <c>-1</c> = unveraendert.</summary>
        [JsonProperty("sprcolor")] public long Sprcolor { get; set; } = -1;

        /// <summary>Blend-Mode des primaeren Layers (Source-Index). <c>-1</c> = Default/Alpha.</summary>
        [JsonProperty("spranim_blend")] public int SpranimBlend { get; set; } = -1;

        // ---- Sekundaerer Sprite-Layer (optional) -----------------------

        /// <summary>Sprite-Animation des sekundaeren Layers (Aura-Glow, Cast-Glyph, ...).</summary>
        [JsonProperty("spranim_2")] public string Spranim2 { get; set; }

        /// <summary>X-Offset des sekundaeren Layers in Pixeln.</summary>
        [JsonProperty("spranim_x_2")] public int Spranim2X { get; set; }

        /// <summary>Y-Offset des sekundaeren Layers (String, vgl. <see cref="SpranimY"/>).</summary>
        [JsonProperty("spranim_y_2")] public string Spranim2Y { get; set; }

        /// <summary>Tint-Color des sekundaeren Layers. <c>-1</c> = unveraendert.</summary>
        [JsonProperty("sprcolor_2")] public long Sprcolor2 { get; set; } = -1;

        /// <summary>Blend-Mode des sekundaeren Layers. <c>-1</c> = Default.</summary>
        [JsonProperty("spranim2_blend")] public int Spranim2Blend { get; set; } = -1;

        /// <summary>0/1: ob der sekundaere Layer ueber dem primaeren liegt.</summary>
        [JsonProperty("spranim2_topmost")] public int Spranim2TopmostInt { get; set; }

        // ---- Richtungs-Sprite (optional) -------------------------------

        /// <summary>Sprite-Animation mit Richtungs-Platzhalter (<c>"arrow_$d.sa"</c>), gewaehlt nach Flugrichtung.</summary>
        [JsonProperty("directional_spranim")] public string DirectionalSpranim { get; set; }

        /// <summary>X-Offset des Richtungs-Sprites in Pixeln.</summary>
        [JsonProperty("directional_spranim_x")] public int DirectionalSpranimX { get; set; }

        /// <summary>Y-Offset des Richtungs-Sprites (String, vgl. <see cref="SpranimY"/>).</summary>
        [JsonProperty("directional_spranim_y")] public string DirectionalSpranimY { get; set; }

        // ---- Partikel / Sound / Glow ----------------------------------

        /// <summary>Optionaler Partikel-System-Bezeichner (Dateiname mit <c>.psi</c>).</summary>
        [JsonProperty("psystem")] public string Psystem { get; set; }

        /// <summary>X-Offset des Partikelsystems in Pixeln.</summary>
        [JsonProperty("psystem_x")] public int PsystemX { get; set; }

        /// <summary>Y-Offset des Partikelsystems (String, vgl. <see cref="SpranimY"/>).</summary>
        [JsonProperty("psystem_y")] public string PsystemY { get; set; }

        /// <summary>Sound-Dateiname (relativ zum Sound-Verzeichnis), der beim Trigger des Kits gespielt wird.</summary>
        [JsonProperty("sound")] public string Sound { get; set; }

        /// <summary>Boden-Glow-Farbe (ARGB als unsigned). <c>0</c> = kein Glow.</summary>
        [JsonProperty("ground_glow_color")] public long GroundGlowColor { get; set; }

        /// <summary>Unit-Glow-Farbe (ARGB als unsigned). <c>0</c> = kein Glow.</summary>
        [JsonProperty("unit_glow_color")] public long UnitGlowColor { get; set; }

        // ---- Riftstorm-Zusaetze (nicht in der Source-Tabelle) ----------

        /// <summary>Massstab der Power-Sheets dieses Kits; <c>0</c> = der gemeinsame Massstab aus <c>powers/_settings.json</c>.</summary>
        [JsonProperty("power_scale")] public float PowerScale { get; set; }

        /// <summary>0/1: die Sprite-Layer des Kits liegen unter allen Einheiten auf dem Boden, egal in welcher Phase.</summary>
        [JsonProperty("below_units")] public int BelowUnitsInt { get; set; }

        // ---- Helper ----------------------------------------------------

        /// <summary>True, wenn der sekundaere Layer ueber dem primaeren liegt.</summary>
        public bool Spranim2Topmost => Spranim2TopmostInt != 0;

        /// <summary>True, wenn der primaere Layer gesetzt ist.</summary>
        public bool HasPrimary => !string.IsNullOrEmpty(Spranim);

        /// <summary>True, wenn der sekundaere Layer gesetzt ist.</summary>
        public bool HasSecondary => !string.IsNullOrEmpty(Spranim2);

        /// <summary>Primaerer Animations-Name ohne <c>.sa</c>-Endung (zum Lookup im <see cref="SpellAnimationCatalog"/>).</summary>
        public string PrimaryAnimationName => SpellAnimationNames.Normalize(Spranim);

        /// <summary>Sekundaerer Animations-Name ohne <c>.sa</c>-Endung.</summary>
        public string SecondaryAnimationName => SpellAnimationNames.Normalize(Spranim2);

        /// <summary>Name des Richtungs-Sprites ohne <c>.sa</c>-Endung, mit Platzhalter.</summary>
        public string DirectionalAnimationName => SpellAnimationNames.Normalize(DirectionalSpranim);
    }
}
