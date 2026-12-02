using System;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Progression;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// One attribute line of the character window: name and effective value, and for a
    /// spendable primary stat a "+" button that is only visible while a stat point can be spent on it.
    /// </summary>
    internal sealed class CharacterStatRow
    {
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
            parent.Add(row);

            m_Value = CharacterStatsColumn.BuildTextLabel("character-stat-value", config);
            row.Add(m_Value);

            if (!spendStat.HasValue)
            {
                return;
            }
            PrimaryStat spend = spendStat.Value;
            m_SpendButton = HudStyle.BuildSmallButton("+", config.statButtonSize, config.statButtonSize, ButtonFontSize);
            m_SpendButton.name = "character-stat-spend";
            // Absolute, so the button does not change the line height of the text.
            m_SpendButton.style.position = Position.Absolute;
            m_SpendButton.style.left = config.statButtonLeft;
            m_SpendButton.style.top = new StyleLength(new Length(50f, LengthUnit.Percent));
            m_SpendButton.style.translate = new StyleTranslate(new Translate(0f, new Length(-50f, LengthUnit.Percent), 0f));
            m_SpendButton.style.display = DisplayStyle.None;
            m_SpendButton.RegisterCallback<ClickEvent>(_ => onSpend(spend));
            row.Add(m_SpendButton);
        }

        /// <summary>Shows the current value and whether a stat point can be spent on the stat.</summary>
        /// <param name="stats">Stats of the local player.</param>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        /// <param name="scratch">Builder the row may use; it is cleared first.</param>
        public void Refresh(UnitStats stats, PlayerProgression progression, StringBuilder scratch)
        {
            scratch.Clear();
            scratch.Append(StatCatalog.Name((int)m_Stat)).Append(' ');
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
