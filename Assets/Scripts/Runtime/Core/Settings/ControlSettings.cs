using UnityEngine;

namespace Riftstorm.Core.Settings
{
    /// <summary>How the local player steers the character.</summary>
    public enum MovementScheme
    {
        /// <summary>W, A, S, D move the character directly.</summary>
        Keyboard = 0,

        /// <summary>A right click moves the character to that point.</summary>
        Mouse = 1,
    }

    /// <summary>
    /// Control preferences of the local player. Pure service, registered by the
    /// composition root; values persist in <see cref="PlayerPrefs"/>.
    /// </summary>
    public sealed class ControlSettings
    {
        private const string MovementSchemeKey = "Riftstorm.Controls.MovementScheme";

        private MovementScheme m_MovementScheme;

        /// <summary>Loads the stored preferences; movement defaults to the keyboard scheme.</summary>
        public ControlSettings()
        {
            int stored = PlayerPrefs.GetInt(MovementSchemeKey, (int)MovementScheme.Keyboard);
            m_MovementScheme = stored == (int)MovementScheme.Mouse ? MovementScheme.Mouse : MovementScheme.Keyboard;
        }

        /// <summary>Selected movement scheme. Setting it stores the choice immediately.</summary>
        public MovementScheme MovementScheme
        {
            get => m_MovementScheme;
            set
            {
                if (m_MovementScheme == value)
                {
                    return;
                }
                m_MovementScheme = value;
                PlayerPrefs.SetInt(MovementSchemeKey, (int)value);
                PlayerPrefs.Save();
            }
        }
    }
}
