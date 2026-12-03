using Riftstorm.Game.Combat;
using Riftstorm.Game.Pvp;
using Riftstorm.Game.UI;
using Riftstorm.Game.UI.Pvp;
using Riftstorm.Gameplay.Pvp;
using UnityEngine;

namespace Riftstorm.Game.Player
{
    /// <summary>
    /// PvP part of a <see cref="UnitNameTag"/>: the colour of the name (attackable player, hardcore
    /// player) and the skull left of it. NPCs and unflagged players get neither. Works on values
    /// read at draw time and caches the text width, so drawing allocates nothing.
    /// </summary>
    internal sealed class NameTagPvpMarker
    {
        private const float GlowOffset = 1f;
        private const float GlowAlpha = 0.55f;

        private readonly UnitStats m_Stats;
        private readonly GUIContent m_Content = new();
        private float m_TextWidth;
        private int m_MeasuredFontSize;

        /// <summary>Creates the marker of the unit with these stats; <c>null</c> stats never show a marker.</summary>
        /// <param name="stats">Stats of the unit the name tag belongs to.</param>
        public NameTagPvpMarker(UnitStats stats)
        {
            m_Stats = stats;
        }

        /// <summary>Colour of the name for the local player.</summary>
        /// <param name="fallback">Colour of a name without PvP meaning.</param>
        public Color NameColor(Color fallback)
        {
            PlayerPvp pvp = m_Stats != null ? m_Stats.Pvp : null;
            if (pvp == null)
            {
                return fallback;
            }
            PvpNameTone tone = PvpHudText.NameTone(PvpMarkerStyle.LocalViewer(), m_Stats, pvp.Mode);
            return PvpMarkerStyle.NameColor(tone, fallback);
        }

        /// <summary>Draws the skull left of the centred name text; does nothing for NPCs and unflagged players.</summary>
        /// <param name="nameRect">Rect the name was drawn in.</param>
        /// <param name="name">Name text.</param>
        /// <param name="style">Style the name was drawn with.</param>
        /// <param name="scale">HUD scale factor.</param>
        public void Draw(Rect nameRect, string name, GUIStyle style, float scale)
        {
            PlayerPvp pvp = m_Stats != null ? m_Stats.Pvp : null;
            if (pvp == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            PvpMode mode = pvp.Mode;
            Texture2D skull = PvpMarkerStyle.Skull(mode);
            if (skull == null)
            {
                return;
            }
            NameTagConfig config = NameTagConfigLoader.Load();
            float size = config.pvpSkullSize * scale;
            float x = nameRect.center.x - MeasureWidth(name, style) * 0.5f - config.pvpSkullGap * scale - size;
            Rect rect = new(x, nameRect.y + (nameRect.height - size) * 0.5f, size, size);

            Color previous = GUI.color;
            if (mode == PvpMode.Hardcore)
            {
                Color glow = PvpMarkerStyle.Glow;
                glow.a = GlowAlpha;
                GUI.color = glow;
                float offset = GlowOffset * scale;
                GUI.DrawTexture(new Rect(rect.x - offset, rect.y, rect.width, rect.height), skull);
                GUI.DrawTexture(new Rect(rect.x + offset, rect.y, rect.width, rect.height), skull);
                GUI.DrawTexture(new Rect(rect.x, rect.y - offset, rect.width, rect.height), skull);
                GUI.DrawTexture(new Rect(rect.x, rect.y + offset, rect.width, rect.height), skull);
                GUI.color = PvpMarkerStyle.HardcoreTint(Time.unscaledTime);
            }
            GUI.DrawTexture(rect, skull);
            GUI.color = previous;
        }

        private float MeasureWidth(string name, GUIStyle style)
        {
            if (m_Content.text != name || m_MeasuredFontSize != style.fontSize)
            {
                m_Content.text = name;
                m_MeasuredFontSize = style.fontSize;
                m_TextWidth = style.CalcSize(m_Content).x;
            }
            return m_TextWidth;
        }
    }
}
