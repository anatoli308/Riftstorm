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
    /// One attribute line of the character window: the name on the left, the effective value
    /// right-aligned in the value column and, for a spendable primary stat, a "+" button behind
    /// it that is only visible while a stat point can be spent on it.
    /// </summary>
    internal sealed class CharacterStatRow
    {
        /// <summary>Gap between the value column and the "+" button column.</summary>
        public const float ButtonGap = 6f;

        private const string DebuffColor = "#FF5050";
        private const string BuffColor = "#50FF50";
        private const float ButtonFontSize = 12f;

        private readonly StatId m_Stat;
        private readonly PrimaryStat? m_SpendStat;
        private readonly Label m_Value;
        private readonly Label m_SpendButton;

        /// <summary>Builds the row as a child of <paramref name="parent"/>.</summary>
        /// <param name="parent">Container of the attribute rows.</param>
        /// <param name="stat">Stat whose name (<see cref="StatCatalog"/>) and value the row shows.</param>
        /// <param name="spendStat">Primary stat a point is spent on; <c>null</c> for a stat without points.</param>
        /// <param name="config">Layout of the character window.</param>
        /// <param name="onSpend">Called with <paramref name="spendStat"/> when the "+" button is clicked.</param>
        public CharacterStatRow(VisualElement parent, StatId stat, PrimaryStat? spendStat,
            CharacterConfig config, Action<PrimaryStat> onSpend)
        {
            m_Stat = stat;
            m_SpendStat = spendStat;

            VisualElement row = new() { name = "character-stat-row" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            parent.Add(row);

            Label name = HudWindowFrame.BuildText(StatCatalog.Name((int)stat), config.statsFontSize, config.window.Text);
            name.name = "character-stat-name";
            name.style.flexGrow = 1f;
            row.Add(name);

            m_Value = HudWindowFrame.BuildText(string.Empty, config.statsFontSize, config.window.Text);
            m_Value.name = "character-stat-value";
            m_Value.style.width = config.statsValueWidth;
            m_Value.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(m_Value);

            VisualElement buttonCell = new() { name = "character-stat-button-cell" };
            buttonCell.style.width = config.statButtonSize;
            buttonCell.style.height = config.statButtonSize;
            buttonCell.style.marginLeft = ButtonGap;
            buttonCell.style.flexShrink = 0f;
            row.Add(buttonCell);

            if (!spendStat.HasValue)
            {
                return;
            }
            PrimaryStat spend = spendStat.Value;
            m_SpendButton = HudStyle.BuildSmallButton("+", config.statButtonSize, config.statButtonSize, ButtonFontSize);
            m_SpendButton.name = "character-stat-spend";
            m_SpendButton.style.display = DisplayStyle.None;
            m_SpendButton.RegisterCallback<ClickEvent>(_ => onSpend(spend));
            buttonCell.Add(m_SpendButton);
        }

        /// <summary>Shows the current value and whether a stat point can be spent on the stat.</summary>
        /// <param name="stats">Stats of the local player.</param>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        /// <param name="scratch">Builder the row may use; it is cleared first.</param>
        public void Refresh(UnitStats stats, PlayerProgression progression, StringBuilder scratch)
        {
            scratch.Clear();
            AppendModified(scratch, stats, m_Stat);
            m_Value.text = scratch.ToString();

            if (m_SpendButton == null)
            {
                return;
            }
            bool canSpend = progression != null
                && progression.CheckSpendStatPoint(m_SpendStat.Value) == ProgressionResult.Ok;
            m_SpendButton.style.display = canSpend ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>
        /// Appends the effective value of <paramref name="stat"/> (base, equipment, auras). When auras
        /// change it, the value is coloured red (lowered) or green (raised) and the signed difference
        /// follows in brackets, e.g. <c>98 (-2)</c>. Uses the rich text markup of the label.
        /// </summary>
        /// <param name="sb">Builder of the line.</param>
        /// <param name="stats">Stats of the unit.</param>
        /// <param name="stat">Stat to show.</param>
        /// <param name="unit">Text right after the value, e.g. <c>"%"</c>; <c>null</c> for none.</param>
        public static void AppendModified(StringBuilder sb, UnitStats stats, StatId stat, string unit = null)
        {
            stats.GetDisplayStat(stat, out int baseValue, out int effective);
            if (effective == baseValue)
            {
                sb.Append(effective).Append(unit);
                return;
            }
            int delta = effective - baseValue;
            sb.Append("<color=").Append(delta < 0 ? DebuffColor : BuffColor).Append('>').Append(effective).Append(unit).Append(" (");
            if (delta > 0)
            {
                sb.Append('+');
            }
            sb.Append(delta).Append(")</color>");
        }
    }
}
