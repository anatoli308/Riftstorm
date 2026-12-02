using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.UI.Menu
{
    /// <summary>
    /// Layout of the in-game menu and its pages. Source:
    /// <c>StreamingAssets/interface/gamemenu_config.json</c>; missing keys keep these defaults.
    /// </summary>
    [Serializable]
    public sealed class GameMenuConfig
    {
        /// <summary>Opacity of the black layer behind the menu.</summary>
        public float dimOpacity = 0.55f;
        /// <summary>Inner padding of every menu panel.</summary>
        public float padding = 18f;
        /// <summary>Font size of a panel title.</summary>
        public float titleFontSize = 22f;
        /// <summary>Font size of button texts.</summary>
        public float buttonFontSize = 15f;
        /// <summary>Font size of row labels, category headers and hints.</summary>
        public float rowFontSize = 14f;

        /// <summary>Width of the main menu panel.</summary>
        public float mainWidth = 280f;
        /// <summary>Height of a main menu button.</summary>
        public float mainButtonHeight = 38f;
        /// <summary>Vertical gap between main menu buttons.</summary>
        public float mainButtonSpacing = 10f;

        /// <summary>Width of the options panel.</summary>
        public float optionsWidth = 480f;
        /// <summary>Height of an option row.</summary>
        public float optionRowHeight = 34f;
        /// <summary>Width of one choice button of an option row.</summary>
        public float optionChoiceWidth = 110f;

        /// <summary>Width of the key bindings panel.</summary>
        public float keyBindingsWidth = 760f;
        /// <summary>Height of the scrolling list of the key bindings panel.</summary>
        public float keyBindingsListHeight = 460f;
        /// <summary>Height of one action row.</summary>
        public float bindingRowHeight = 28f;
        /// <summary>Width of a binding button.</summary>
        public float bindingButtonWidth = 130f;
        /// <summary>Seconds a row shows "Was bound to ...".</summary>
        public float conflictMessageSeconds = 4f;

        /// <summary>Width of the confirm dialog.</summary>
        public float confirmWidth = 340f;
        /// <summary>Width of a button below a page or in the confirm dialog.</summary>
        public float footerButtonWidth = 150f;
        /// <summary>Height of a button below a page or in the confirm dialog.</summary>
        public float footerButtonHeight = 32f;
    }

    /// <summary>
    /// Synchronous loader of <see cref="GameMenuConfig"/> from
    /// <c>StreamingAssets/interface/gamemenu_config.json</c>; caching is done by <see cref="JsonConfigFile{T}"/>.
    /// </summary>
    public static class GameMenuConfigLoader
    {
        /// <summary>Sub folder below <c>StreamingAssets</c>.</summary>
        public const string DefaultSubFolder = "interface";
        /// <summary>File name.</summary>
        public const string DefaultFileName = "gamemenu_config.json";

        private static readonly JsonConfigFile<GameMenuConfig> s_Config =
            new("GameMenuConfigLoader", DefaultFileName, DefaultSubFolder);

        /// <summary>The loaded config; never <c>null</c>, defaults when the file is missing.</summary>
        public static GameMenuConfig Load() => s_Config.Load();

        /// <summary>Drops the cached config (tests, editor reload).</summary>
        public static void ResetCacheForTesting() => s_Config.ResetCache();
    }
}
