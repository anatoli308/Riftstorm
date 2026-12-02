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
    /// Text side of the character window: the progression block (class, level, title, experience,
    /// unspent stat points) and the stats column, made of a head text (health, mana), the attribute
    /// rows with their "+" buttons and a tail text (combat values). The window composes head and
    /// tail; this class owns the elements, follows the local player's <see cref="PlayerProgression"/>
    /// and sends the spend requests.
    /// </summary>
    internal sealed class CharacterStatsColumn
    {
        private const string UnspentPointsColor = "#C7A633";

        // Order of the original stat enum (STR, AGI, INT, WIL), then the Riftstorm additions.
        private static readonly (string Prefix, StatId Stat, PrimaryStat? SpendStat)[] s_Rows =
        {
            ("STR  ", StatId.Strength, PrimaryStat.Strength),
            ("AGI  ", StatId.Agility, PrimaryStat.Agility),
            ("INT  ", StatId.Intelligence, PrimaryStat.Intelligence),
            ("WIL  ", StatId.Willpower, PrimaryStat.Willpower),
            ("FRT  ", StatId.Fortitude, null),
            ("CRG  ", StatId.Courage, PrimaryStat.Courage),
        };

        private readonly Label m_Progress;
        private readonly Label m_Head;
        private readonly VisualElement m_RowContainer;
        private readonly CharacterStatRow[] m_Rows = new CharacterStatRow[s_Rows.Length];
        private readonly Label m_Tail;
        private readonly Action m_OnProgressChanged;
        private readonly StringBuilder m_Scratch = new(96);

        private PlayerProgression m_Progression;

        /// <summary>Builds progression block and stats column as children of <paramref name="panel"/>.</summary>
        /// <param name="panel">Panel of the character window.</param>
        /// <param name="config">Layout of the character window.</param>
        /// <param name="onProgressChanged">Called when level, class, experience or points of the bound player changed.</param>
        public CharacterStatsColumn(VisualElement panel, CharacterConfig config, Action onProgressChanged)
        {
            m_OnProgressChanged = onProgressChanged;

            m_Progress = BuildTextLabel("character-progression", config);
            m_Progress.style.position = Position.Absolute;
            m_Progress.style.left = config.progressionLeft;
            m_Progress.style.top = config.progressionTop;
            m_Progress.style.width = config.progressionWidth;
            m_Progress.style.fontSize = config.progressionFontSize;
            m_Progress.style.unityTextAlign = TextAnchor.UpperCenter;
            m_Progress.pickingMode = PickingMode.Ignore;
            panel.Add(m_Progress);

            VisualElement column = new() { name = "character-stats" };
            column.style.position = Position.Absolute;
            column.style.left = config.statsLeft;
            column.style.top = config.statsTop;
            column.style.width = config.statsWidth;
            panel.Add(column);

            m_Head = BuildTextLabel("character-stats-head", config);
            column.Add(m_Head);

            m_RowContainer = new VisualElement { name = "character-stat-rows" };
            m_RowContainer.style.marginTop = config.statsBlockSpacing;
            m_RowContainer.style.marginBottom = config.statsBlockSpacing;
            column.Add(m_RowContainer);
            for (int index = 0; index < s_Rows.Length; index++)
            {
                (string prefix, StatId stat, PrimaryStat? spendStat) = s_Rows[index];
                m_Rows[index] = new CharacterStatRow(m_RowContainer, prefix, stat, spendStat, config, OnSpendClicked);
            }

            m_Tail = BuildTextLabel("character-stats-tail", config);
            column.Add(m_Tail);
        }

        /// <summary>Tail text element; carries the damage breakdown tooltip of the window.</summary>
        public Label Tail => m_Tail;

        /// <summary>Follows <paramref name="progression"/> from now on.</summary>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        public void Bind(PlayerProgression progression)
        {
            Unbind();
            m_Progression = progression;
            if (m_Progression != null)
            {
                m_Progression.ProgressChanged += OnProgressChanged;
                m_Progression.LevelChanged += OnLevelOrClassChanged;
                m_Progression.ClassChanged += OnLevelOrClassChanged;
            }
        }

        /// <summary>Stops following the bound progression.</summary>
        public void Unbind()
        {
            if (m_Progression != null)
            {
                m_Progression.ProgressChanged -= OnProgressChanged;
                m_Progression.LevelChanged -= OnLevelOrClassChanged;
                m_Progression.ClassChanged -= OnLevelOrClassChanged;
                m_Progression = null;
            }
        }

        /// <summary>Shows one text instead of the column while no stats are bound.</summary>
        /// <param name="text">Placeholder text.</param>
        public void ShowPlaceholder(string text)
        {
            m_Progress.text = string.Empty;
            m_Head.text = text;
            m_RowContainer.style.display = DisplayStyle.None;
            m_Tail.text = string.Empty;
        }

        /// <summary>Shows the stats of the local player.</summary>
        /// <param name="stats">Stats of the local player.</param>
        /// <param name="head">Lines above the attribute rows.</param>
        /// <param name="tail">Lines below the attribute rows.</param>
        public void Show(UnitStats stats, string head, string tail)
        {
            m_Progress.text = BuildProgressText(stats.Level);
            m_Head.text = head;
            m_RowContainer.style.display = DisplayStyle.Flex;
            for (int index = 0; index < m_Rows.Length; index++)
            {
                m_Rows[index].Refresh(stats, m_Progression, m_Scratch);
            }
            m_Tail.text = tail;
        }

        /// <summary>Label in the text style of the stats column, without margins so stacked labels read as one text.</summary>
        internal static Label BuildTextLabel(string name, CharacterConfig config)
        {
            Label label = new() { name = name, enableRichText = true };
            label.style.marginLeft = 0f;
            label.style.marginRight = 0f;
            label.style.marginTop = 0f;
            label.style.marginBottom = 0f;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
            label.style.paddingTop = 0f;
            label.style.paddingBottom = 0f;
            label.style.fontSize = config.statsFontSize;
            label.style.color = Color.white;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.UpperLeft;
            return label;
        }

        private void OnProgressChanged() => m_OnProgressChanged();

        private void OnLevelOrClassChanged(int value) => m_OnProgressChanged();

        /// <summary>Asks the server to spend a point when the local check allows it.</summary>
        private void OnSpendClicked(PrimaryStat stat)
        {
            if (m_Progression != null && m_Progression.CheckSpendStatPoint(stat) == ProgressionResult.Ok)
            {
                m_Progression.RequestSpendStatPoint(stat);
            }
        }

        /// <summary>Class and level, title, experience and unspent stat points; only the level without a progression.</summary>
        private string BuildProgressText(int statsLevel)
        {
            if (m_Progression == null)
            {
                return ProgressionHudText.ClassAndLevel(string.Empty, statsLevel);
            }
            m_Scratch.Clear();
            m_Scratch.Append(ProgressionHudText.ClassAndLevel(m_Progression.ClassName, m_Progression.Level));
            string title = m_Progression.Title;
            if (!string.IsNullOrEmpty(title))
            {
                m_Scratch.Append('\n').Append(title);
            }
            if (!m_Progression.HasOwnerData)
            {
                return m_Scratch.ToString();
            }
            m_Scratch.Append('\n').Append(
                ProgressionHudText.Experience(m_Progression.Experience, m_Progression.ExperienceToNextLevel));
            int statPoints = m_Progression.UnspentStatPoints;
            m_Scratch.Append('\n');
            if (statPoints > 0)
            {
                m_Scratch.Append("<color=").Append(UnspentPointsColor).Append('>')
                    .Append(ProgressionHudText.StatPoints(statPoints)).Append("</color>");
            }
            else
            {
                m_Scratch.Append(ProgressionHudText.StatPoints(statPoints));
            }
            return m_Scratch.ToString();
        }
    }
}
