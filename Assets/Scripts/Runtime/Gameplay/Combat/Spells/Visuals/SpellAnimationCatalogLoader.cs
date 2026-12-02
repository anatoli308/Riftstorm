using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Scant <c>StreamingAssets/spells/animations/</c> und lädt jedes
    /// <c>*.json</c> als <see cref="SpellAnimationDefinition"/> in einen
    /// <see cref="SpellAnimationCatalog"/>, dazu die Power-Sheets aus
    /// <c>StreamingAssets/powers/</c> (<see cref="PowerSheetCatalogLoader"/>). Reiner Service (kein MonoBehaviour);
    /// wird im <c>ApplicationEntryPoint</c> per <c>ServiceLocator.Register</c>
    /// bereitgestellt.
    /// </summary>
    /// <remarks>
    /// Gelistet wird über <see cref="RuntimeContent"/> (Verzeichnis oder, im
    /// Browser, der Content-Index); die Inhalte werden über
    /// <c>UnityWebRequest</c> gelesen.
    /// </remarks>
    public sealed class SpellAnimationCatalogLoader
    {
        /// <summary>Default-Unterordner in <c>StreamingAssets</c>.</summary>
        public const string DefaultSubFolder = "spells/animations";

        private readonly string m_AbsoluteFolder;
        private readonly string m_PowerSheetFolder;
        private SpellAnimationCatalog m_Cached;

        /// <summary>Geladener Ordner (zum Debuggen / Logging).</summary>
        public string AbsoluteFolder => m_AbsoluteFolder;

        /// <summary>True, sobald der Katalog mindestens einmal erfolgreich geladen wurde.</summary>
        public bool IsLoaded => m_Cached != null;

        /// <summary>
        /// Erzeugt einen Loader mit dem Default-Pfad
        /// <c>StreamingAssets/spells/animations/</c>.
        /// </summary>
        public SpellAnimationCatalogLoader()
            : this(Path.Combine(Application.streamingAssetsPath, DefaultSubFolder))
        {
        }

        /// <summary>
        /// Erzeugt einen Loader mit explizitem absolutem Ordner-Pfad.
        /// </summary>
        /// <param name="absoluteFolder">Ordner der Animations-JSON.</param>
        /// <param name="powerSheetFolder">Ordner der Power-Sheets; <c>null</c> = <c>StreamingAssets/powers</c>.</param>
        public SpellAnimationCatalogLoader(string absoluteFolder, string powerSheetFolder = null)
        {
            m_AbsoluteFolder = absoluteFolder;
            m_PowerSheetFolder = powerSheetFolder
                ?? Path.Combine(Application.streamingAssetsPath, PowerSheetDefinition.Folder);
        }

        /// <summary>
        /// Lädt alle Animations-JSON-Dateien (oder liefert die gecachte Instanz).
        /// Liefert <c>null</c>, wenn der Ordner fehlt.
        /// </summary>
        public async Task<SpellAnimationCatalog> LoadAsync()
        {
            if (m_Cached != null)
            {
                return m_Cached;
            }

            if (!RuntimeContent.DirectoryExists(m_AbsoluteFolder))
            {
                Debug.LogWarning($"[SpellAnimationCatalogLoader] Ordner fehlt: {m_AbsoluteFolder}");
                return null;
            }

            string[] files = RuntimeContent.GetFiles(m_AbsoluteFolder, ".json", SearchOption.TopDirectoryOnly);
            List<SpellAnimationDefinition> defs = new(files.Length);
            int errors = 0;

            foreach (string file in files)
            {
                string jsonText = await SpellDataOverlay.ReadTextAsync(file);
                if (jsonText == null)
                {
                    errors++;
                    continue;
                }

                SpellAnimationDefinition def;
                try
                {
                    def = JsonConvert.DeserializeObject<SpellAnimationDefinition>(jsonText);
                }
                catch (JsonException ex)
                {
                    Debug.LogError($"[SpellAnimationCatalogLoader] JSON-Parse-Fehler in {file}: {ex.Message}");
                    errors++;
                    continue;
                }
                if (def == null)
                {
                    errors++;
                    continue;
                }
                // Falls "name" im JSON fehlt, vom Dateinamen ableiten.
                if (string.IsNullOrEmpty(def.Name))
                {
                    def.Name = Path.GetFileNameWithoutExtension(file);
                }
                defs.Add(def);
            }

            m_Cached = new SpellAnimationCatalog(defs, await PowerSheetCatalogLoader.LoadAsync(m_PowerSheetFolder));
            Debug.Log($"[SpellAnimationCatalogLoader] {m_Cached.Count} Animationen geladen aus {m_AbsoluteFolder} (errors: {errors}), {m_Cached.PowerSheets.Count} Power-Sheets");
            return m_Cached;
        }

        /// <summary>
        /// Liefert den gecachten Katalog synchron (oder <c>null</c>, falls noch nicht geladen).
        /// </summary>
        public SpellAnimationCatalog GetCached() => m_Cached;

        /// <summary>
        /// Verwirft den Cache. Wird vom ServiceLocator beim Teardown via Reflection aufgerufen.
        /// </summary>
        public void ClearCache()
        {
            m_Cached = null;
        }
    }
}
