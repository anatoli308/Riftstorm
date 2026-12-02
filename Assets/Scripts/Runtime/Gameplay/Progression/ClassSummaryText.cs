using System.Text;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>One-line description of a class for the character creation, generated from its data.</summary>
    public static class ClassSummaryText
    {
        private const string Separator = "  ";

        private static readonly string[] s_StatLabels = { "STR", "AGI", "WIL", "INT", "COU" };

        /// <summary>
        /// E.g. <c>"75 health, 30 mana per level  STR 15  AGI 10  WIL 5  INT 5  COU 15"</c>; empty for <c>null</c>.
        /// </summary>
        /// <param name="archetype">Class to describe.</param>
        public static string Line(ClassArchetype archetype)
        {
            if (archetype == null)
            {
                return string.Empty;
            }
            StringBuilder text = new();
            text.Append(archetype.HealthPerLevel).Append(" health, ").Append(archetype.ManaPerLevel).Append(" mana per level");
            for (int index = 0; index < PrimaryStats.Count; index++)
            {
                text.Append(Separator).Append(s_StatLabels[index]).Append(' ').Append(archetype.GetStat((PrimaryStat)index));
            }
            return text.ToString();
        }
    }
}
