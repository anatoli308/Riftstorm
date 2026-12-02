using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Die geladenen Power-Sheets (per Name) und ihr gemeinsamer Massstab. Befuellt vom
    /// <see cref="SpellAnimationCatalogLoader"/>, erreichbar ueber <see cref="SpellAnimationCatalog.PowerSheets"/>.
    /// </summary>
    public sealed class PowerSheetCatalog
    {
        /// <summary>
        /// Massstab ohne Einstellungs-Datei. Die Sheets sind fuer FLARE-Kacheln von 192x96 Pixeln
        /// gezeichnet, eine Riftstorm-Zelle misst 64x32.
        /// </summary>
        public const float DefaultScale = 1f / 3f;

        /// <summary>Datei im Sheet-Ordner mit den Einstellungen aller Sheets (<c>{ "scale": 0.3333 }</c>).</summary>
        public const string SettingsFileName = "_settings.json";

        /// <summary>Leerer Katalog (dedizierter Server, fehlender Ordner).</summary>
        public static readonly PowerSheetCatalog Empty = new(null, DefaultScale);

        private static readonly HashSet<string> s_WarnedNames = new();

        private readonly Dictionary<string, PowerSheetDefinition> m_ByName = new();

        /// <summary>Massstab aller Sheets; ein Kit kann ihn mit <c>power_scale</c> ersetzen.</summary>
        public float Scale { get; }

        /// <summary>Anzahl geladener Sheets.</summary>
        public int Count => m_ByName.Count;

        /// <summary>Alle Sheets (read-only).</summary>
        public IReadOnlyCollection<PowerSheetDefinition> All => m_ByName.Values;

        /// <summary>Erzeugt einen Katalog; Eintraege ohne Namen werden verworfen, ein Massstab &lt;= 0 gilt als <see cref="DefaultScale"/>.</summary>
        public PowerSheetCatalog(IEnumerable<PowerSheetDefinition> sheets, float scale)
        {
            Scale = scale > 0f ? scale : DefaultScale;
            if (sheets == null)
            {
                return;
            }
            foreach (PowerSheetDefinition sheet in sheets)
            {
                if (sheet != null && !string.IsNullOrEmpty(sheet.Name))
                {
                    m_ByName[sheet.Name] = sheet;
                }
            }
        }

        /// <summary>Sucht ein Sheet per Name.</summary>
        public bool TryGet(string name, out PowerSheetDefinition sheet)
        {
            sheet = null;
            return !string.IsNullOrEmpty(name) && m_ByName.TryGetValue(name, out sheet);
        }

        /// <summary>Wie <see cref="TryGet"/>; ein unbekannter Name wird einmal gemeldet.</summary>
        public bool TryResolve(string name, out PowerSheetDefinition sheet)
        {
            if (TryGet(name, out sheet))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(name) && s_WarnedNames.Add(name))
            {
                Debug.LogWarning($"[PowerSheetCatalog] Kein Power-Sheet '{name}'.");
            }
            return false;
        }

        /// <summary>Liest <c>scale</c> aus dem Text der Einstellungs-Datei; fehlt er oder ist er &lt;= 0, gilt <see cref="DefaultScale"/>.</summary>
        public static float ScaleFromSettings(string settingsJson)
        {
            if (string.IsNullOrWhiteSpace(settingsJson))
            {
                return DefaultScale;
            }
            Settings settings = JsonConvert.DeserializeObject<Settings>(settingsJson);
            return settings != null && settings.Scale > 0f ? settings.Scale : DefaultScale;
        }

        [JsonObject(MemberSerialization.OptIn)]
        private sealed class Settings
        {
            [JsonProperty("scale")] public float Scale;
        }
    }
}
