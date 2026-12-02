using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Baut zur Laufzeit eine <see cref="SpellVisualDefinition"/> aus dem
    /// Source-Tabellenpaar <see cref="SpellVisualKitMappingCatalog"/> +
    /// <see cref="SpellVisualKitDefinitionCatalog"/> zusammen. Brueckt damit
    /// das Source-Schema (per-Entry Kit-IDs &#8594; per-ID Kit-Defs) auf den
    /// renderer-freundlichen <see cref="SpellVisualPhase"/>-Plan.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Phasen-Mapping (Source &#8594; <see cref="SpellVisualDefinition"/>):
    /// <list type="bullet">
    ///   <item><c>casting_kit</c>     &#8594; <see cref="SpellVisualDefinition.Casting"/></item>
    ///   <item><c>traveling_kit</c>   &#8594; <see cref="SpellVisualDefinition.Travel"/></item>
    ///   <item><c>impact_kit</c>      &#8594; <see cref="SpellVisualDefinition.Impact"/></item>
    ///   <item><c>go_kit</c>          &#8594; <see cref="SpellVisualDefinition.Ground"/> (Boden-Anim an Cast-Destination)</item>
    ///   <item><c>aura_kit_ontop</c> / <c>aura_kit_below</c> &#8594; <see cref="TryResolveAura"/> (an der Einheit, die die Aura traegt)</item>
    /// </list>
    /// </para>
    /// <para>
    /// Pro Kit werden saemtliche Felder uebertragen: beide Sprite-Layer und das
    /// Richtungs-Sprite inkl. Offset/Tint/Blend, Sound, Glow-Farben und
    /// Particle-System mit Offset.
    /// </para>
    /// <para>
    /// <b>Travel-Speed</b>: Im Source-Schema nicht enthalten &#8212; konstanter
    /// Default (<see cref="DefaultTravelSpeed"/>). Per-Spell-Override kommt
    /// spaeter ueber das Spell-Template oder eine Travel-Speed-Tabelle.
    /// </para>
    /// </remarks>
    public static class SpellVisualResolver
    {
        /// <summary>Default-Travel-Speed in Units/Sekunde (Riftstorm-Konvention).</summary>
        public const float DefaultTravelSpeed = 20f;

        private const int k_SourceBlendAdd = 2;
        private const int k_SourceBlendScreen = 3;

        /// <summary>
        /// Resolves den Visual-Plan fuer <paramref name="spellEntry"/>. Liefert
        /// <c>null</c>, wenn weder Mapping noch Kit-Lookup ein nutzbares Visual
        /// ergeben.
        /// </summary>
        public static SpellVisualDefinition Resolve(
            int spellEntry,
            SpellVisualKitMappingCatalog mappings,
            SpellVisualKitDefinitionCatalog defs)
        {
            if (mappings == null || defs == null) { return null; }
            if (!mappings.TryGet(spellEntry, out SpellVisualKitMapping m) || m == null) { return null; }
            if (!m.HasAny) { return null; }

            SpellVisualDefinition def = new()
            {
                SpellId = spellEntry.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Casting = ResolvePhase(m.CastingKit, defs),
                Travel = ResolvePhase(m.TravelingKit, defs),
                Impact = ResolvePhase(m.ImpactKit, defs),
                Ground = ResolvePhase(m.GoKit, defs),
                TravelSpeed = DefaultTravelSpeed,
            };
            return def.HasAny ? def : null;
        }

        /// <summary>
        /// Resolves die beiden Aura-Kits von <paramref name="spellEntry"/>. Sie werden
        /// an der Einheit gezeigt, die die Aura traegt: <paramref name="onTop"/> ueber,
        /// <paramref name="below"/> unter ihrem Sprite. Liefert <c>false</c>, wenn der
        /// Spell kein Aura-Kit mit Inhalt hat.
        /// </summary>
        public static bool TryResolveAura(
            int spellEntry,
            SpellVisualKitMappingCatalog mappings,
            SpellVisualKitDefinitionCatalog defs,
            out SpellVisualPhase onTop,
            out SpellVisualPhase below)
        {
            onTop = SpellVisualPhase.Empty;
            below = SpellVisualPhase.Empty;
            if (mappings == null || defs == null) { return false; }
            if (!mappings.TryGet(spellEntry, out SpellVisualKitMapping m) || m == null) { return false; }

            onTop = ResolvePhase(m.AuraKitOntop, defs);
            below = ResolvePhase(m.AuraKitBelow, defs);
            return onTop.HasAny || below.HasAny;
        }

        /// <summary>
        /// Sucht die rohe Kit-Definition der Casting-Phase von <paramref name="spellEntry"/>
        /// (Partikelsystem und Sound des Casters bei Cast-Start).
        /// </summary>
        public static bool TryGetCastingKit(
            int spellEntry,
            SpellVisualKitMappingCatalog mappings,
            SpellVisualKitDefinitionCatalog defs,
            out SpellVisualKitDefinition kit)
        {
            kit = null;
            if (mappings == null || defs == null) { return false; }
            if (!mappings.TryGet(spellEntry, out SpellVisualKitMapping m) || m == null || m.CastingKit == 0) { return false; }
            return defs.TryGet(m.CastingKit, out kit) && kit != null;
        }

        /// <summary>
        /// Baut eine <see cref="SpellVisualPhase"/> aus einer Kit-ID. Liefert
        /// <see cref="SpellVisualPhase.Empty"/>, wenn <paramref name="kitId"/>
        /// = 0 oder kein Eintrag im Catalog steht.
        /// </summary>
        public static SpellVisualPhase ResolvePhase(int kitId, SpellVisualKitDefinitionCatalog defs)
        {
            if (kitId == 0) { return SpellVisualPhase.Empty; }
            if (!defs.TryGet(kitId, out SpellVisualKitDefinition d) || d == null) { return SpellVisualPhase.Empty; }

            return new SpellVisualPhase
            {
                PrimaryAnim = d.PrimaryAnimationName,
                SecondaryAnim = d.SecondaryAnimationName,
                DirectionalAnim = d.DirectionalAnimationName,
                PrimaryOffsetXPx = d.SpranimX,
                PrimaryOffsetY = d.SpranimY ?? string.Empty,
                SecondaryOffsetXPx = d.Spranim2X,
                SecondaryOffsetY = d.Spranim2Y ?? string.Empty,
                DirectionalOffsetXPx = d.DirectionalSpranimX,
                DirectionalOffsetY = d.DirectionalSpranimY ?? string.Empty,
                ParticleOffsetXPx = d.PsystemX,
                ParticleOffsetY = d.PsystemY ?? string.Empty,
                PrimaryTint = DecodeTint(d.Sprcolor),
                SecondaryTint = DecodeTint(d.Sprcolor2),
                PrimaryBlend = DecodeBlend(d.SpranimBlend),
                SecondaryBlend = DecodeBlend(d.Spranim2Blend),
                SecondaryTopmost = d.Spranim2Topmost,
                SoundFile = d.Sound ?? string.Empty,
                GroundGlowColor = DecodeGlow(d.GroundGlowColor),
                UnitGlowColor = DecodeGlow(d.UnitGlowColor),
                ParticleSystemName = SpellAnimationNames.Normalize(d.Psystem),
                PowerScale = d.PowerScale,
                BelowUnits = d.BelowUnitsInt != 0,
            };
        }

        // ---- Helpers ---------------------------------------------------

        /// <summary>
        /// Decodiert eine Source-Tint-Farbe (32-Bit ARGB als unsigned). Werte
        /// <c>&lt;= 0</c> &#8594; weiss (kein Tint).
        /// </summary>
        private static Color DecodeTint(long argb)
        {
            if (argb <= 0L) { return Color.white; }
            return ArgbToColor(argb);
        }

        /// <summary>
        /// Decodiert eine Source-Glow-Farbe. <c>0</c> &#8594; transparent (kein Glow).
        /// Bei alpha == 0 mit nicht-leeren RGB wird alpha auf 1 hochgezogen,
        /// damit ein explizit gesetzter Glow nicht stumm "unsichtbar" wird.
        /// </summary>
        private static Color DecodeGlow(long argb)
        {
            if (argb <= 0L) { return new Color(0f, 0f, 0f, 0f); }
            Color c = ArgbToColor(argb);
            if (c.a <= 0f && (c.r > 0f || c.g > 0f || c.b > 0f))
            {
                c.a = 1f;
            }
            return c;
        }

        /// <summary>
        /// Konvertiert 0xAARRGGBB &#8594; <see cref="Color"/>. Source-DB-Export
        /// haelt ARGB als unsigned 32-Bit; wir behandeln den long als
        /// 0xAARRGGBB.
        /// </summary>
        private static Color ArgbToColor(long argb)
        {
            byte a = (byte)((argb >> 24) & 0xFF);
            byte r = (byte)((argb >> 16) & 0xFF);
            byte g = (byte)((argb >> 8) & 0xFF);
            byte b = (byte)(argb & 0xFF);
            return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
        }

        /// <summary>
        /// Decodiert <c>spranim_blend</c>/<c>spranim2_blend</c> in einen <see cref="SpellVisualBlend"/>:
        /// 2 = additiv, 3 = Screen, alles andere (-1, 0, 1, 4) = Alpha.
        /// </summary>
        public static SpellVisualBlend DecodeBlend(int blend)
        {
            switch (blend)
            {
                case k_SourceBlendAdd:
                    return SpellVisualBlend.Additive;
                case k_SourceBlendScreen:
                    return SpellVisualBlend.Screen;
                default:
                    return SpellVisualBlend.Default;
            }
        }
    }
}
