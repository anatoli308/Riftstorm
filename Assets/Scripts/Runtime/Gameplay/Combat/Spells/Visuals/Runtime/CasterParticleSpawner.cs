using UnityEngine;
using UnityEngine.Rendering;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Startet das Partikelsystem einer <see cref="ParticleSystemDefinition"/>
    /// (Source-<c>.psi</c>) an einem Anker und liefert einen Griff zum Beenden.
    /// </summary>
    /// <remarks>
    /// Die Simulation ist ein Port der Quelle (<see cref="ParticleSimulation"/>, Einheiten in
    /// <see cref="ParticleUnits"/>); gezeichnet wird ueber gepoolte <see cref="ParticleEmitterView"/>.
    /// Alle Systeme der Quelle sind endlos (<c>lifetime = -1</c>): sie emittieren, bis der Aufrufer
    /// <see cref="ParticleEmitterHandle.Stop"/> ruft, der Anker verschwindet oder
    /// <see cref="ParticleEmitterOptions.MaxEmitSeconds"/> ablaeuft; lebende Partikel klingen aus.
    /// </remarks>
    public static class CasterParticleSpawner
    {
        /// <summary>Native Tile-Größe des Source-Atlas in Pixeln.</summary>
        public const int AtlasTilePixels = ParticleUnits.TilePixels;

        /// <summary>Atlas-Spaltenanzahl im Source-Layout (real: 4 Spalten × 32px = 128px breit).</summary>
        public const int AtlasColumns = 4;

        /// <summary>
        /// Atlas-Reihenanzahl im Source-Layout (real: 4 Reihen × 32px = 128px hoch).
        /// Zur Laufzeit wird die Reihenzahl aus der gebundenen Textur abgeleitet,
        /// diese Konstante dient nur dem prozeduralen Fallback-Atlas.
        /// </summary>
        public const int AtlasRows = 4;

        /// <summary>Sicherheits-Cap der Emission eines Casting-Systems, falls das Cast-Ende ausbleibt.</summary>
        public const float MaxOpenEndedSeconds = 8f;

        private const string k_AdditiveShader = "Riftstorm/SpellSpriteAdditive";
        private const string k_AlphaShader = "Sprites/Default";

        private static readonly int s_SrcBlendId = Shader.PropertyToID("_SrcBlend");

        private static Material s_AdditiveMaterial;
        private static Material s_AlphaMaterial;

        /// <summary>
        /// Startet das Partikelsystem an <paramref name="anchor"/>. Auf einem Prozess ohne Grafik
        /// (Dedicated Server) entsteht nichts; der Griff ist dann leer.
        /// </summary>
        /// <param name="def">Die geladene Definition.</param>
        /// <param name="anchor">Transform, dem der Emitter folgt (Einheit oder Kit-Wiedergabe).</param>
        /// <param name="offset">Versatz zum Anker in Welt-Einheiten (Kit-Felder <c>psystem_x</c>/<c>psystem_y</c>).</param>
        /// <param name="options">Bindung an den Anker und Zeichenebene.</param>
        public static ParticleEmitterHandle Spawn(
            ParticleSystemDefinition def,
            Transform anchor,
            Vector2 offset,
            in ParticleEmitterOptions options)
        {
            if (def == null || anchor == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return default;
            }
            Material material = def.AddBlend ? GetAdditiveMaterial() : GetAlphaMaterial();
            return new ParticleEmitterHandle(ParticleEmitterView.Rent(def, anchor, offset, options, material));
        }

        /// <summary>
        /// Startet das Casting-System eines Zaubers am Caster: ueber allen Einheiten, Partikel
        /// bleiben in der Welt, Emission bis <see cref="ParticleEmitterHandle.Stop"/> (Cast-Ende),
        /// hoechstens <see cref="MaxOpenEndedSeconds"/>.
        /// </summary>
        /// <param name="def">Die geladene Definition.</param>
        /// <param name="caster">Transform des Casters.</param>
        /// <param name="offset">Versatz zum Caster in Welt-Einheiten.</param>
        public static ParticleEmitterHandle SpawnCasting(ParticleSystemDefinition def, Transform caster, Vector2 offset)
        {
            ParticleEmitterOptions options = new()
            {
                MaxEmitSeconds = MaxOpenEndedSeconds,
                SortingOrder = ParticleEmitterOptions.AboveUnitsSortingOrder,
            };
            return Spawn(def, caster, offset, options);
        }

        private static Material GetAdditiveMaterial()
        {
            if (s_AdditiveMaterial != null) { return s_AdditiveMaterial; }
            Shader shader = Shader.Find(k_AdditiveShader);
            if (shader == null)
            {
                Debug.LogWarning($"[CasterParticleSpawner] Shader '{k_AdditiveShader}' fehlt; additive Partikel werden alpha-geblendet.");
                shader = Shader.Find(k_AlphaShader);
            }
            s_AdditiveMaterial = new Material(shader) { name = "Riftstorm_ParticlesAdditive" };
            // Der Shader multipliziert die Farbe selbst mit Alpha; mit One ergibt das Farbe * Alpha + Ziel wie in der Quelle.
            if (s_AdditiveMaterial.HasProperty(s_SrcBlendId)) { s_AdditiveMaterial.SetFloat(s_SrcBlendId, (float)BlendMode.One); }
            s_AdditiveMaterial.mainTexture = ParticleAtlasTexture.Get();
            return s_AdditiveMaterial;
        }

        private static Material GetAlphaMaterial()
        {
            if (s_AlphaMaterial != null) { return s_AlphaMaterial; }
            s_AlphaMaterial = new Material(Shader.Find(k_AlphaShader)) { name = "Riftstorm_ParticlesAlpha" };
            s_AlphaMaterial.mainTexture = ParticleAtlasTexture.Get();
            return s_AlphaMaterial;
        }

        /// <summary>Verwirft gecachte Materialien/Texturen (z. B. beim Service-Teardown).</summary>
        public static void ClearCache()
        {
            if (s_AdditiveMaterial != null) { Object.Destroy(s_AdditiveMaterial); s_AdditiveMaterial = null; }
            if (s_AlphaMaterial != null) { Object.Destroy(s_AlphaMaterial); s_AlphaMaterial = null; }
            ParticleAtlasTexture.Clear();
        }
    }
}
