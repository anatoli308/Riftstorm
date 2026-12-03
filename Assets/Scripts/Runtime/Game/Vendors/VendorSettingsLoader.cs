using Riftstorm.Core.Configuration;
using Riftstorm.Core.Content;
using Riftstorm.Game.Npc;
using UnityEngine;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Loads <c>StreamingAssets/npc/_vendor_rules.json</c> into <see cref="VendorSettings.Current"/>
    /// before the first scene, or in the browser as soon as the boot content (every <c>_*.json</c>)
    /// is preloaded.
    /// </summary>
    public static class VendorSettingsLoader
    {
        /// <summary>File name of the vendor rules, next to the NPC templates.</summary>
        public const string FileName = "_vendor_rules.json";

        private const string LogTag = nameof(VendorSettingsLoader);

        /// <summary>Reads the file and makes it the settings of the vendor code.</summary>
        public static void Apply()
        {
            VendorSettings.Current = Load();
        }

        /// <summary>Settings from the file; the defaults when it is missing or broken.</summary>
        public static VendorSettings Load()
        {
            string json = TuningFile.ReadOrNull(NpcCatalogLoader.SubFolder, FileName, LogTag);
            if (json == null)
            {
                return VendorSettings.Default;
            }
            return VendorSettings.FromJson(json, message => Debug.LogWarning($"[{LogTag}] {FileName}: {message}"));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadWhenContentIsReady()
        {
            RuntimeContent.RunWhenReady(Apply);
        }
    }
}
