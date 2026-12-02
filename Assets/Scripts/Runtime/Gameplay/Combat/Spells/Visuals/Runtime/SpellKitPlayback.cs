using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Spielt genau ein Kit (<see cref="SpellVisualPhase"/>) an seinem Transform ab:
    /// bis zu drei Sprite-Layer (primaer, sekundaer, Richtungs-Sprite), das
    /// Partikelsystem, den Sound und das Glow-Light. Die Wiedergabe ist erst
    /// beendet, wenn alle Teile fertig sind.
    /// </summary>
    /// <remarks>
    /// Erzeugt von <see cref="WorldSpellAnimation"/> (Travel, Impact) und
    /// <see cref="SpellVisualSpawner"/> (Casting, Aura, Boden). Der Besitzer
    /// positioniert das Transform; der Fortschritt laeuft im <c>Update</c> ueber
    /// den Zustand der Teile, ohne Callbacks.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SpellKitPlayback : MonoBehaviour
    {
        private const int k_PrimaryLayer = 0;
        private const int k_SecondaryLayer = 1;
        private const int k_DirectionalLayer = 2;
        private const int k_LayerCount = 3;

        /// <summary>So lange emittiert ein endloses Partikelsystem in einer einmaligen Wiedergabe mindestens.</summary>
        private const float k_MinParticleSeconds = 0.4f;

        private static readonly string[] s_LayerNames = { "Primary", "Secondary", "Directional" };
        private static readonly HashSet<string> s_WarnedParticleSystems = new();

        private readonly SpellLayerPlayer[] m_Layers = new SpellLayerPlayer[k_LayerCount];
        private SpellVisualPhase m_Phase;
        private SpellAnimationCatalog m_Animations;
        private ParticleSystemCatalog m_Particles;
        private SpellKitPlaybackOptions m_Options;
        private GameObject m_ParticleObject;
        private ParticleSystem m_ParticleSystem;
        private GameObject m_Glow;
        private string m_DirectionToken;
        private float m_Elapsed;
        private bool m_ParticlesOpenEnded;
        private bool m_HasDirectionalLayer;
        private bool m_Stopping;
        private bool m_Finished;

        /// <summary>Daten eines Sprite-Layers der Phase.</summary>
        private struct LayerSpec
        {
            public string Anim;
            public float OffsetXPx;
            public string OffsetY;
            public Color Tint;
            public SpellVisualBlend Blend;
            public int OrderOffset;
        }

        /// <summary>True, sobald alle Teile der Wiedergabe fertig sind.</summary>
        public bool IsFinished => m_Finished;

        /// <summary>True zwischen <see cref="Stop"/> und dem Ende der Wiedergabe.</summary>
        public bool IsStopping => m_Stopping && !m_Finished;

        private bool IsLooping => m_Options.Loop != SpellAnimationLoop.Once && !m_Stopping;

        /// <summary>Zeichenebene der Sprite-Layer: <c>below_units</c> des Kits geht vor der Ebene der Phase.</summary>
        private SpellKitSorting LayerSorting => m_Phase.BelowUnits ? SpellKitSorting.BelowUnits : m_Options.Sorting;

        /// <summary>Erzeugt ein leeres Wiedergabe-Objekt unter <paramref name="parent"/> (oder in der Szenen-Wurzel).</summary>
        public static SpellKitPlayback Create(string objectName, Transform parent)
        {
            GameObject root = new(objectName);
            if (parent != null)
            {
                root.transform.SetParent(parent, worldPositionStays: false);
            }
            return root.AddComponent<SpellKitPlayback>();
        }

        /// <summary>Startet die Wiedergabe von <paramref name="phase"/> an der aktuellen Position.</summary>
        /// <param name="phase">Das Kit.</param>
        /// <param name="animations">Animations-Katalog zur Namensaufloesung.</param>
        /// <param name="particles">Partikel-Katalog; <c>null</c> = ohne Partikel.</param>
        /// <param name="options">Art der Wiedergabe.</param>
        public void Play(
            SpellVisualPhase phase,
            SpellAnimationCatalog animations,
            ParticleSystemCatalog particles,
            in SpellKitPlaybackOptions options)
        {
            m_Phase = phase ?? SpellVisualPhase.Empty;
            m_Animations = animations;
            m_Particles = particles;
            m_Options = options;
            m_Elapsed = 0f;
            m_Stopping = false;
            m_Finished = false;
            m_DirectionToken = SpellAnimationNames.DirectionToken(options.Direction);
            m_HasDirectionalLayer = HasDirectionalLayer();

            StartLayers(onlyFinished: false);
            if (options.SpawnParticles)
            {
                StartParticles();
            }
            CreateGlow();
            if (options.PlaySound)
            {
                SpellVisualSpawner.PlayPhaseSound(m_Phase, transform.position);
            }
            enabled = !IsLooping || options.LoopSeconds > 0f;
        }

        /// <summary>
        /// Beendet die Wiedergabe. Das Partikelsystem emittiert nicht mehr und klingt aus.
        /// </summary>
        /// <param name="hideSprites"><c>true</c>: Sprites verschwinden sofort. <c>false</c>: der laufende Durchgang spielt zu Ende.</param>
        public void Stop(bool hideSprites)
        {
            if (m_Phase == null || m_Finished || m_Stopping)
            {
                return;
            }
            m_Stopping = true;
            for (int i = 0; i < k_LayerCount; i++)
            {
                SpellLayerPlayer layer = m_Layers[i];
                if (layer == null) { continue; }
                if (hideSprites) { layer.Stop(); }
                else { layer.StopLooping(); }
            }
            if (m_ParticleObject != null)
            {
                CasterParticleSpawner.Stop(m_ParticleObject);
            }
            DestroyGlow();
            enabled = true;
        }

        /// <summary>Setzt eine mit <see cref="Stop"/> auslaufende Wiedergabe fort, solange sie noch nicht beendet ist.</summary>
        public void Resume()
        {
            if (!m_Stopping || m_Finished)
            {
                return;
            }
            m_Stopping = false;
            m_Elapsed = 0f;
            StartLayers(onlyFinished: true);
            if (m_ParticleObject != null)
            {
                m_ParticleSystem.Play();
            }
            else if (m_Options.SpawnParticles)
            {
                StartParticles();
            }
            CreateGlow();
            enabled = !IsLooping || m_Options.LoopSeconds > 0f;
        }

        /// <summary>Meldet eine neue Flugrichtung; Richtungs-Sprites wechseln, sobald sich ihr Achtel aendert.</summary>
        public void SetDirection(Vector2 direction)
        {
            if (m_Stopping || m_Finished)
            {
                return;
            }
            for (int i = 0; i < k_LayerCount; i++)
            {
                if (m_Layers[i] != null) { m_Layers[i].SetDirection(direction); }
            }
            if (!m_HasDirectionalLayer)
            {
                return;
            }
            string token = SpellAnimationNames.DirectionToken(direction);
            if (ReferenceEquals(token, m_DirectionToken))
            {
                return;
            }
            m_DirectionToken = token;
            m_Options.Direction = direction;
            for (int i = 0; i < k_LayerCount; i++)
            {
                if (SpellAnimationNames.IsDirectional(GetLayerSpec(i).Anim))
                {
                    StartLayer(i, onlyFinished: false);
                }
            }
        }

        private void Update()
        {
            if (m_Phase == null || m_Finished)
            {
                return;
            }
            m_Elapsed += Time.deltaTime;
            if (IsLooping)
            {
                if (m_Options.LoopSeconds > 0f && m_Elapsed >= m_Options.LoopSeconds)
                {
                    Stop(hideSprites: false);
                }
                return;
            }
            HideFinishedLayers();
            if (LayersFinished() && ParticlesFinished())
            {
                Finish();
            }
        }

        // ---- Sprite-Layer ---------------------------------------------

        private LayerSpec GetLayerSpec(int index)
        {
            switch (index)
            {
                case k_PrimaryLayer:
                    return new LayerSpec
                    {
                        Anim = m_Phase.PrimaryAnim,
                        OffsetXPx = m_Phase.PrimaryOffsetXPx,
                        OffsetY = m_Phase.PrimaryOffsetY,
                        Tint = m_Phase.PrimaryTint,
                        Blend = m_Phase.PrimaryBlend,
                    };
                case k_SecondaryLayer:
                    return new LayerSpec
                    {
                        Anim = m_Phase.SecondaryAnim,
                        OffsetXPx = m_Phase.SecondaryOffsetXPx,
                        OffsetY = m_Phase.SecondaryOffsetY,
                        Tint = m_Phase.SecondaryTint,
                        Blend = m_Phase.SecondaryBlend,
                        OrderOffset = m_Phase.SecondaryTopmost ? 1 : -1,
                    };
                default:
                    return new LayerSpec
                    {
                        Anim = m_Phase.DirectionalAnim,
                        OffsetXPx = m_Phase.DirectionalOffsetXPx,
                        OffsetY = m_Phase.DirectionalOffsetY,
                        Tint = Color.white,
                        Blend = SpellVisualBlend.Default,
                    };
            }
        }

        private bool HasDirectionalLayer()
        {
            return SpellAnimationNames.IsDirectional(m_Phase.PrimaryAnim)
                || SpellAnimationNames.IsDirectional(m_Phase.SecondaryAnim)
                || SpellAnimationNames.IsDirectional(m_Phase.DirectionalAnim);
        }

        private void StartLayers(bool onlyFinished)
        {
            for (int i = 0; i < k_LayerCount; i++)
            {
                StartLayer(i, onlyFinished);
            }
        }

        private void StartLayer(int index, bool onlyFinished)
        {
            SpellLayerPlayer layer = m_Layers[index];
            if (onlyFinished && layer != null && layer.ResumeLooping(m_Options.Loop))
            {
                return;
            }

            LayerSpec spec = GetLayerSpec(index);
            if (SpellAnimationNames.IsPowerSheet(spec.Anim))
            {
                StartSheetLayer(index, spec);
                return;
            }
            bool directional = SpellAnimationNames.IsDirectional(spec.Anim);
            string animName = directional
                ? SpellAnimationNames.ApplyDirection(spec.Anim, m_Options.Direction)
                : spec.Anim;
            if (string.IsNullOrEmpty(animName)
                || m_Animations == null
                || !m_Animations.TryResolve(animName, out SpellAnimationDefinition animation))
            {
                if (layer != null) { layer.Stop(); }
                return;
            }

            SpellAnimationPlayer player = layer as SpellAnimationPlayer;
            if (player == null)
            {
                player = CreateLayer<SpellAnimationPlayer>(index);
            }
            Vector2 offsetPx = SpellVisualLayout.LayerOffsetPx(spec.OffsetXPx, spec.OffsetY, animation, m_Options.UnitHeightPx);
            // Ein Richtungs-Sprite traegt die Richtung schon im Bild und wird nicht zusaetzlich gedreht.
            SpellKitLayerPlacement.Place(
                player.Renderer, LayerSorting, offsetPx, spec.OrderOffset, directional ? 0f : m_Options.SpriteRollDegrees);
            ApplyLook(player.Renderer, spec);
            player.Play(animation, m_Options.Loop);
        }

        /// <summary>
        /// Startet einen Layer, der ein FLARE-Power-Sheet nennt. Der Hotspot des Sheets liegt auf dem
        /// Anker plus Kit-Offset (X nach rechts, Y nach unten, in Bildschirm-Pixeln); gedreht wird nie.
        /// </summary>
        private void StartSheetLayer(int index, in LayerSpec spec)
        {
            PowerSheetDefinition sheet = null;
            if (m_Animations == null
                || !m_Animations.PowerSheets.TryResolve(SpellAnimationNames.PowerSheetName(spec.Anim), out sheet))
            {
                if (m_Layers[index] != null) { m_Layers[index].Stop(); }
                return;
            }
            PowerSheetPlayer player = m_Layers[index] as PowerSheetPlayer;
            if (player == null)
            {
                player = CreateLayer<PowerSheetPlayer>(index);
            }
            Vector2 offsetPx = new(spec.OffsetXPx, SpellOffsetExpression.Evaluate(spec.OffsetY, m_Options.UnitHeightPx, 0f));
            SpellKitLayerPlacement.Place(player.Renderer, LayerSorting, offsetPx, spec.OrderOffset, rollDegrees: 0f);
            float scale = m_Phase.PowerScale > 0f ? m_Phase.PowerScale : m_Animations.PowerSheets.Scale;
            player.transform.localScale = new Vector3(scale, scale, 1f);
            ApplyLook(player.Renderer, spec);
            player.Play(sheet, m_Options.Direction, m_Options.Loop != SpellAnimationLoop.Once);
        }

        private static void ApplyLook(SpriteRenderer layerRenderer, in LayerSpec spec)
        {
            layerRenderer.color = spec.Tint;
            // Nie null zuweisen: das wuerde das Default-Sprite-Material des Renderers entfernen.
            Material material = SpellMaterialCache.Get(spec.Blend);
            if (material != null)
            {
                layerRenderer.sharedMaterial = material;
            }
        }

        private T CreateLayer<T>(int index) where T : SpellLayerPlayer
        {
            GameObject layer = new(s_LayerNames[index]);
            layer.transform.SetParent(transform, worldPositionStays: false);
            SpriteRenderer layerRenderer = layer.AddComponent<SpriteRenderer>();
            // Der Pivot (Zentrum der Zeichenflaeche bzw. Hotspot) bleibt ueber alle Frames gleich.
            layerRenderer.spriteSortPoint = SpriteSortPoint.Pivot;
            T player = layer.AddComponent<T>();
            m_Layers[index] = player;
            return player;
        }

        private void HideFinishedLayers()
        {
            for (int i = 0; i < k_LayerCount; i++)
            {
                SpellLayerPlayer layer = m_Layers[i];
                if (layer != null && layer.IsFinished && layer.IsShowing)
                {
                    layer.Stop();
                }
            }
        }

        private bool LayersFinished()
        {
            for (int i = 0; i < k_LayerCount; i++)
            {
                if (m_Layers[i] != null && !m_Layers[i].IsFinished)
                {
                    return false;
                }
            }
            return true;
        }

        // ---- Partikel / Glow ------------------------------------------

        private void StartParticles()
        {
            string systemName = m_Phase.ParticleSystemName;
            if (string.IsNullOrEmpty(systemName))
            {
                return;
            }
            if (m_Particles == null)
            {
                if (s_WarnedParticleSystems.Add(systemName))
                {
                    Debug.LogWarning($"[SpellKitPlayback] Partikelsystem '{systemName}' ohne Partikel-Katalog; es wird nicht gezeigt.");
                }
                return;
            }
            if (!m_Particles.TryGet(systemName, out ParticleSystemDefinition definition) || definition == null)
            {
                return;
            }
            Vector2 offset = SpellVisualLayout.ParticleOffset(
                m_Phase.ParticleOffsetXPx, m_Phase.ParticleOffsetY, m_Options.UnitHeightPx);
            m_ParticleObject = CasterParticleSpawner.Spawn(definition, transform, offset, attached: true);
            m_ParticleSystem = m_ParticleObject != null ? m_ParticleObject.GetComponent<ParticleSystem>() : null;
            m_ParticlesOpenEnded = !definition.HasFiniteLifetime;
        }

        private bool ParticlesFinished()
        {
            if (m_ParticleObject == null)
            {
                return true;
            }
            if (m_ParticleSystem.isEmitting)
            {
                if (!m_ParticlesOpenEnded || m_Elapsed < k_MinParticleSeconds)
                {
                    return false;
                }
                CasterParticleSpawner.Stop(m_ParticleObject);
            }
            if (m_ParticleSystem.IsAlive(true))
            {
                return false;
            }
            Destroy(m_ParticleObject);
            m_ParticleObject = null;
            m_ParticleSystem = null;
            return true;
        }

        private void CreateGlow()
        {
            Color glow = m_Options.Sorting == SpellKitSorting.Ground ? m_Phase.GroundGlowColor : m_Phase.UnitGlowColor;
            if (m_Glow == null && glow.a > 0f)
            {
                m_Glow = SpellVisualSpawner.CreateGlowLight(transform, glow).gameObject;
            }
        }

        private void DestroyGlow()
        {
            if (m_Glow != null)
            {
                Destroy(m_Glow);
                m_Glow = null;
            }
        }

        private void Finish()
        {
            m_Finished = true;
            enabled = false;
            DestroyGlow();
            if (m_Options.DestroyWhenFinished)
            {
                Destroy(gameObject);
            }
        }
    }
}
