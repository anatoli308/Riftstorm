using System.Text;
using Riftstorm.Game.Items;
using Riftstorm.Game.Progression;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// Left column of the character window: name, level and title above the animated preview,
    /// the equipment slots around it (<see cref="PaperDollLayout"/>) and the experience line and
    /// unspent stat points below.
    /// </summary>
    internal sealed class CharacterPaperDoll
    {
        private const float LineSpacing = 2f;
        private const float BlockSpacing = 8f;

        private readonly Label m_Name;
        private readonly Label m_Level;
        private readonly Label m_Experience;
        private readonly Label m_Points;
        private readonly CharacterEquipmentSlots m_Slots;
        private readonly CharacterPreviewCamera m_Preview;
        private readonly Color m_TextColor;
        private readonly Color m_AccentColor;
        private readonly StringBuilder m_Scratch = new(48);

        /// <summary>Builds the column as a child of <paramref name="parent"/>.</summary>
        /// <param name="parent">Content row of the character window.</param>
        /// <param name="overlayRoot">Full-screen root of the document; carries the drag ghost.</param>
        /// <param name="config">Layout of the character window.</param>
        /// <param name="tooltip">Tooltip overlay of the window.</param>
        public CharacterPaperDoll(VisualElement parent, VisualElement overlayRoot, CharacterConfig config, TooltipPanel tooltip)
        {
            HudWindowStyle style = config.window;
            m_TextColor = style.Text;
            m_AccentColor = style.Accent;
            float width = PaperDollLayout.Width(config.slotSize, config.slotColumnGap, config.previewWidth);

            VisualElement column = new() { name = "character-doll-column" };
            column.style.width = width;
            column.style.flexShrink = 0f;
            parent.Add(column);

            m_Name = BuildLine("character-name", config.nameFontSize, m_AccentColor);
            m_Name.style.unityFontStyleAndWeight = FontStyle.Bold;
            column.Add(m_Name);
            m_Level = BuildLine("character-level", config.progressionFontSize, m_TextColor);
            m_Level.style.marginBottom = BlockSpacing;
            column.Add(m_Level);

            VisualElement doll = new() { name = "character-doll" };
            doll.style.width = width;
            doll.style.height = PaperDollLayout.Height(config.slotSize, config.slotSpacing);
            doll.style.flexShrink = 0f;
            column.Add(doll);

            if (config.previewEnabled && config.previewWidth > 0)
            {
                Rect rect = PaperDollLayout.PreviewRect(config.slotSize, config.slotSpacing, config.slotColumnGap, config.previewWidth);
                VisualElement preview = new() { name = "character-preview" };
                preview.style.position = Position.Absolute;
                preview.style.left = rect.x;
                preview.style.top = rect.y;
                preview.style.width = rect.width;
                preview.style.height = rect.height;
                HudStyle.ApplyBorder(preview, style.SlotBorder, 1f);
                preview.pickingMode = PickingMode.Ignore;
                doll.Add(preview);
                m_Preview = new CharacterPreviewCamera(preview, config, rect.width, rect.height);
            }
            m_Slots = new CharacterEquipmentSlots(doll, overlayRoot, config, tooltip);

            m_Experience = BuildLine("character-experience", config.progressionFontSize, m_TextColor);
            m_Experience.style.marginTop = BlockSpacing;
            column.Add(m_Experience);
            m_Points = BuildLine("character-stat-points", config.progressionFontSize, m_TextColor);
            column.Add(m_Points);
        }

        /// <summary>The equipment slots of the doll.</summary>
        public CharacterEquipmentSlots Slots => m_Slots;

        /// <summary>Shows the equipment of <paramref name="player"/> and lets the preview follow it; <c>null</c> unbinds.</summary>
        public void Bind(NetworkObject player, PlayerEquipment equipment)
        {
            m_Slots.Bind(player, equipment);
            if (player != null)
            {
                m_Preview?.Follow(player.transform);
            }
        }

        /// <summary>Renders the preview only while the window is open.</summary>
        public void SetVisible(bool visible)
        {
            m_Preview?.SetRendering(visible);
            if (!visible)
            {
                m_Slots.HideTooltip();
            }
        }

        /// <summary>Releases camera and render texture of the preview.</summary>
        public void Dispose() => m_Preview?.Dispose();

        /// <summary>Shows name, level and title, experience and unspent stat points.</summary>
        /// <param name="characterName">Name of the character.</param>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        /// <param name="statsLevel">Level from the stats, used without a progression.</param>
        public void ShowProgress(string characterName, PlayerProgression progression, int statsLevel)
        {
            m_Name.text = characterName ?? string.Empty;
            bool ownerData = progression != null && progression.HasOwnerData;
            m_Level.text = ProgressionHudText.TitleAndLevel(
                progression != null ? progression.Title : string.Empty, progression != null ? progression.Level : statsLevel);
            m_Experience.text = ownerData
                ? ProgressionHudText.Experience(progression.Experience, progression.ExperienceToNextLevel)
                : string.Empty;
            int points = ownerData ? progression.UnspentStatPoints : 0;
            m_Points.text = ownerData ? ProgressionHudText.StatPoints(points) : string.Empty;
            m_Points.style.color = points > 0 ? m_AccentColor : m_TextColor;
        }

        private static Label BuildLine(string name, float fontSize, Color color)
        {
            Label label = HudWindowFrame.BuildText(string.Empty, fontSize, color);
            label.name = name;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.marginBottom = LineSpacing;
            return label;
        }
    }
}
