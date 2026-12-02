using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Runtime-Lookup für Animations-Definitionen (per Name).
    /// Befüllt vom <see cref="SpellAnimationCatalogLoader"/>; konsumiert vom
    /// Visual-Player (z. B. <c>WorldSpellAnimation</c>) und vom
    /// <see cref="SpellVisualCatalog"/>.
    /// </summary>
    public sealed class SpellAnimationCatalog
    {
        private static readonly HashSet<string> s_WarnedNames = new();

        private readonly Dictionary<string, SpellAnimationDefinition> m_ByName;

        /// <summary>Anzahl geladener Animationen.</summary>
        public int Count => m_ByName.Count;

        /// <summary>Alle Animationen (read-only).</summary>
        public IReadOnlyCollection<SpellAnimationDefinition> All => m_ByName.Values;

        /// <summary>FLARE-Power-Sheets, die ein Kit mit <c>power:&lt;name&gt;</c> nennt; nie <c>null</c>.</summary>
        public PowerSheetCatalog PowerSheets { get; }

        /// <summary>
        /// Erzeugt einen Katalog aus einer Sammlung geladener Definitionen.
        /// Einträge ohne <see cref="SpellAnimationDefinition.Name"/> werden verworfen.
        /// </summary>
        /// <param name="definitions">Animationen (<c>.sa</c>-Portierungen).</param>
        /// <param name="powerSheets">Power-Sheets; <c>null</c> = keine.</param>
        public SpellAnimationCatalog(IEnumerable<SpellAnimationDefinition> definitions, PowerSheetCatalog powerSheets = null)
        {
            PowerSheets = powerSheets ?? PowerSheetCatalog.Empty;
            m_ByName = new Dictionary<string, SpellAnimationDefinition>();
            if (definitions == null)
            {
                return;
            }
            foreach (SpellAnimationDefinition def in definitions)
            {
                if (def == null || string.IsNullOrEmpty(def.Name))
                {
                    continue;
                }
                m_ByName[def.Name] = def;
            }
        }

        /// <summary>Sucht eine Animation per Name. Liefert <c>false</c>, wenn unbekannt.</summary>
        public bool TryGet(string name, out SpellAnimationDefinition def)
        {
            if (string.IsNullOrEmpty(name))
            {
                def = null;
                return false;
            }
            return m_ByName.TryGetValue(name, out def);
        }

        /// <summary>
        /// Sucht die Animation zu einem Kit-Namen. Varianten ohne eigene Datei
        /// (siehe <see cref="SpellAnimationNames.StripVariantSuffix"/>) fallen auf ihre
        /// Basis-Animation zurueck. Nicht aufloesbare Namen werden einmal gemeldet.
        /// </summary>
        public bool TryResolve(string name, out SpellAnimationDefinition def)
        {
            if (TryGet(name, out def) && def != null)
            {
                return true;
            }
            string baseName = SpellAnimationNames.StripVariantSuffix(name);
            if (baseName != null && TryGet(baseName, out def) && def != null)
            {
                return true;
            }
            if (!string.IsNullOrEmpty(name) && s_WarnedNames.Add(name))
            {
                Debug.LogWarning($"[SpellAnimationCatalog] Keine Animation fuer Kit-Sprite '{name}'.");
            }
            def = null;
            return false;
        }

        /// <summary>Liefert die Animation oder <c>null</c>, falls der Name unbekannt ist.</summary>
        public SpellAnimationDefinition Get(string name)
        {
            return TryGet(name, out SpellAnimationDefinition d) ? d : null;
        }
    }
}
