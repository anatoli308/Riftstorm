using UnityEngine;

namespace Riftstorm.Core.Settings
{
    /// <summary>
    /// Display preferences of the local player. Pure service, registered by the
    /// composition root; values persist in <see cref="PlayerPrefs"/>.
    /// </summary>
    public sealed class DisplaySettings
    {
        private const string WeatherEffectsKey = "Riftstorm.Display.WeatherEffects";
        private const string RightActionBarKey = "Riftstorm.Display.RightActionBar";

        private bool m_WeatherEffects;
        private bool m_ShowRightActionBar;

        /// <summary>Loads the stored preferences; weather effects and the right action bar default to on.</summary>
        public DisplaySettings()
        {
            m_WeatherEffects = PlayerPrefs.GetInt(WeatherEffectsKey, 1) != 0;
            m_ShowRightActionBar = PlayerPrefs.GetInt(RightActionBarKey, 1) != 0;
        }

        /// <summary>
        /// Whether the vertical action bar at the right screen edge is shown. Its slots keep their
        /// content and keys while hidden. Setting it stores the choice immediately.
        /// </summary>
        public bool ShowRightActionBar
        {
            get => m_ShowRightActionBar;
            set
            {
                if (m_ShowRightActionBar == value)
                {
                    return;
                }
                m_ShowRightActionBar = value;
                PlayerPrefs.SetInt(RightActionBarKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Whether the parallax and weather layers of a map are drawn. Setting it stores the choice
        /// immediately.
        /// </summary>
        public bool WeatherEffects
        {
            get => m_WeatherEffects;
            set
            {
                if (m_WeatherEffects == value)
                {
                    return;
                }
                m_WeatherEffects = value;
                PlayerPrefs.SetInt(WeatherEffectsKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
