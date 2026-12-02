using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Riftstorm.Core.Configuration;
using Riftstorm.Game.World;

namespace Riftstorm.Game.Parallax
{
    /// <summary>
    /// Loads <see cref="ParallaxConfig"/> from <c>StreamingAssets/maps/parallax.json</c> once per
    /// process (same pattern as <c>LootConfigLoader</c>).
    /// </summary>
    public static class ParallaxConfigLoader
    {
        /// <summary>File name of the config below <c>StreamingAssets/maps</c>.</summary>
        public const string FileName = "parallax.json";

        private static readonly JsonConfigFile<ParallaxConfig> s_Config = new(
            nameof(ParallaxConfigLoader), FileName, MapNames.SubFolder, CreateSettings());

        /// <summary>The loaded config, or an empty one when the file is missing or broken; never <c>null</c>.</summary>
        public static ParallaxConfig Load() => s_Config.Load();

        /// <summary>Returns the set the map with the given id shows, or <c>null</c>.</summary>
        /// <param name="mapId">Value of <see cref="WorldMap.MapId"/>.</param>
        public static ParallaxSet FindSetForMap(int mapId) => Load().FindSetForMap(MapNames.Find(mapId));

        /// <summary>Reads the file again on the next <see cref="Load"/>. For tests.</summary>
        public static void ResetCacheForTesting() => s_Config.ResetCache();

        /// <summary>Reads a config from JSON text the way the file is read.</summary>
        /// <param name="json">Content of a <c>parallax.json</c>.</param>
        public static ParallaxConfig Parse(string json)
        {
            return JsonConvert.DeserializeObject<ParallaxConfig>(json, CreateSettings()) ?? new ParallaxConfig();
        }

        /// <summary>Serializer settings of the file: depths are written as text.</summary>
        private static JsonSerializerSettings CreateSettings()
        {
            JsonSerializerSettings settings = new();
            settings.Converters.Add(new StringEnumConverter());
            return settings;
        }
    }
}
