using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Laedt <c>StreamingAssets/spells/_visual_kits.json</c> und liefert einen
    /// <see cref="SpellVisualKitDefinitionCatalog"/>. Reiner Service (kein
    /// MonoBehaviour); im <c>ApplicationEntryPoint</c> per
    /// <c>ServiceLocator.Register</c> bereitgestellt, beim Teardown via
    /// Reflection (<c>ClearCache</c>) aufgeraeumt.
    /// </summary>
    /// <remarks>
    /// Das JSON-Format ist ein Wurzel-Objekt mit Integer-String-Keys
    /// (<c>{"3": {...}, "4": {...}}</c>) und mirrort die Source-Tabelle
    /// <c>spell_visual</c>. Die optionale Datei <c>_visual_kits_riftstorm.json</c> wird
    /// darueber gelegt (<see cref="SpellDataOverlay"/>).
    /// </remarks>
    public sealed class SpellVisualKitDefinitionCatalogLoader
    {
        /// <summary>Default-Unterordner in <c>StreamingAssets</c>.</summary>
        public const string DefaultSubFolder = "spells";

        /// <summary>Default-Dateiname (Source-Tabelle <c>spell_visual</c>).</summary>
        public const string DefaultFileName = "_visual_kits.json";

        private readonly string m_AbsolutePath;
        private SpellVisualKitDefinitionCatalog m_Cached;

        /// <summary>Vollstaendiger Pfad zur geladenen JSON-Datei.</summary>
        public string AbsolutePath => m_AbsolutePath;

        /// <summary>True, sobald der Katalog mindestens einmal erfolgreich geladen wurde.</summary>
        public bool IsLoaded => m_Cached != null;

        /// <summary>Erzeugt einen Loader mit dem Default-Pfad.</summary>
        public SpellVisualKitDefinitionCatalogLoader()
            : this(Path.Combine(Application.streamingAssetsPath, DefaultSubFolder, DefaultFileName))
        {
        }

        /// <summary>Erzeugt einen Loader mit explizitem absoluten Pfad (Tests, Mods).</summary>
        public SpellVisualKitDefinitionCatalogLoader(string absolutePath)
        {
            m_AbsolutePath = absolutePath;
        }

        /// <summary>
        /// Laedt den Katalog (oder liefert die gecachte Instanz). Liefert <c>null</c>,
        /// wenn die Datei fehlt oder das JSON kaputt ist.
        /// </summary>
        public async Task<SpellVisualKitDefinitionCatalog> LoadAsync()
        {
            if (m_Cached != null) { return m_Cached; }

            Dictionary<string, SpellVisualKitDefinition> raw =
                await SpellDataOverlay.LoadMergedAsync<SpellVisualKitDefinition>(m_AbsolutePath, nameof(SpellVisualKitDefinitionCatalogLoader));
            if (raw == null)
            {
                return null;
            }

            m_Cached = new SpellVisualKitDefinitionCatalog(raw);
            Debug.Log($"[SpellVisualKitDefinitionCatalogLoader] {m_Cached.Count} Spell-Visual-Kits geladen aus {m_AbsolutePath}");
            return m_Cached;
        }

        /// <summary>Liefert den gecachten Katalog synchron (oder <c>null</c>).</summary>
        public SpellVisualKitDefinitionCatalog GetCached() => m_Cached;

        /// <summary>Verwirft den Cache. Vom ServiceLocator beim Teardown via Reflection aufgerufen.</summary>
        public void ClearCache()
        {
            m_Cached = null;
        }
    }
}
