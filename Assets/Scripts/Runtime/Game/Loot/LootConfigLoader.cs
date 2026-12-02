using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Loads <see cref="LootConfig"/> from <c>StreamingAssets/interface/loot_config.json</c> once per
    /// process (same pattern as <c>NameTagConfigLoader</c>).
    /// </summary>
    public static class LootConfigLoader
    {
        /// <summary>File name of the config below <c>StreamingAssets/interface</c>.</summary>
        public const string FileName = "loot_config.json";

        private static readonly JsonConfigFile<LootConfig> s_Config = new(nameof(LootConfigLoader), FileName);

        /// <summary>The loaded config, or the defaults when the file is missing or broken; never <c>null</c>.</summary>
        public static LootConfig Load() => s_Config.Load();

        /// <summary>Reads the file again on the next <see cref="Load"/>. For tests.</summary>
        public static void ResetCacheForTesting() => s_Config.ResetCache();
    }
}
