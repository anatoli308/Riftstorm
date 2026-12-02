using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Statischer Spawn-Helper fuer alle Spell-Visuals: die Cast-Sequenz
    /// (<see cref="WorldSpellAnimation"/>), das Casting-Kit am Caster, die
    /// Aura-Kits an einer Einheit und Boden-Kits an einem Weltpunkt. Erzeugt
    /// leichte GameObject-Hierarchien und ueberlaesst das Aufraeumen den
    /// erzeugten Objekten selbst.
    /// </summary>
    /// <remarks>
    /// Vermeidet Prefab-Abhaengigkeiten &#8212; die ClientRpc-Handler in
    /// <c>PlayerCombat</c> und <c>NpcController</c> rufen schlicht die
    /// Spawn-Methoden auf. Pooling kann spaeter als Drop-in-Ersatz
    /// hinzukommen, ohne Aufrufer zu aendern.
    /// </remarks>
    public static class SpellVisualSpawner
    {
        /// <summary>Source-Pixel pro Welt-Einheit (FLARE-Konvention).</summary>
        public const float SourcePixelsPerUnit = SpellVisualLayout.PixelsPerUnit;

        /// <summary>Hoehe in Pixeln, die ein Boden-Kit fuer <c>height</c> einsetzt (Mindesthoehe eines Welt-Objekts der Quelle).</summary>
        private const float k_GroundObjectHeightPx = 50f;

        private const float k_GlowLightBaseIntensity = 1.5f;
        private const float k_GlowLightRange = 3f;

        /// <summary>
        /// Spawnt die Cast-Sequenz (Travel &#8594; Impact) fuer <paramref name="request"/>.
        /// Liefert die erzeugte Komponente oder <c>null</c>, wenn es nichts zu zeigen gibt.
        /// </summary>
        public static WorldSpellAnimation Spawn(in SpellVisualRequest request)
        {
            SpellVisualDefinition kit = request.Kit;
            if (kit == null || request.Source == null)
            {
                return null;
            }
            bool hasTravel = kit.Travel != null && kit.Travel.HasVisual;
            bool hasImpact = kit.Impact != null && kit.Impact.HasAny;
            if (!hasTravel && !hasImpact)
            {
                return null;
            }

            GameObject go = new("SpellVisual_" + (kit.SpellId ?? "unknown"));
            go.transform.position = request.Source.position;

            WorldSpellAnimation world = go.AddComponent<WorldSpellAnimation>();
            world.Play(request);
            return world;
        }

        /// <summary>
        /// Spawnt die Sprite-Layer des Casting-Kits einmalig am Caster (bei Cast-Start).
        /// Partikelsystem und Sound des Kits startet der Aufrufer selbst, weil er das
        /// Partikelsystem am Cast-Ende stoppt. Liefert <c>null</c>, wenn das Kit kein Sprite hat.
        /// </summary>
        /// <param name="phase">Aufgeloestes Casting-Kit.</param>
        /// <param name="caster">Caster-Transform; das Visual haengt daran.</param>
        /// <param name="casterHeight">Kopfhoehe des Casters in Welt-Einheiten.</param>
        /// <param name="anims">Animations-Katalog zur Namensaufloesung.</param>
        /// <param name="facing">Blickrichtung des Casters auf dem Bildschirm (Richtung eines Power-Sheets mit acht Richtungen).</param>
        public static SpellKitPlayback SpawnCasting(
            SpellVisualPhase phase,
            Transform caster,
            float casterHeight,
            SpellAnimationCatalog anims,
            Vector2 facing = default)
        {
            if (phase == null || !phase.HasSprite || caster == null || anims == null)
            {
                return null;
            }
            SpellKitPlaybackOptions options = new()
            {
                UnitHeightPx = casterHeight * SourcePixelsPerUnit,
                Loop = SpellAnimationLoop.Once,
                Sorting = SpellKitSorting.AboveUnits,
                DestroyWhenFinished = true,
                Direction = facing,
            };
            SpellKitPlayback playback = SpellKitPlayback.Create("SpellCastingVisual", caster);
            playback.Play(phase, anims, particles: null, options);
            return playback;
        }

        /// <summary>
        /// Spawnt ein Aura-Kit als Dauer-Visual an der Einheit, die die Aura traegt.
        /// Es laeuft, bis der Aufrufer <see cref="SpellKitPlayback.Stop"/> ruft, und
        /// zerstoert sich nach dem Ausklingen selbst. Liefert <c>null</c> fuer ein leeres Kit.
        /// </summary>
        /// <param name="phase">Aufgeloestes Aura-Kit.</param>
        /// <param name="holder">Transform der Einheit; das Visual haengt daran.</param>
        /// <param name="holderHeight">Kopfhoehe der Einheit in Welt-Einheiten.</param>
        /// <param name="anims">Animations-Katalog zur Namensaufloesung.</param>
        /// <param name="particles">Partikel-Katalog; <c>null</c> = ohne Partikel.</param>
        /// <param name="belowUnit"><c>true</c> fuer <c>aura_kit_below</c> (unter dem Sprite der Einheit), sonst <c>aura_kit_ontop</c>.</param>
        public static SpellKitPlayback SpawnAura(
            SpellVisualPhase phase,
            Transform holder,
            float holderHeight,
            SpellAnimationCatalog anims,
            ParticleSystemCatalog particles,
            bool belowUnit)
        {
            if (phase == null || !phase.HasAny || holder == null || anims == null)
            {
                return null;
            }
            SpellKitPlaybackOptions options = new()
            {
                UnitHeightPx = holderHeight * SourcePixelsPerUnit,
                Loop = SpellAnimationLoop.Whole,
                Sorting = belowUnit ? SpellKitSorting.BelowUnits : SpellKitSorting.WithUnit,
                PlaySound = true,
                SpawnParticles = true,
                DestroyWhenFinished = true,
            };
            SpellKitPlayback playback = SpellKitPlayback.Create(belowUnit ? "AuraVisualBelow" : "AuraVisualOnTop", holder);
            playback.Play(phase, anims, particles, options);
            return playback;
        }

        /// <summary>
        /// Spawnt eine Boden-Phase (FLARE <c>go_kit</c>) an einer festen
        /// Welt-Position. Im Gegensatz zu <see cref="Spawn"/> ist diese Phase
        /// nicht an Caster/Target gebunden &#8212; sie bleibt stationaer am
        /// Cast-Destinationspunkt (z. B. Eis-Patch bei Ice Blast).
        /// </summary>
        /// <param name="phase">Aufgeloeste Boden-Phase (<see cref="SpellVisualDefinition.Ground"/>).</param>
        /// <param name="anims">Animations-Katalog zur Namensaufloesung.</param>
        /// <param name="groundPoint">Welt-Position, an der die Phase platziert wird.</param>
        /// <param name="lifetimeSeconds">Lebensdauer in Sekunden. &gt; 0 = bleibt fuer diese
        ///   Dauer und klingt dann aus. &lt;= 0 = One-Shot.</param>
        /// <param name="particles">Optionaler Partikel-Katalog zum Aufloesen des
        ///   Boden-Partikelsystems. <c>null</c> = nur Sprites + Glow + Sound.</param>
        /// <returns>Das erzeugte Root-GameObject oder <c>null</c>, wenn nichts gespawnt wurde.</returns>
        public static GameObject SpawnGround(
            SpellVisualPhase phase,
            SpellAnimationCatalog anims,
            Vector3 groundPoint,
            float lifetimeSeconds,
            ParticleSystemCatalog particles = null)
        {
            if (phase == null || !phase.HasAny || anims == null)
            {
                return null;
            }

            string rootName = !string.IsNullOrEmpty(phase.PrimaryAnim)
                ? "SpellGroundVisual_" + phase.PrimaryAnim
                : "SpellGroundVisual";
            SpellKitPlaybackOptions options = new()
            {
                UnitHeightPx = k_GroundObjectHeightPx,
                Loop = lifetimeSeconds > 0f ? SpellAnimationLoop.Marked : SpellAnimationLoop.Once,
                LoopSeconds = Mathf.Max(0f, lifetimeSeconds),
                Sorting = SpellKitSorting.Ground,
                PlaySound = true,
                SpawnParticles = true,
                DestroyWhenFinished = true,
            };
            SpellKitPlayback playback = SpellKitPlayback.Create(rootName, parent: null);
            playback.transform.position = groundPoint;
            playback.Play(phase, anims, particles, options);
            return playback.gameObject;
        }

        // ---- Light/Sound Helpers --------------------------------------

        /// <summary>Erzeugt ein Point-Light-Child fuer den FLARE-Glow.</summary>
        public static Light CreateGlowLight(Transform parent, Color glow)
        {
            GameObject lightGo = new("Glow");
            lightGo.transform.SetParent(parent, worldPositionStays: false);
            lightGo.transform.localPosition = Vector3.zero;

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(glow.r, glow.g, glow.b, 1f);
            light.range = k_GlowLightRange;
            light.intensity = k_GlowLightBaseIntensity * Mathf.Clamp01(glow.a);
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>Spielt den Phase-Sound an <paramref name="worldPosition"/>.</summary>
        public static void PlayPhaseSound(SpellVisualPhase phase, Vector3 worldPosition)
        {
            if (phase == null || string.IsNullOrEmpty(phase.SoundFile))
            {
                return;
            }
            SpellVisualAudioHook.SoundPlayer?.Invoke(phase.SoundFile, worldPosition);
        }
    }
}
