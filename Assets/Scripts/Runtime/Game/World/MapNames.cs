using System;
using System.Collections.Generic;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// Names of the maps by id, from <c>StreamingAssets/maps/maps.json</c>. Data files name a map,
    /// a <see cref="WorldMap"/> in the scene only knows its id.
    /// </summary>
    public static class MapNames
    {
        /// <summary>Folder of the map source data below <c>StreamingAssets</c>.</summary>
        public const string SubFolder = "maps";

        /// <summary>File name of the map list.</summary>
        public const string FileName = "maps.json";

        private static readonly JsonConfigFile<List<Entry>> s_List = new(nameof(MapNames), FileName, SubFolder);

        /// <summary>Every map of the list; empty when the file is missing.</summary>
        public static IReadOnlyList<Entry> All => s_List.Load();

        /// <summary>Returns the name of a map, or <c>null</c> for an id the list does not have.</summary>
        /// <param name="mapId">Value of <see cref="WorldMap.MapId"/>.</param>
        public static string Find(int mapId)
        {
            List<Entry> entries = s_List.Load();
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].id == mapId)
                {
                    return entries[index].name;
                }
            }
            return null;
        }

        /// <summary>Reads the file again on the next <see cref="Find"/>. For tests.</summary>
        public static void ResetCacheForTesting() => s_List.ResetCache();

        /// <summary>Row of the map list; further keys of the file are not needed at runtime.</summary>
        [Serializable]
        public sealed class Entry
        {
            /// <summary>Id of the map.</summary>
            public int id;

            /// <summary>Name of the map; also the stem of its source file and prefab.</summary>
            public string name;
        }
    }
}
