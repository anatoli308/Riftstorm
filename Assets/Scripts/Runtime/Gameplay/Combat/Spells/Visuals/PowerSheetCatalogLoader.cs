using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Riftstorm.Core.Content;
using UnityEngine;
using UnityEngine.Rendering;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Laedt alle Power-Sheets eines Ordners (<c>StreamingAssets/powers/*.json</c>) und die
    /// Einstellungs-Datei <see cref="PowerSheetCatalog.SettingsFileName"/> in einen
    /// <see cref="PowerSheetCatalog"/>. Ein Prozess ohne Grafik (dedizierter Server) laedt nichts.
    /// </summary>
    internal static class PowerSheetCatalogLoader
    {
        private const string k_NonSheetPrefix = "_";

        /// <summary>Laedt den Katalog; fehlt der Ordner, ist er leer.</summary>
        /// <param name="absoluteFolder">Absoluter Ordner der Sheet-Definitionen.</param>
        public static async Task<PowerSheetCatalog> LoadAsync(string absoluteFolder)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !RuntimeContent.DirectoryExists(absoluteFolder))
            {
                return PowerSheetCatalog.Empty;
            }

            string[] files = RuntimeContent.GetFiles(absoluteFolder, ".json", SearchOption.TopDirectoryOnly);
            List<PowerSheetDefinition> sheets = new(files.Length);
            float scale = PowerSheetCatalog.DefaultScale;
            foreach (string file in files)
            {
                string json = await SpellDataOverlay.ReadTextAsync(file);
                if (json == null)
                {
                    Debug.LogWarning($"[PowerSheetCatalogLoader] Nicht lesbar: {file}");
                    continue;
                }
                try
                {
                    string fileName = Path.GetFileName(file);
                    if (fileName == PowerSheetCatalog.SettingsFileName)
                    {
                        scale = PowerSheetCatalog.ScaleFromSettings(json);
                    }
                    else if (!fileName.StartsWith(k_NonSheetPrefix, System.StringComparison.Ordinal))
                    {
                        AddSheet(sheets, Path.GetFileNameWithoutExtension(file), json, file);
                    }
                }
                catch (JsonException ex)
                {
                    Debug.LogError($"[PowerSheetCatalogLoader] JSON-Parse-Fehler in {file}: {ex.Message}");
                }
            }
            return new PowerSheetCatalog(sheets, scale);
        }

        private static void AddSheet(List<PowerSheetDefinition> sheets, string name, string json, string file)
        {
            PowerSheetDefinition sheet = PowerSheetDefinition.FromJson(name, json);
            if (sheet == null)
            {
                Debug.LogError($"[PowerSheetCatalogLoader] Kein Bild oder keine Animation 'power' in {file}");
                return;
            }
            sheets.Add(sheet);
        }
    }
}
