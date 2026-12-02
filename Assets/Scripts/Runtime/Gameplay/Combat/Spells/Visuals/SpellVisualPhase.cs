using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Visualisierungs-Daten fuer eine einzelne Phase eines Spell-Casts
    /// (Casting, Travel, Impact, Ground, Aura-Loop). 1:1 die Felder eines
    /// FLARE <c>spell_visual</c>-Kits — aufgeloest zur Laufzeit vom
    /// <see cref="SpellVisualResolver"/> in eine renderer-freundliche Form.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Eine Phase kann bis zu zwei Sprite-Layer haben (<c>spranim</c> +
    /// <c>spranim_2</c>) mit eigenen Offsets, Tints und Blend-Modi, dazu ein
    /// Richtungs-Sprite (<c>directional_spranim</c>) und ein Partikelsystem.
    /// Die Offsets bleiben roh (X in Pixeln, Y als Ausdruck); ihre Lage ergibt
    /// sich erst mit Animation und Einheiten-Hoehe ueber <see cref="SpellVisualLayout"/>.
    /// </para>
    /// <para>
    /// <b>Sound</b> wird beim Phase-Start einmal ausgeloest
    /// (<c>AudioSource.PlayClipAtPoint</c>).
    /// </para>
    /// <para>
    /// <b>Glow-Farben</b> spawnen jeweils ein <see cref="Light"/>-Child:
    /// <see cref="GroundGlowColor"/> ein <c>Point Light</c> am Visual-Anker
    /// (=&gt; faerbt den Boden), <see cref="UnitGlowColor"/> ein
    /// <c>Point Light</c> am betroffenen Unit-Transform. <c>alpha == 0</c>
    /// bei beiden Komponenten = kein Glow.
    /// </para>
    /// <para>
    /// <b>Particle System</b> wird ueber seinen Namen im
    /// <see cref="ParticleSystemCatalog"/> aufgeloest.
    /// </para>
    /// </remarks>
    public sealed class SpellVisualPhase
    {
        /// <summary>Primaerer Sprite-Layer (Animations-Name ohne <c>.sa</c>). Leer = kein Layer.</summary>
        public string PrimaryAnim = string.Empty;

        /// <summary>Sekundaerer Sprite-Layer (Animations-Name ohne <c>.sa</c>). Optional.</summary>
        public string SecondaryAnim = string.Empty;

        /// <summary>Richtungs-Sprite mit Platzhalter (<c>arrow_$d</c>). Optional.</summary>
        public string DirectionalAnim = string.Empty;

        /// <summary>X-Offset des primaeren Layers in Pixeln (<c>spranim_x</c>).</summary>
        public float PrimaryOffsetXPx;

        /// <summary>Y-Offset des primaeren Layers als Zahl oder Ausdruck (<c>spranim_y</c>).</summary>
        public string PrimaryOffsetY = string.Empty;

        /// <summary>X-Offset des sekundaeren Layers in Pixeln.</summary>
        public float SecondaryOffsetXPx;

        /// <summary>Y-Offset des sekundaeren Layers als Zahl oder Ausdruck.</summary>
        public string SecondaryOffsetY = string.Empty;

        /// <summary>X-Offset des Richtungs-Sprites in Pixeln.</summary>
        public float DirectionalOffsetXPx;

        /// <summary>Y-Offset des Richtungs-Sprites als Zahl oder Ausdruck.</summary>
        public string DirectionalOffsetY = string.Empty;

        /// <summary>X-Offset des Partikelsystems in Pixeln (<c>psystem_x</c>).</summary>
        public float ParticleOffsetXPx;

        /// <summary>Y-Offset des Partikelsystems als Zahl oder Ausdruck (<c>psystem_y</c>).</summary>
        public string ParticleOffsetY = string.Empty;

        /// <summary>Tint-Color des primaeren Layers. Default = <see cref="Color.white"/> (kein Tint).</summary>
        public Color PrimaryTint = Color.white;

        /// <summary>Tint-Color des sekundaeren Layers.</summary>
        public Color SecondaryTint = Color.white;

        /// <summary>Blend-Mode des primaeren Layers.</summary>
        public SpellVisualBlend PrimaryBlend = SpellVisualBlend.Default;

        /// <summary>Blend-Mode des sekundaeren Layers.</summary>
        public SpellVisualBlend SecondaryBlend = SpellVisualBlend.Default;

        /// <summary>True, wenn der sekundaere Layer ueber dem primaeren liegt.</summary>
        public bool SecondaryTopmost;

        /// <summary>Sound-Dateiname (inkl. Extension) fuer Phase-Start. Leer = stumm.</summary>
        public string SoundFile = string.Empty;

        /// <summary>Boden-Glow-Farbe. <c>alpha == 0</c> = kein Glow.</summary>
        public Color GroundGlowColor = new(0f, 0f, 0f, 0f);

        /// <summary>Unit-Glow-Farbe. <c>alpha == 0</c> = kein Glow.</summary>
        public Color UnitGlowColor = new(0f, 0f, 0f, 0f);

        /// <summary>Particle-System-Bezeichner (Dateiname, optional mit <c>.psi</c>). Leer = keines.</summary>
        public string ParticleSystemName = string.Empty;

        /// <summary>Massstab der Power-Sheets dieser Phase (<c>power_scale</c>); 0 = der gemeinsame Massstab.</summary>
        public float PowerScale;

        /// <summary>True, wenn die Sprite-Layer unter allen Einheiten liegen (<c>below_units</c>).</summary>
        public bool BelowUnits;

        /// <summary>True, wenn der primaere Sprite-Layer gesetzt ist.</summary>
        public bool HasPrimary => !string.IsNullOrEmpty(PrimaryAnim);

        /// <summary>True, wenn der sekundaere Sprite-Layer gesetzt ist.</summary>
        public bool HasSecondary => !string.IsNullOrEmpty(SecondaryAnim);

        /// <summary>True, wenn das Richtungs-Sprite gesetzt ist.</summary>
        public bool HasDirectional => !string.IsNullOrEmpty(DirectionalAnim);

        /// <summary>True, wenn die Phase mindestens einen Sprite-Layer hat.</summary>
        public bool HasSprite => HasPrimary || HasSecondary || HasDirectional;

        /// <summary>True, wenn die Phase etwas Sichtbares zeichnet (Sprite oder Partikel).</summary>
        public bool HasVisual => HasSprite || !string.IsNullOrEmpty(ParticleSystemName);

        /// <summary>True, wenn irgendetwas Visuelles/Auditives in der Phase passiert.</summary>
        public bool HasAny =>
            HasVisual
            || !string.IsNullOrEmpty(SoundFile)
            || GroundGlowColor.a > 0f
            || UnitGlowColor.a > 0f;

        /// <summary>Leere Phase-Singleton-Instanz (alle Felder Default). Wird vom Resolver fuer ungesetzte Phasen zurueckgegeben.</summary>
        public static readonly SpellVisualPhase Empty = new();
    }
}
