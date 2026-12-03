using System;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// One ability in the spellbook: the icon slot, below it the rank of a known ability or a
    /// "Learn" button for an unknown one, and a "+" button in the icon corner for an ability with
    /// ranks. An unknown ability has a greyed icon. The buttons are enabled only while the
    /// matching check of <see cref="PlayerProgression"/> allows the action.
    /// </summary>
    internal sealed class SpellbookEntryView
    {
        private const string LearnText = "Learn";
        private const string RaiseRankText = "+";

        private static readonly Color s_RankTextColor = new(0.95f, 0.92f, 0.70f, 1f);

        private readonly VisualElement m_Icon;
        private readonly Label m_RankLabel;
        private readonly Label m_LearnButton;
        private readonly Label m_RankButton;

        /// <summary>Builds the entry; the caller adds <see cref="Root"/> to its grid.</summary>
        /// <param name="spell">Ability the entry shows.</param>
        /// <param name="config">Layout of the spellbook.</param>
        /// <param name="idleFrame">Slot frame at rest; may be <c>null</c>.</param>
        /// <param name="hoverFrame">Slot frame under the pointer; may be <c>null</c>.</param>
        /// <param name="pressFrame">Slot frame while pressed; may be <c>null</c>.</param>
        /// <param name="onLearn">Called when "Learn" is clicked.</param>
        /// <param name="onRaiseRank">Called when "+" is clicked.</param>
        public SpellbookEntryView(SpellTemplate spell, SpellbookConfig config,
            Texture2D idleFrame, Texture2D hoverFrame, Texture2D pressFrame,
            Action<SpellTemplate> onLearn, Action<SpellTemplate> onRaiseRank)
        {
            Spell = spell;

            Root = new VisualElement { name = "spellbook-entry" };
            Root.style.width = config.slotSize;
            Root.style.marginBottom = config.slotSpacing;

            Slot = HudStyle.BuildTexturedActionSlot(config.slotSize, keyBind: null, idleFrame, hoverFrame, pressFrame);
            Root.Add(Slot);

            m_Icon = new VisualElement { name = "spellbook-slot-icon" };
            m_Icon.style.position = Position.Absolute;
            m_Icon.style.left = 0;
            m_Icon.style.right = 0;
            m_Icon.style.top = 0;
            m_Icon.style.bottom = 0;
            m_Icon.pickingMode = PickingMode.Ignore;
            Texture2D iconTexture = SpellIcons.LoadOrNull(spell);
            if (iconTexture != null)
            {
                m_Icon.style.backgroundImage = new StyleBackground(iconTexture);
            }
            else
            {
                m_Icon.style.backgroundColor = new StyleColor(HudStyle.SlotBackground);
            }
            Slot.Insert(0, m_Icon);

            VisualElement caption = new() { name = "spellbook-entry-caption" };
            caption.style.height = config.captionHeight;
            caption.style.marginTop = config.captionSpacing;
            Root.Add(caption);

            m_RankLabel = new Label { name = "spellbook-entry-rank" };
            m_RankLabel.style.position = Position.Absolute;
            m_RankLabel.style.left = 0;
            m_RankLabel.style.right = 0;
            m_RankLabel.style.top = 0;
            m_RankLabel.style.bottom = 0;
            m_RankLabel.style.fontSize = config.captionFontSize;
            m_RankLabel.style.color = new StyleColor(s_RankTextColor);
            m_RankLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            m_RankLabel.pickingMode = PickingMode.Ignore;
            UIFonts.Apply(m_RankLabel, UIFonts.Small);
            caption.Add(m_RankLabel);

            m_LearnButton = HudStyle.BuildSmallButton(LearnText, config.slotSize, config.captionHeight, config.captionFontSize);
            m_LearnButton.RegisterCallback<ClickEvent>(_ => onLearn(spell));
            caption.Add(m_LearnButton);

            // Sibling of the slot, not a child: the slot captures the pointer for dragging.
            m_RankButton = HudStyle.BuildSmallButton(RaiseRankText, config.rankButtonSize, config.rankButtonSize, config.captionFontSize);
            m_RankButton.style.position = Position.Absolute;
            m_RankButton.style.top = 0;
            m_RankButton.style.right = 0;
            m_RankButton.RegisterCallback<ClickEvent>(_ => onRaiseRank(spell));
            Root.Add(m_RankButton);

            Refresh(null);
        }

        /// <summary>Ability the entry shows.</summary>
        public SpellTemplate Spell { get; }

        /// <summary>Element of the whole entry; hover target of the tooltip.</summary>
        public VisualElement Root { get; }

        /// <summary>Icon slot; source of the drag onto the action bar.</summary>
        public VisualElement Slot { get; }

        /// <summary>True while the local player knows the ability.</summary>
        public bool IsKnown { get; private set; }

        /// <summary>Shows the state of the ability for <paramref name="progression"/>.</summary>
        /// <param name="progression">Progression of the local player; <c>null</c> or without owner data shows a plain icon.</param>
        public void Refresh(PlayerProgression progression)
        {
            bool hasData = progression != null && progression.HasOwnerData;
            int rank = hasData ? progression.GetSpellRank(Spell.Entry) : 0;
            IsKnown = rank > 0;

            m_Icon.style.opacity = IsKnown || !hasData ? 1f : HudStyle.DisabledOpacity;
            m_RankLabel.text = ProgressionHudText.RankLabel(rank, IsKnown ? progression.GetMaxSpellRank(Spell.Entry) : 0);

            bool canLearn = hasData && !IsKnown;
            m_LearnButton.style.display = canLearn ? DisplayStyle.Flex : DisplayStyle.None;
            if (canLearn)
            {
                HudStyle.SetButtonEnabled(m_LearnButton,
                    progression.CheckLearnSpell(Spell.Entry) == ProgressionResult.Ok);
            }

            bool hasRanks = IsKnown && SpellLearnRules.HasRanks(Spell);
            m_RankButton.style.display = hasRanks ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasRanks)
            {
                HudStyle.SetButtonEnabled(m_RankButton,
                    progression.CheckRaiseSpellRank(Spell.Entry) == ProgressionResult.Ok);
            }
        }
    }
}
