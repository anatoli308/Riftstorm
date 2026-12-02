using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Riftstorm.Core.Content;
using UnityEngine;
using UnityEngine.Networking;

namespace Riftstorm.Gameplay.Combat.Spells
{
    /// <summary>
    /// Riftstorm-eigene Spell-Daten als Overlay: neben jeder exportierten Tabelle
    /// (<c>_templates.json</c>, <c>_visuals.json</c>, <c>_visual_kits.json</c>) darf eine Datei
    /// <c>&lt;name&gt;_riftstorm.json</c> mit demselben Schema liegen. Ihre Eintraege kommen hinzu oder
    /// ersetzen den Eintrag gleichen Schluessels; die Exporte bleiben unberuehrt und neu exportierbar.
    /// </summary>
    public static class SpellDataOverlay
    {
        /// <summary>Namens-Zusatz der Overlay-Datei vor der Endung.</summary>
        public const string FileSuffix = "_riftstorm";

        /// <summary>Erster fuer Riftstorm reservierter Spell-Entry und Kit-Schluessel.</summary>
        public const int FirstReservedId = 1000;

        /// <summary>Letzter fuer Riftstorm reservierter Spell-Entry und Kit-Schluessel.</summary>
        public const int LastReservedId = 1999;

        /// <summary>True, wenn <paramref name="id"/> im fuer Riftstorm reservierten Bereich liegt.</summary>
        public static bool IsReservedId(int id)
        {
            return id >= FirstReservedId && id <= LastReservedId;
        }

        /// <summary>Pfad der Overlay-Datei zu einer Tabelle (<c>_visuals.json</c> &#8594; <c>_visuals_riftstorm.json</c>).</summary>
        public static string OverlayPath(string tablePath)
        {
            string extension = Path.GetExtension(tablePath);
            return tablePath.Substring(0, tablePath.Length - extension.Length) + FileSuffix + extension;
        }

        /// <summary>Legt die Eintraege von <paramref name="overlay"/> ueber <paramref name="table"/> (hinzufuegen oder ersetzen).</summary>
        public static void Merge<TKey, TValue>(IDictionary<TKey, TValue> table, IDictionary<TKey, TValue> overlay)
        {
            if (table == null || overlay == null)
            {
                return;
            }
            foreach (KeyValuePair<TKey, TValue> entry in overlay)
            {
                table[entry.Key] = entry.Value;
            }
        }

        /// <summary>
        /// Liest eine Tabelle der Form <c>{ "1": {...} }</c> und legt das Overlay darueber.
        /// Kaputtes JSON wirft <see cref="JsonException"/>.
        /// </summary>
        /// <param name="tableJson">Text der exportierten Tabelle.</param>
        /// <param name="overlayJson">Text der Overlay-Datei; <c>null</c> oder leer = kein Overlay.</param>
        public static Dictionary<string, T> ParseMerged<T>(string tableJson, string overlayJson)
        {
            Dictionary<string, T> table = JsonConvert.DeserializeObject<Dictionary<string, T>>(tableJson);
            if (table != null && !string.IsNullOrWhiteSpace(overlayJson))
            {
                Merge(table, JsonConvert.DeserializeObject<Dictionary<string, T>>(overlayJson));
            }
            return table;
        }

        /// <summary>
        /// Laedt eine Tabelle samt Overlay. Liefert <c>null</c>, wenn die Tabelle fehlt oder kaputt
        /// ist; ein kaputtes Overlay wird gemeldet und ausgelassen.
        /// </summary>
        /// <param name="tablePath">Absoluter Pfad der exportierten Tabelle.</param>
        /// <param name="logTag">Name des Aufrufers fuer Meldungen.</param>
        internal static async Task<Dictionary<string, T>> LoadMergedAsync<T>(string tablePath, string logTag)
        {
            string tableJson = await ReadTextAsync(tablePath);
            if (tableJson == null)
            {
                Debug.LogWarning($"[{logTag}] Datei nicht gefunden: {tablePath}");
                return null;
            }
            string overlayPath = OverlayPath(tablePath);
            string overlayJson = RuntimeContent.FileExists(overlayPath) ? await ReadTextAsync(overlayPath) : null;
            try
            {
                return ParseMerged<T>(tableJson, overlayJson);
            }
            catch (JsonException ex)
            {
                string files = overlayJson != null ? tablePath + " oder " + overlayPath : tablePath;
                Debug.LogError($"[{logTag}] JSON-Parse-Fehler in {files}: {ex.Message}");
            }
            return overlayJson != null ? ParseWithoutOverlay<T>(tableJson, tablePath, logTag) : null;
        }

        /// <summary>Liest eine Textdatei ueber <see cref="UnityWebRequest"/>; <c>null</c>, wenn sie nicht lesbar ist.</summary>
        internal static async Task<string> ReadTextAsync(string absolutePath)
        {
            string uri = absolutePath.Contains("://") ? absolutePath : "file:///" + absolutePath.Replace('\\', '/');
            using UnityWebRequest request = UnityWebRequest.Get(uri);
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                await Task.Yield();
            }
            return request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null;
        }

        private static Dictionary<string, T> ParseWithoutOverlay<T>(string tableJson, string tablePath, string logTag)
        {
            try
            {
                return ParseMerged<T>(tableJson, null);
            }
            catch (JsonException ex)
            {
                Debug.LogError($"[{logTag}] JSON-Parse-Fehler in {tablePath}: {ex.Message}");
                return null;
            }
        }
    }
}
