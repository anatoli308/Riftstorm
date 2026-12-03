using System.Collections.Generic;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Which stat tokens a scale formula names, and what that means for the automatic power bonus
    /// (<see cref="PowerShare"/>): a formula that already contains a primary stat gets only the power
    /// from other sources, a formula that names a power value gets no automatic bonus.
    /// </summary>
    public static class SpellFormulaTokens
    {
        private static readonly string[] s_PowerTokens = { "AP", "RP", "SP", "HEALP" };
        private static readonly string[] s_PrimaryStatTokens = { "STR", "AGI", "INT", "WIL", "CUR", "FRT" };
        private static readonly Dictionary<string, PowerShare> s_Cache = new();

        /// <summary>Share of the caster's power an effect with <paramref name="formula"/> gets on top of its value.</summary>
        /// <param name="formula">Scale formula of the effect; <c>null</c> or empty gives the full power.</param>
        public static PowerShare PowerShareOf(string formula)
        {
            if (string.IsNullOrEmpty(formula))
            {
                return PowerShare.Full;
            }
            if (!s_Cache.TryGetValue(formula, out PowerShare share))
            {
                share = Scan(formula);
                s_Cache[formula] = share;
            }
            return share;
        }

        private static PowerShare Scan(string formula)
        {
            bool namesPrimaryStat = false;
            int position = 0;
            while (position < formula.Length)
            {
                if (!char.IsLetter(formula[position]))
                {
                    position++;
                    continue;
                }
                int start = position;
                while (position < formula.Length && char.IsLetterOrDigit(formula[position]))
                {
                    position++;
                }
                int length = position - start;
                if (IsOneOf(formula, start, length, s_PowerTokens))
                {
                    return PowerShare.None;
                }
                namesPrimaryStat |= IsOneOf(formula, start, length, s_PrimaryStatTokens);
            }
            return namesPrimaryStat ? PowerShare.BonusOnly : PowerShare.Full;
        }

        private static bool IsOneOf(string formula, int start, int length, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].Length == length && string.CompareOrdinal(formula, start, tokens[i], 0, length) == 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
