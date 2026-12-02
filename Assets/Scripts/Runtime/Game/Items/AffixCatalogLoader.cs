using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Lazy-static Cache fuer den D2-Affix-Katalog aus
    /// <c>StreamingAssets/items/_affixes.json</c> (Export, unveraendert) plus
    /// der Riftstorm-Ergaenzung <c>_affixes_riftstorm.json</c>, deren Eintraege
    /// per Key hinzukommen oder ersetzen (Entries ab <see cref="RiftstormFirstEntry"/>).
    /// <para>
    /// Die Datei ist ein <c>Dictionary&lt;string entryId, ItemAffix&gt;</c>
    /// (Source-Parity). Beim Laden wird der String-Key in den
    /// <see cref="ItemAffix.Entry"/>-Int promovieret und nach Prefix
    /// (<c>name_single_noun == 0</c>) bzw. Suffix (<c>name_single_noun == 1</c>)
    /// in zwei Buckets aufgeteilt. Damit kann <c>ItemRoller</c> deterministisch
    /// Affixe per Index in den Buckets ziehen.
    /// </para>
    /// <para>
    /// Konsumenten greifen ausschliesslich ueber diesen Loader zu — das
    /// Schema selbst (siehe <see cref="ItemAffix"/>) bleibt pure Daten ohne
    /// Unity-Dependencies, damit es auch dedicated-server-tauglich ist.
    /// </para>
    /// </summary>
    public static class AffixCatalogLoader
    {
        private const string LogTag = "AffixCatalogLoader";
        private const string SubFolder = "items";
        private const string AffixesFileName = "_affixes.json";

        /// <summary>File name of the Riftstorm affixes that are merged over the exported catalog.</summary>
        public const string OverlayFileName = "_affixes_riftstorm.json";

        /// <summary>First entry reserved for Riftstorm affixes; the export stays below it.</summary>
        public const int RiftstormFirstEntry = 100000;

        private static Dictionary<int, ItemAffix> s_Affixes;
        private static List<int> s_PrefixIds;
        private static List<int> s_SuffixIds;
        private static readonly Dictionary<int, AffixPool> s_Pools = new();
        private static bool s_LoadAttempted;

        /// <summary>Alle geladenen Affixe nach Entry-Id (int).</summary>
        public static IReadOnlyDictionary<int, ItemAffix> Affixes
        {
            get
            {
                EnsureLoaded();
                return s_Affixes;
            }
        }

        /// <summary>Pool aller Prefix-Affix-Ids (<c>name_single_noun == 0</c>).</summary>
        public static IReadOnlyList<int> PrefixIds
        {
            get
            {
                EnsureLoaded();
                return s_PrefixIds;
            }
        }

        /// <summary>Pool aller Suffix-Affix-Ids (<c>name_single_noun == 1</c>).</summary>
        public static IReadOnlyList<int> SuffixIds
        {
            get
            {
                EnsureLoaded();
                return s_SuffixIds;
            }
        }

        /// <summary>Versucht einen Affix per Entry-Id zu holen.</summary>
        public static bool TryGetAffix(int entry, out ItemAffix affix)
        {
            EnsureLoaded();
            return s_Affixes.TryGetValue(entry, out affix);
        }

        /// <summary>
        /// Families an item of <paramref name="itemLevel"/> can roll; levels outside the catalog's
        /// bands use the nearest band. Built once per level.
        /// </summary>
        /// <param name="itemLevel">Level of the item.</param>
        public static AffixPool PoolFor(int itemLevel)
        {
            EnsureLoaded();
            int level = AffixPool.ClampLevel(s_Affixes.Values, itemLevel);
            if (!s_Pools.TryGetValue(level, out AffixPool pool))
            {
                pool = AffixPool.Build(s_Affixes.Values, level);
                s_Pools.Add(level, pool);
            }
            return pool;
        }

        /// <summary>Affix catalog from the text of an affix file (<c>{ "entry": { ... } }</c>); empty for <c>null</c>.</summary>
        /// <param name="json">Text of <c>_affixes.json</c> or of the overlay.</param>
        public static Dictionary<int, ItemAffix> Parse(string json)
        {
            Dictionary<string, ItemAffix> raw = string.IsNullOrWhiteSpace(json)
                ? null
                : JsonConvert.DeserializeObject<Dictionary<string, ItemAffix>>(json);
            Dictionary<int, ItemAffix> result = new(raw?.Count ?? 0);
            if (raw == null)
            {
                return result;
            }
            foreach (KeyValuePair<string, ItemAffix> kv in raw)
            {
                ItemAffix affix = kv.Value;
                // Keys mit '_' sind Kommentare.
                if (affix == null || kv.Key.StartsWith("_", System.StringComparison.Ordinal))
                {
                    continue;
                }
                if (affix.Entry <= 0 && int.TryParse(kv.Key, out int parsed))
                {
                    affix.Entry = parsed;
                }
                if (affix.Entry > 0)
                {
                    result[affix.Entry] = affix;
                }
            }
            return result;
        }

        /// <summary>Adds the entries of <paramref name="overlay"/> to <paramref name="catalog"/>; an existing entry is replaced.</summary>
        /// <param name="catalog">Catalog to change.</param>
        /// <param name="overlay">Entries that win.</param>
        public static void MergeOverlay(Dictionary<int, ItemAffix> catalog, Dictionary<int, ItemAffix> overlay)
        {
            foreach (KeyValuePair<int, ItemAffix> kv in overlay)
            {
                catalog[kv.Key] = kv.Value;
            }
        }

        /// <summary>Setzt den Cache zurueck. Fuer Tests oder Editor-Reload.</summary>
        public static void ResetCacheForTesting()
        {
            s_Affixes = null;
            s_PrefixIds = null;
            s_SuffixIds = null;
            s_Pools.Clear();
            s_LoadAttempted = false;
        }

        // ---- Internals --------------------------------------------------

        private static void EnsureLoaded()
        {
            if (s_LoadAttempted)
            {
                return;
            }
            s_LoadAttempted = true;

            string folder = Path.Combine(Application.streamingAssetsPath, SubFolder);
            s_Pools.Clear();
            s_Affixes = LoadDictionary(Path.Combine(folder, AffixesFileName));
            MergeOverlay(s_Affixes, LoadDictionary(Path.Combine(folder, OverlayFileName)));
            BuildBuckets(s_Affixes, out s_PrefixIds, out s_SuffixIds);
        }

        /// <summary>Laedt ein Affix-Dictionary (Key=String EntryId); leer, wenn die Datei fehlt oder kaputt ist.</summary>
        private static Dictionary<int, ItemAffix> LoadDictionary(string path)
        {
            if (!RuntimeContent.FileExists(path))
            {
                Debug.LogWarning($"[{LogTag}] Datei fehlt: {path}");
                return new Dictionary<int, ItemAffix>();
            }

            try
            {
                Dictionary<int, ItemAffix> result = Parse(RuntimeContent.ReadAllText(path));
                Debug.Log($"[{LogTag}] {result.Count} Affixe geladen aus {path}");
                return result;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[{LogTag}] Fehler beim Laden von {path}: {ex.Message}");
                return new Dictionary<int, ItemAffix>();
            }
        }

        /// <summary>Teilt den Katalog in Prefix- und Suffix-Pools auf (sortiert nach Entry).</summary>
        private static void BuildBuckets(
            Dictionary<int, ItemAffix> affixes,
            out List<int> prefixes,
            out List<int> suffixes)
        {
            prefixes = new List<int>();
            suffixes = new List<int>();
            if (affixes == null || affixes.Count == 0)
            {
                return;
            }
            foreach (KeyValuePair<int, ItemAffix> kv in affixes)
            {
                ItemAffix a = kv.Value;
                if (a.IsPrefix)
                {
                    prefixes.Add(kv.Key);
                }
                else if (a.IsSuffix)
                {
                    suffixes.Add(kv.Key);
                }
            }
            prefixes.Sort();
            suffixes.Sort();
        }
    }
}
