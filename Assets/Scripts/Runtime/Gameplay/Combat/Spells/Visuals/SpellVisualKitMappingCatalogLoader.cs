using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Laedt <c>StreamingAssets/spells/_visuals.json</c> und liefert einen
    /// <see cref="SpellVisualKitMappingCatalog"/>. Reiner Service (kein
    /// MonoBehaviour); im <c>ApplicationEntryPoint</c> per
    /// <c>ServiceLocator.Register</c> bereitgestellt, beim Teardown via
    /// Reflection (<c>ClearCache</c>) aufgeraeumt.
    /// </summary>
    /// <remarks>
    /// Das JSON-Format ist ein Wurzel-Objekt mit Integer-String-Keys
    /// (<c>{"1": {...}, "2": {...}}</c>) und mirrort die Source-Tabelle
    /// <c>spell_visual_kit</c>. Die optionale Datei <c>_visuals_riftstorm.json</c> wird
    /// darueber gelegt (<see cref="SpellDataOverlay"/>).
    /// </remarks>
    public sealed class SpellVisualKitMappingCatalogLoader
    {
        /// <summary>Default-Unterordner in <c>StreamingAssets</c>.</summary>
        public const string DefaultSubFolder = "spells";

        /// <summary>Default-Dateiname (Source-Tabelle <c>spell_visual_kit</c>).</summary>
        public const string DefaultFileName = "_visuals.json";

        private readonly string m_AbsolutePath;
        private SpellVisualKitMappingCatalog m_Cached;

        /// <summary>Vollstaendiger Pfad zur geladenen JSON-Datei.</summary>
        public string AbsolutePath => m_AbsolutePath;

        /// <summary>True, sobald der Katalog mindestens einmal erfolgreich geladen wurde.</summary>
        public bool IsLoaded => m_Cached != null;

        /// <summary>Erzeugt einen Loader mit dem Default-Pfad.</summary>
        public SpellVisualKitMappingCatalogLoader()
            : this(Path.Combine(Application.streamingAssetsPath, DefaultSubFolder, DefaultFileName))
        {
        }

        /// <summary>Erzeugt einen Loader mit explizitem absoluten Pfad (Tests, Mods).</summary>
        public SpellVisualKitMappingCatalogLoader(string absolutePath)
        {
            m_AbsolutePath = absolutePath;
        }

        /// <summary>
        /// Laedt den Katalog (oder liefert die gecachte Instanz). Liefert <c>null</c>,
        /// wenn die Datei fehlt oder das JSON kaputt ist.
        /// </summary>
        public async Task<SpellVisualKitMappingCatalog> LoadAsync()
        {
            if (m_Cached != null) { return m_Cached; }

            Dictionary<string, SpellVisualKitMapping> raw =
                await SpellDataOverlay.LoadMergedAsync<SpellVisualKitMapping>(m_AbsolutePath, nameof(SpellVisualKitMappingCatalogLoader));
            if (raw == null)
            {
                return null;
            }

            m_Cached = new SpellVisualKitMappingCatalog(raw);
            Debug.Log($"[SpellVisualKitMappingCatalogLoader] {m_Cached.Count} Spell-Kit-Mappings geladen aus {m_AbsolutePath}");
            return m_Cached;
        }

        /// <summary>Liefert den gecachten Katalog synchron (oder <c>null</c>).</summary>
        public SpellVisualKitMappingCatalog GetCached() => m_Cached;

        /// <summary>Verwirft den Cache. Vom ServiceLocator beim Teardown via Reflection aufgerufen.</summary>
        public void ClearCache()
        {
            m_Cached = null;
        }
    }
}
