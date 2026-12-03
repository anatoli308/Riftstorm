using Riftstorm.Game.Combat;
using Riftstorm.Game.Pvp;
using Riftstorm.Gameplay.Pvp;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Pvp
{
    /// <summary>
    /// PvP marker of a unit frame: a skull next to the name of a flagged player and the tone of
    /// the name. It follows <see cref="PlayerPvp.ModeChanged"/> of the bound unit; only the
    /// hardcore skull runs a timer, for its pulse.
    /// </summary>
    internal sealed class PvpFrameMarker
    {
        private const long PulseIntervalMs = 80;

        private readonly VisualElement m_Skull;
        private readonly Label m_Name;
        private readonly bool m_RightAligned;
        private readonly float m_NameInset;
        private readonly float m_Shift;
        private readonly Color m_DefaultNameColor;
        private readonly IVisualElementScheduledItem m_Pulse;

        private UnitStats m_Unit;
        private PlayerPvp m_Pvp;

        /// <summary>Adds the hidden skull to <paramref name="frame"/> at the start of the name line.</summary>
        /// <param name="frame">Unit frame that carries the name label.</param>
        /// <param name="nameLabel">Absolutely placed name label.</param>
        /// <param name="nameInset">Distance of the name to its side of the frame.</param>
        /// <param name="nameTop">Top of the name line.</param>
        /// <param name="rightAligned">True when the name is anchored to the right side (target frame).</param>
        /// <param name="config">HUD config with the skull size.</param>
        public PvpFrameMarker(VisualElement frame, Label nameLabel, float nameInset, float nameTop, bool rightAligned, HudConfig config)
        {
            m_Name = nameLabel;
            m_RightAligned = rightAligned;
            m_NameInset = nameInset;
            m_Shift = config.pvpFrameSkullSize + config.pvpFrameSkullGap;
            m_DefaultNameColor = Color.white;

            m_Skull = new VisualElement { name = "pvp-skull" };
            m_Skull.style.position = Position.Absolute;
            m_Skull.style.width = config.pvpFrameSkullSize;
            m_Skull.style.height = config.pvpFrameSkullSize;
            m_Skull.style.top = nameTop;
            if (rightAligned)
            {
                m_Skull.style.right = nameInset;
            }
            else
            {
                m_Skull.style.left = nameInset;
            }
            m_Skull.pickingMode = PickingMode.Ignore;
            m_Skull.style.display = DisplayStyle.None;
            frame.Add(m_Skull);

            m_Pulse = m_Skull.schedule.Execute(Pulse).Every(PulseIntervalMs);
            m_Pulse.Pause();
        }

        /// <summary>Shows the marker of <paramref name="unit"/> and follows its mode; an NPC or <c>null</c> shows none.</summary>
        /// <param name="unit">Unit shown by the frame.</param>
        public void Bind(UnitStats unit)
        {
            Unbind();
            m_Unit = unit;
            m_Pvp = unit != null ? unit.Pvp : null;
            if (m_Pvp != null)
            {
                m_Pvp.ModeChanged += OnModeChanged;
            }
            Apply();
        }

        /// <summary>Stops following the unit and hides the marker.</summary>
        public void Unbind()
        {
            if (m_Pvp != null)
            {
                m_Pvp.ModeChanged -= OnModeChanged;
            }
            m_Pvp = null;
            m_Unit = null;
            Apply();
        }

        private void OnModeChanged(PvpMode mode) => Apply();

        private void Apply()
        {
            PvpMode mode = m_Pvp != null ? m_Pvp.Mode : PvpMode.None;
            Texture2D skull = PvpMarkerStyle.Skull(mode);
            bool shown = skull != null;
            m_Skull.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            m_Skull.style.backgroundImage = shown ? new StyleBackground(skull) : new StyleBackground(StyleKeyword.None);
            m_Skull.style.unityBackgroundImageTintColor = Color.white;

            float inset = shown ? m_NameInset + m_Shift : m_NameInset;
            if (m_RightAligned)
            {
                m_Name.style.right = inset;
            }
            else
            {
                m_Name.style.left = inset;
            }
            PvpNameTone tone = PvpHudText.NameTone(PvpMarkerStyle.LocalViewer(), m_Unit, mode);
            m_Name.style.color = PvpMarkerStyle.NameColor(tone, m_DefaultNameColor);

            if (mode == PvpMode.Hardcore && shown)
            {
                m_Pulse.Resume();
            }
            else
            {
                m_Pulse.Pause();
            }
        }

        private void Pulse()
        {
            m_Skull.style.unityBackgroundImageTintColor = PvpMarkerStyle.HardcoreTint(Time.unscaledTime);
        }
    }
}
