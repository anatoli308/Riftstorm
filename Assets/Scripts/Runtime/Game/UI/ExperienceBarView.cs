using Riftstorm.Game.Progression;
using Riftstorm.Game.UI.Character;
using Riftstorm.Game.UI.Spellbook;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Experience bar inside the bottom action bar: fill and text follow the local player's
    /// <see cref="PlayerProgression"/>, a hint next to the bar shows unspent stat and skill points
    /// with the key of the window that spends them, and hovering the bar shows a tooltip.
    /// Updates only on <see cref="PlayerProgression.ProgressChanged"/> and
    /// <see cref="PlayerProgression.LevelChanged"/>.
    /// </summary>
    internal sealed class ExperienceBarView
    {
        private const float MinFontSize = 9f;
        private const float FontSizePerBarHeight = 0.85f;

        // xp_bar.png is only the fill; the track keeps the empty bar visible.
        private static readonly Color s_TrackColor = new(0f, 0f, 0f, 0.55f);
        private static readonly Color s_HintShadowColor = new(0f, 0f, 0f, 0.9f);

        private readonly VisualElement m_Row;
        private readonly VisualElement m_Fill;
        private readonly Label m_Value;
        private readonly Label m_Hint;
        private readonly string m_CharacterKey;
        private readonly string m_SpellbookKey;

        private TooltipPanel m_Tooltip;
        private PlayerProgression m_Progression;

        /// <summary>Builds the bar and the hint as children of the action bar base <paramref name="bar"/>.</summary>
        /// <param name="bar">Element with the action bar base texture.</param>
        /// <param name="config">HUD layout.</param>
        /// <param name="fillTexture">Fill texture of the bar; may be <c>null</c>.</param>
        public ExperienceBarView(VisualElement bar, HudConfig config, Texture2D fillTexture)
        {
            float width = config.actionBarBottomWidth - 2f * config.actionBarBottomXpInsetX;
            float height = config.actionBarBottomXpHeight;

            m_Row = HudStyle.BuildTexturedBar("action-bar-xp", fillTexture, width, height,
                fillFromRight: false, out m_Fill, out m_Value);
            m_Row.style.left = config.actionBarBottomXpInsetX;
            m_Row.style.bottom = config.actionBarBottomXpInsetBottom;
            m_Row.style.backgroundColor = new StyleColor(s_TrackColor);
            m_Value.style.fontSize = Mathf.Max(MinFontSize, height * FontSizePerBarHeight);
            m_Row.RegisterCallback<MouseEnterEvent>(_ => ShowTooltip());
            m_Row.RegisterCallback<MouseLeaveEvent>(_ => m_Tooltip?.Hide());
            bar.Add(m_Row);

            m_Hint = new Label { name = "action-bar-xp-hint" };
            m_Hint.style.position = Position.Absolute;
            m_Hint.style.left = config.actionBarBottomXpInsetX + width + config.experienceHintGap;
            m_Hint.style.bottom = config.actionBarBottomXpInsetBottom;
            m_Hint.style.height = height;
            m_Hint.style.fontSize = config.experienceHintFontSize;
            m_Hint.style.color = new StyleColor(HudStyle.AccentGold);
            m_Hint.style.unityFontStyleAndWeight = FontStyle.Bold;
            m_Hint.style.unityTextAlign = TextAnchor.MiddleLeft;
            m_Hint.style.textShadow = new TextShadow { offset = Vector2.one, blurRadius = 1f, color = s_HintShadowColor };
            m_Hint.pickingMode = PickingMode.Ignore;
            UIFonts.Apply(m_Hint, UIFonts.Numeric);
            bar.Add(m_Hint);

            m_CharacterKey = KeyName(CharacterConfigLoader.Load().toggleBinding);
            m_SpellbookKey = KeyName(SpellbookConfigLoader.Load().toggleBinding);
            Refresh();
        }

        /// <summary>Tooltip overlay the bar uses on hover.</summary>
        /// <param name="tooltip">Shared tooltip of the action bar.</param>
        public void SetTooltip(TooltipPanel tooltip)
        {
            m_Tooltip = tooltip;
        }

        /// <summary>Follows <paramref name="progression"/> from now on; <c>null</c> empties the bar.</summary>
        /// <param name="progression">Progression of the local player.</param>
        public void Bind(PlayerProgression progression)
        {
            Unbind();
            m_Progression = progression;
            if (m_Progression != null)
            {
                m_Progression.ProgressChanged += Refresh;
                m_Progression.LevelChanged += OnLevelChanged;
            }
            Refresh();
        }

        /// <summary>Stops following the bound progression.</summary>
        public void Unbind()
        {
            if (m_Progression != null)
            {
                m_Progression.ProgressChanged -= Refresh;
                m_Progression.LevelChanged -= OnLevelChanged;
                m_Progression = null;
            }
        }

        private void OnLevelChanged(int level) => Refresh();

        /// <summary>True once experience and points of the bound player are known on this peer.</summary>
        private bool HasData => m_Progression != null && m_Progression.HasOwnerData;

        /// <summary>Writes fill, text and points hint from the bound progression; empty without data.</summary>
        private void Refresh()
        {
            if (!HasData)
            {
                m_Fill.style.width = new StyleLength(new Length(0f, LengthUnit.Percent));
                m_Value.text = string.Empty;
                m_Hint.style.display = DisplayStyle.None;
                return;
            }
            int experience = m_Progression.Experience;
            int toNextLevel = m_Progression.ExperienceToNextLevel;
            float percent = ProgressionHudText.ExperienceFill(experience, toNextLevel) * 100f;
            m_Fill.style.width = new StyleLength(new Length(percent, LengthUnit.Percent));
            m_Value.text = ProgressionHudText.ExperienceBar(m_Progression.Level, experience, toNextLevel);

            string hint = ProgressionHudText.UnspentPointsHint(
                m_Progression.UnspentStatPoints, m_Progression.UnspentSkillPoints, m_CharacterKey, m_SpellbookKey);
            m_Hint.text = hint;
            m_Hint.style.display = hint.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shows class, level, title, experience and unspent points above the bar.</summary>
        private void ShowTooltip()
        {
            if (m_Tooltip == null || !HasData)
            {
                return;
            }
            int statPoints = m_Progression.UnspentStatPoints;
            int skillPoints = m_Progression.UnspentSkillPoints;
            string description = ProgressionHudText.Experience(m_Progression.Experience, m_Progression.ExperienceToNextLevel);
            if (statPoints > 0)
            {
                description += $"\n{ProgressionHudText.StatPoints(statPoints)} (character window, {m_CharacterKey})";
            }
            if (skillPoints > 0)
            {
                description += $"\n{ProgressionHudText.SkillPoints(skillPoints)} (spellbook, {m_SpellbookKey})";
            }
            m_Tooltip.Show(
                ProgressionHudText.ClassAndLevel(m_Progression.ClassName, m_Progression.Level),
                m_Progression.Title,
                description,
                m_Row.worldBound,
                TooltipPlacement.Above);
        }

        /// <summary>Display name of the key of an Input System binding path, e.g. <c>C</c>.</summary>
        private static string KeyName(string bindingPath)
        {
            return InputControlPath.ToHumanReadableString(
                bindingPath, InputControlPath.HumanReadableStringOptions.OmitDevice);
        }
    }
}
