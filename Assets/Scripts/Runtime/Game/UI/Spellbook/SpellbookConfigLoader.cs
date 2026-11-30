using Riftstorm.Core.Configuration;
using UnityEngine;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// Synchrones Lade-Utility fuer <see cref="SpellbookConfig"/> aus
    /// <c>StreamingAssets/interface/spellbook_config.json</c>. Caching delegiert
    /// an <see cref="JsonConfigFile{T}"/>, Textur-Lookups an
    /// <see cref="ConfigTextureResolver"/>.
    /// </summary>
    public static class SpellbookConfigLoader
    {
        /// <summary>Default-Unterordner in <c>StreamingAssets</c>.</summary>
        public const string DefaultSubFolder = "interface";
        /// <summary>Default-Dateiname.</summary>
        public const string DefaultFileName = "spellbook_config.json";

        private static readonly JsonConfigFile<SpellbookConfig> s_Config =
            new("SpellbookConfigLoader", DefaultFileName, DefaultSubFolder);

        /// <summary>Liefert den geladenen Config (nie <c>null</c>, Default-Fallback).</summary>
        public static SpellbookConfig Load() => s_Config.Load();

        /// <summary>Resolved einen Textur-Key ueber den TextureManager.</summary>
        public static Texture2D LoadTextureOrNull(string textureKey) =>
            ConfigTextureResolver.LoadTextureOrNull("SpellbookConfigLoader", textureKey);

        /// <summary>Setzt den Config-Cache zurueck (Tests / Editor-Reload).</summary>
        public static void ResetCacheForTesting() => s_Config.ResetCache();
    }
}
