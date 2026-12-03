using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>Loads <see cref="VendorWindowConfig"/> once from <c>StreamingAssets/interface/vendor_config.json</c>.</summary>
    public static class VendorWindowConfigLoader
    {
        /// <summary>File name of the config.</summary>
        public const string FileName = "vendor_config.json";

        private static readonly JsonConfigFile<VendorWindowConfig> s_Config = new(nameof(VendorWindowConfigLoader), FileName);

        /// <summary>The loaded config; the defaults when the file is missing or broken.</summary>
        public static VendorWindowConfig Load() => s_Config.Load();

        /// <summary>Forgets the cached config (tests, editor reload).</summary>
        public static void ResetCacheForTesting() => s_Config.ResetCache();
    }
}
