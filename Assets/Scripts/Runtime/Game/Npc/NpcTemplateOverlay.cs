using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Riftstorm-eigene NPC-Daten als Overlay ueber <c>npc/_templates.json</c>: die Datei
    /// <c>_templates_riftstorm.json</c> (Name wie beim Spell-Overlay, siehe
    /// <see cref="Gameplay.Combat.Spells.SpellDataOverlay.OverlayPath"/>) traegt Teil-Zeilen je Entry.
    /// Anders als bei den Spell-Tabellen wird eine Zeile nicht ersetzt, sondern Feld fuer Feld
    /// ergaenzt, damit der Export neu erzeugt werden kann, ohne die Zusaetze zu verlieren.
    /// </summary>
    public static class NpcTemplateOverlay
    {
        /// <summary>
        /// Legt die Zeilen von <paramref name="overlay"/> ueber <paramref name="table"/>: Felder einer
        /// vorhandenen Zeile kommen hinzu oder werden ersetzt, der Wert <c>null</c> entfernt das Feld
        /// (es gilt dann der Standard des Templates), ein unbekannter Entry wird zur neuen Zeile.
        /// </summary>
        /// <param name="table">Exportierte Tabelle der Form <c>{ "1": {...} }</c>; wird veraendert.</param>
        /// <param name="overlay">Teil-Zeilen gleicher Form; <c>null</c> = nichts zu tun.</param>
        public static void MergeRows(JObject table, JObject overlay)
        {
            if (table == null || overlay == null)
            {
                return;
            }
            foreach (JProperty overlayRow in overlay.Properties())
            {
                if (!(overlayRow.Value is JObject fields))
                {
                    continue;
                }
                if (table[overlayRow.Name] is JObject row)
                {
                    MergeFields(row, fields);
                }
                else
                {
                    table[overlayRow.Name] = fields.DeepClone();
                }
            }
        }

        /// <summary>
        /// Liest die Template-Tabelle und legt das Overlay darueber. Kaputtes JSON wirft
        /// <see cref="JsonException"/>.
        /// </summary>
        /// <param name="tableJson">Text von <c>_templates.json</c>.</param>
        /// <param name="overlayJson">Text der Overlay-Datei; <c>null</c> oder leer = kein Overlay.</param>
        public static Dictionary<int, NpcTemplate> ParseMerged(string tableJson, string overlayJson)
        {
            JObject table = JObject.Parse(tableJson);
            if (!string.IsNullOrWhiteSpace(overlayJson))
            {
                MergeRows(table, JObject.Parse(overlayJson));
            }
            return table.ToObject<Dictionary<int, NpcTemplate>>() ?? new Dictionary<int, NpcTemplate>();
        }

        private static void MergeFields(JObject row, JObject fields)
        {
            foreach (JProperty field in fields.Properties())
            {
                if (field.Value.Type == JTokenType.Null)
                {
                    row.Remove(field.Name);
                }
                else
                {
                    row[field.Name] = field.Value.DeepClone();
                }
            }
        }
    }
}
