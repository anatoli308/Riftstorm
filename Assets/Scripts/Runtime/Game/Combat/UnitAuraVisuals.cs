using System.Collections.Generic;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Client-seitige Aura-Visuals einer Einheit (Spieler oder NPC): solange eine
    /// Aura im replizierten Snapshot der <see cref="UnitStats"/> steht und ihr Spell
    /// ein Aura-Kit hat, laeuft an der Einheit ein Dauer-Visual pro Spell &#8212;
    /// <c>aura_kit_below</c> unter, <c>aura_kit_ontop</c> ueber ihrem Sprite.
    /// </summary>
    /// <remarks>
    /// Reagiert auf <see cref="UnitStats.ClientAurasChanged"/>, kein Polling. Sind die
    /// Visual-Kataloge beim ersten Snapshot noch nicht geladen (direkt nach dem Beitritt), wartet
    /// die Komponente einmal auf deren Ladevorgang und gleicht dann erneut ab. Verschwindet die
    /// Aura, spielt der laufende Durchgang zu Ende; kommt
    /// sie vorher zurueck, laeuft das Visual weiter. Stack-Aenderungen starten nichts
    /// neu. Die Komponente besitzt ihre Visuals und raeumt sie beim Deaktivieren ab
    /// (Despawn, geparkter NPC). Rein lokal, keine Netcode-Synchronisation.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitStats))]
    public sealed class UnitAuraVisuals : MonoBehaviour
    {
        /// <summary>Visuals eines Aura-Spells an dieser Einheit.</summary>
        private struct AuraVisual
        {
            public int SpellEntry;
            public SpellKitPlayback OnTop;
            public SpellKitPlayback Below;
            public bool Active;
        }

        private readonly List<AuraVisual> m_Visuals = new();
        private UnitStats m_Stats;
        private SpellVisualKitMappingCatalogLoader m_MappingLoader;
        private SpellVisualKitDefinitionCatalogLoader m_DefinitionLoader;
        private SpellAnimationCatalogLoader m_AnimationLoader;
        private ParticleSystemCatalogLoader m_ParticleLoader;
        private bool m_Subscribed;
        // Pro Aktivierung wird hoechstens einmal auf die Kataloge gewartet.
        private bool m_AwaitedCatalogs;

        private void Awake()
        {
            m_Stats = GetComponent<UnitStats>();
        }

        private void OnEnable()
        {
            if (m_Stats == null || !CanShowVisuals())
            {
                return;
            }
            m_Stats.ClientAurasChanged += SyncVisuals;
            m_Subscribed = true;
            SyncVisuals();
        }

        private void OnDisable()
        {
            if (m_Subscribed)
            {
                m_Stats.ClientAurasChanged -= SyncVisuals;
                m_Subscribed = false;
            }
            m_AwaitedCatalogs = false;
            DestroyVisuals();
        }

        /// <summary>Ein reiner Server und ein Prozess ohne Grafik zeigen nichts.</summary>
        private static bool CanShowVisuals()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return false;
            }
            NetworkManager network = NetworkManager.Singleton;
            return network == null || !network.IsServer || network.IsClient;
        }

        /// <summary>Gleicht die laufenden Visuals mit dem aktuellen Aura-Snapshot ab.</summary>
        private void SyncVisuals()
        {
            IReadOnlyList<UnitStats.AuraSnapshot> auras = m_Stats.ClientAuras;
            RemoveFinished();
            StopMissing(auras);
            if (auras.Count == 0)
            {
                return;
            }
            if (!TryGetCatalogs(
                    out SpellVisualKitMappingCatalog mappings,
                    out SpellVisualKitDefinitionCatalog definitions,
                    out SpellAnimationCatalog animations,
                    out ParticleSystemCatalog particles))
            {
                SyncAgainWhenCatalogsLoaded();
                return;
            }
            for (int i = 0; i < auras.Count; i++)
            {
                Activate(auras[i].SpellEntry, mappings, definitions, animations, particles);
            }
        }

        /// <summary>
        /// Wartet einmal auf den Ladevorgang der Visual-Kataloge und gleicht danach erneut ab, damit
        /// Auren, die vor den Katalogen eintrafen, ihr Visual noch bekommen.
        /// </summary>
        private async void SyncAgainWhenCatalogsLoaded()
        {
            if (m_AwaitedCatalogs || m_MappingLoader == null || m_DefinitionLoader == null || m_AnimationLoader == null)
            {
                return;
            }
            m_AwaitedCatalogs = true;
            try
            {
                await m_MappingLoader.LoadAsync();
                await m_DefinitionLoader.LoadAsync();
                await m_AnimationLoader.LoadAsync();
                if (m_ParticleLoader != null) { await m_ParticleLoader.LoadAsync(); }
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex, this);
                return;
            }
            if (this != null && m_Subscribed)
            {
                SyncVisuals();
            }
        }

        private void Activate(
            int spellEntry,
            SpellVisualKitMappingCatalog mappings,
            SpellVisualKitDefinitionCatalog definitions,
            SpellAnimationCatalog animations,
            ParticleSystemCatalog particles)
        {
            int index = IndexOf(spellEntry);
            if (index >= 0 && m_Visuals[index].Active)
            {
                return;
            }
            if (!SpellVisualResolver.TryResolveAura(
                    spellEntry, mappings, definitions, out SpellVisualPhase onTop, out SpellVisualPhase below))
            {
                return;
            }

            AuraVisual visual = index >= 0 ? m_Visuals[index] : new AuraVisual { SpellEntry = spellEntry };
            float height = UnitNameTag.ResolveHeadHeight(this);
            visual.OnTop = ResumeOrSpawn(visual.OnTop, onTop, height, animations, particles, belowUnit: false);
            visual.Below = ResumeOrSpawn(visual.Below, below, height, animations, particles, belowUnit: true);
            visual.Active = true;
            if (index >= 0)
            {
                m_Visuals[index] = visual;
            }
            else
            {
                m_Visuals.Add(visual);
            }
        }

        private SpellKitPlayback ResumeOrSpawn(
            SpellKitPlayback running,
            SpellVisualPhase phase,
            float height,
            SpellAnimationCatalog animations,
            ParticleSystemCatalog particles,
            bool belowUnit)
        {
            if (running != null && !running.IsFinished)
            {
                running.Resume();
                return running;
            }
            return SpellVisualSpawner.SpawnAura(phase, transform, height, animations, particles, belowUnit);
        }

        /// <summary>Laesst die Visuals der Auren auslaufen, die nicht mehr im Snapshot stehen.</summary>
        private void StopMissing(IReadOnlyList<UnitStats.AuraSnapshot> auras)
        {
            for (int i = 0; i < m_Visuals.Count; i++)
            {
                AuraVisual visual = m_Visuals[i];
                if (!visual.Active || Contains(auras, visual.SpellEntry))
                {
                    continue;
                }
                if (visual.OnTop != null) { visual.OnTop.Stop(hideSprites: false); }
                if (visual.Below != null) { visual.Below.Stop(hideSprites: false); }
                visual.Active = false;
                m_Visuals[i] = visual;
            }
        }

        /// <summary>Vergisst ausgelaufene Eintraege, deren Visuals sich bereits selbst zerstoert haben.</summary>
        private void RemoveFinished()
        {
            for (int i = m_Visuals.Count - 1; i >= 0; i--)
            {
                AuraVisual visual = m_Visuals[i];
                if (!visual.Active && visual.OnTop == null && visual.Below == null)
                {
                    m_Visuals.RemoveAt(i);
                }
            }
        }

        private void DestroyVisuals()
        {
            for (int i = 0; i < m_Visuals.Count; i++)
            {
                AuraVisual visual = m_Visuals[i];
                if (visual.OnTop != null) { Destroy(visual.OnTop.gameObject); }
                if (visual.Below != null) { Destroy(visual.Below.gameObject); }
            }
            m_Visuals.Clear();
        }

        private int IndexOf(int spellEntry)
        {
            for (int i = 0; i < m_Visuals.Count; i++)
            {
                if (m_Visuals[i].SpellEntry == spellEntry)
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool Contains(IReadOnlyList<UnitStats.AuraSnapshot> auras, int spellEntry)
        {
            for (int i = 0; i < auras.Count; i++)
            {
                if (auras[i].SpellEntry == spellEntry)
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryGetCatalogs(
            out SpellVisualKitMappingCatalog mappings,
            out SpellVisualKitDefinitionCatalog definitions,
            out SpellAnimationCatalog animations,
            out ParticleSystemCatalog particles)
        {
            m_MappingLoader ??= ServiceLocator.Get<SpellVisualKitMappingCatalogLoader>();
            m_DefinitionLoader ??= ServiceLocator.Get<SpellVisualKitDefinitionCatalogLoader>();
            m_AnimationLoader ??= ServiceLocator.Get<SpellAnimationCatalogLoader>();
            m_ParticleLoader ??= ServiceLocator.Get<ParticleSystemCatalogLoader>();

            mappings = m_MappingLoader?.GetCached();
            definitions = m_DefinitionLoader?.GetCached();
            animations = m_AnimationLoader?.GetCached();
            particles = m_ParticleLoader?.GetCached();
            return mappings != null && definitions != null && animations != null;
        }
    }
}
