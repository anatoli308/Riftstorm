using System;
using Riftstorm.Core.Configuration;
using UnityEngine;

namespace Riftstorm.Game.UI.Social
{
    /// <summary>
    /// Layout of the social window. Source: <c>StreamingAssets/interface/social_config.json</c>;
    /// missing keys keep these defaults, unknown keys are ignored.
    /// </summary>
    [Serializable]
    public sealed class SocialWindowConfig
    {
        /// <summary>Distance of the window from the left screen edge.</summary>
        public float anchorLeft = 840f;
        /// <summary>Distance of the window from the top screen edge.</summary>
        public float anchorTop = 130f;
        /// <summary>Frame, title bar and colours of the window.</summary>
        public HudWindowStyle window = new();

        /// <summary>Width of the list including its scroller.</summary>
        public float listWidth = 430f;
        /// <summary>Height of the list; more players scroll.</summary>
        public float listHeight = 360f;
        /// <summary>Height of one player row.</summary>
        public float rowHeight = 24f;
        /// <summary>Font size of the rows.</summary>
        public float rowFontSize = 14f;
        /// <summary>Edge length of the PvP skull in front of a name; the space stays reserved without a skull.</summary>
        public float markerSize = 16f;
        /// <summary>Distance between the columns of a row.</summary>
        public float columnSpacing = 8f;
        /// <summary>Width of the level column.</summary>
        public float levelWidth = 70f;
        /// <summary>Width of the map column.</summary>
        public float mapWidth = 140f;

        /// <summary>Font size of the count lines above the list.</summary>
        public float countFontSize = 15f;
        /// <summary>Distance between the count lines and the list.</summary>
        public float countSpacing = 8f;

        /// <summary>Seconds between two roster requests while the window is open.</summary>
        public float refreshSeconds = 5f;
        /// <summary>Seconds between two questions to the account service while the window is open.</summary>
        public float globalRefreshSeconds = 30f;

        /// <summary>Background of the selected row (<c>#RRGGBB</c> or <c>#RRGGBBAA</c>).</summary>
        public string selectedRowColor = "#5C4714F2";
        /// <summary>Name colour of a game master.</summary>
        public string gmNameColor = "#66CCFF";

        /// <summary>Background of the selected row.</summary>
        public Color SelectedRow => HudWindowStyle.Parse(selectedRowColor, HudStyle.ButtonHover);

        /// <summary>Name colour of a game master.</summary>
        public Color GmName => HudWindowStyle.Parse(gmNameColor, Color.cyan);
    }

    /// <summary>Loads <see cref="SocialWindowConfig"/> once from <c>StreamingAssets/interface/social_config.json</c>.</summary>
    public static class SocialWindowConfigLoader
    {
        /// <summary>File name of the config.</summary>
        public const string FileName = "social_config.json";

        private static readonly JsonConfigFile<SocialWindowConfig> s_Config = new(nameof(SocialWindowConfigLoader), FileName);

        /// <summary>The loaded config; the defaults when the file is missing or broken.</summary>
        public static SocialWindowConfig Load() => s_Config.Load();

        /// <summary>Forgets the cached config (tests, editor reload).</summary>
        public static void ResetCacheForTesting() => s_Config.ResetCache();
    }
}
