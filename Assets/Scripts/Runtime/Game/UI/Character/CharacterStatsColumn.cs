using System;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Progression;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// Right column of the character window: a scroll view made of the vitals (health, mana), the
    /// attribute rows with their "+" buttons and the stat blocks of <see cref="CharacterStatsText"/>.
    /// Names stand left, values right-aligned in one value column. The window composes the texts;
    /// this class owns the elements, follows the local player's <see cref="PlayerProgression"/>
    /// and sends the spend requests.
    /// </summary>
    internal sealed class CharacterStatsColumn
    {
        // Order of the original stat enum (STR, AGI, INT, WIL), then the Riftstorm additions.
        private static readonly (StatId Stat, PrimaryStat SpendStat)[] s_Rows =
        {
            (StatId.Strength, PrimaryStat.Strength),
            (StatId.Agility, PrimaryStat.Agility),
            (StatId.Intelligence, PrimaryStat.Intelligence),
            (StatId.Willpower, PrimaryStat.Willpower),
            (StatId.Fortitude, PrimaryStat.Fortitude),
            (StatId.Courage, PrimaryStat.Courage),
        };

        private const string AttributesCaption = "Attributes";

        private readonly TextBlock m_Head;
        private readonly VisualElement m_RowContainer;
        private readonly CharacterStatRow[] m_Rows = new CharacterStatRow[s_Rows.Length];
        private readonly TextBlock m_Tail;
        private readonly Action m_OnProgressChanged;
        private readonly StringBuilder m_Scratch = new(512);
        private readonly StringBuilder m_ValueScratch = new(256);

        private PlayerProgression m_Progression;

        /// <summary>Builds the column; it fills the height of <paramref name="parent"/> next to the paper doll.</summary>
        /// <param name="parent">Content row of the character window.</param>
        /// <param name="config">Layout of the character window.</param>
        /// <param name="onProgressChanged">Called when level, experience or points of the bound player changed.</param>
        public CharacterStatsColumn(VisualElement parent, CharacterConfig config, Action onProgressChanged)
        {
            m_OnProgressChanged = onProgressChanged;

            // Absolut, damit die Hoehe der Zeile allein von der Paper-Doll kommt und der Rest scrollt.
            ScrollView column = HudWindowFrame.BuildScrollView("character-stats", config.window);
            column.style.position = Position.Absolute;
            column.style.right = 0f;
            column.style.top = 0f;
            column.style.bottom = 0f;
            column.style.width = config.statsWidth;
            parent.Add(column);

            VisualElement content = new() { name = "character-stats-content" };
            content.style.width = config.statsWidth - HudWindowFrame.ScrollerReserve;
            column.Add(content);

            m_Head = new TextBlock(content, "character-stats-head", config);

            m_RowContainer = new VisualElement { name = "character-stat-rows" };
            m_RowContainer.style.marginTop = config.statsBlockSpacing;
            m_RowContainer.style.marginBottom = config.statsBlockSpacing;
            content.Add(m_RowContainer);
            m_RowContainer.Add(HudWindowFrame.BuildCaption(AttributesCaption, config.window));
            for (int index = 0; index < s_Rows.Length; index++)
            {
                (StatId stat, PrimaryStat spendStat) = s_Rows[index];
                m_Rows[index] = new CharacterStatRow(m_RowContainer, stat, spendStat, config, OnSpendClicked);
            }

            m_Tail = new TextBlock(content, "character-stats-tail", config);
        }

        /// <summary>The progression the column follows; <c>null</c> while unbound.</summary>
        public PlayerProgression Progression => m_Progression;

        /// <summary>Follows <paramref name="progression"/> from now on.</summary>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        public void Bind(PlayerProgression progression)
        {
            Unbind();
            m_Progression = progression;
            if (m_Progression != null)
            {
                m_Progression.ProgressChanged += OnProgressChanged;
                m_Progression.LevelChanged += OnLevelChanged;
            }
        }

        /// <summary>Stops following the bound progression.</summary>
        public void Unbind()
        {
            if (m_Progression != null)
            {
                m_Progression.ProgressChanged -= OnProgressChanged;
                m_Progression.LevelChanged -= OnLevelChanged;
                m_Progression = null;
            }
        }

        /// <summary>Shows one text instead of the column while no stats are bound.</summary>
        /// <param name="text">Placeholder text.</param>
        public void ShowPlaceholder(string text)
        {
            m_Head.Set(text, m_Scratch, m_ValueScratch);
            m_RowContainer.style.display = DisplayStyle.None;
            m_Tail.Set(string.Empty, m_Scratch, m_ValueScratch);
        }

        /// <summary>Shows the stats of the local player.</summary>
        /// <param name="stats">Stats of the local player.</param>
        /// <param name="head">Lines above the attribute rows.</param>
        /// <param name="tail">Lines below the attribute rows.</param>
        public void Show(UnitStats stats, string head, string tail)
        {
            m_Head.Set(head, m_Scratch, m_ValueScratch);
            m_RowContainer.style.display = DisplayStyle.Flex;
            for (int index = 0; index < m_Rows.Length; index++)
            {
                m_Rows[index].Refresh(stats, m_Progression, m_Scratch);
            }
            m_Tail.Set(tail, m_Scratch, m_ValueScratch);
        }

        private void OnProgressChanged() => m_OnProgressChanged();

        private void OnLevelChanged(int level) => m_OnProgressChanged();

        /// <summary>Asks the server to spend a point when the local check allows it.</summary>
        private void OnSpendClicked(PrimaryStat stat)
        {
            if (m_Progression != null && m_Progression.CheckSpendStatPoint(stat) == ProgressionResult.Ok)
            {
                m_Progression.RequestSpendStatPoint(stat);
            }
        }

        /// <summary>Stat lines as two labels: names left, values right-aligned in the value column of the rows.</summary>
        private sealed class TextBlock
        {
            private readonly Label m_Names;
            private readonly Label m_Values;

            public TextBlock(VisualElement parent, string name, CharacterConfig config)
            {
                VisualElement row = new() { name = name };
                row.style.flexDirection = FlexDirection.Row;
                parent.Add(row);

                m_Names = HudWindowFrame.BuildText(string.Empty, config.statsFontSize, config.window.Text);
                m_Names.name = name + "-names";
                m_Names.style.flexGrow = 1f;
                m_Names.style.whiteSpace = WhiteSpace.NoWrap;
                m_Names.style.unityTextAlign = TextAnchor.UpperLeft;
                row.Add(m_Names);

                m_Values = HudWindowFrame.BuildText(string.Empty, config.statsFontSize, config.window.Text);
                m_Values.name = name + "-values";
                m_Values.style.width = config.statsValueWidth;
                m_Values.style.marginRight = config.statButtonSize + CharacterStatRow.ButtonGap;
                m_Values.style.flexShrink = 0f;
                m_Values.style.whiteSpace = WhiteSpace.NoWrap;
                m_Values.style.unityTextAlign = TextAnchor.UpperRight;
                row.Add(m_Values);
            }

            public void Set(string text, StringBuilder names, StringBuilder values)
            {
                StatLineColumns.Split(text, names, values);
                m_Names.text = names.ToString();
                m_Values.text = values.ToString();
            }
        }
    }
}
