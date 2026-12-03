using System;
using System.Globalization;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// What the next rank of an ability changes, for the spellbook tooltip. Pure text builder: every
    /// number comes from the functions the server uses, evaluated at an explicit rank.
    /// </summary>
    public static class SpellRankPreview
    {
        /// <summary>First line of the preview.</summary>
        public const string Header = "Next rank:";

        private const float MillisecondsPerSecond = 1000f;
        private const string TriggeredPrefix = "Triggered ";

        private static readonly Func<int, SpellTemplate> s_Catalog = SpellCatalogLoader.GetTemplateOrNull;

        /// <summary>
        /// Lines such as <c>Damage: 205 (now 200)</c> under the <see cref="Header"/>, one for every value
        /// the next rank changes: effect values (plain results of the scale formula with the stats of
        /// the caster, before variance), mana cost, cooldown, cast time, duration, range, radius,
        /// targets, the inner cooldown of a proc and the values of the spell a proc casts. Empty for an
        /// unknown ability, an ability without ranks, the highest rank and a rank that changes nothing.
        /// </summary>
        /// <param name="spell">Ability; may be <c>null</c>.</param>
        /// <param name="caster">Unit whose level and stats the formulas read; may be <c>null</c>.</param>
        /// <param name="rank">Current rank of the ability; 0 when it is not known.</param>
        /// <param name="highestRank">Highest rank the ability can reach.</param>
        /// <param name="spellSource">Looks up the spell a proc casts; <c>null</c> reads the spell catalog.</param>
        public static string NextRankLines(SpellTemplate spell, ICombatUnit caster, int rank, int highestRank,
            Func<int, SpellTemplate> spellSource = null)
        {
            if (spell == null || rank < SpellRankRules.DefaultRank || rank >= highestRank || !SpellLearnRules.HasRanks(spell))
            {
                return string.Empty;
            }
            int next = rank + 1;
            StringBuilder lines = new(Header);
            AppendEffectValues(lines, spell, caster, rank, next, string.Empty);
            if (!spell.IsPassive)
            {
                AppendCastValues(lines, spell, caster, rank, next);
            }
            AppendProcs(lines, spell, caster, rank, next, spellSource ?? s_Catalog);
            return lines.Length > Header.Length ? lines.ToString() : string.Empty;
        }

        private static void AppendEffectValues(
            StringBuilder lines, SpellTemplate spell, ICombatUnit caster, int rank, int next, string labelPrefix)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (!effect.IsActive)
                {
                    continue;
                }
                int current = Math.Abs(SpellUtils.CalculateEffectValue(effect, caster, rank));
                int raised = Math.Abs(SpellUtils.CalculateEffectValue(effect, caster, next));
                AppendChange(lines, Prefixed(labelPrefix, EffectLabel(effect)), Whole(raised), Whole(current));
            }
        }

        /// <summary>Values of an ability that is cast: costs, timings, reach and target count.</summary>
        private static void AppendCastValues(StringBuilder lines, SpellTemplate spell, ICombatUnit caster, int rank, int next)
        {
            AppendChange(lines, "Mana",
                Whole(SpellUtils.CalculateManaCost(spell, caster, next)), Whole(SpellUtils.CalculateManaCost(spell, caster, rank)));
            AppendChange(lines, "Cooldown",
                Seconds(SpellTimings.CooldownMs(spell, caster, next)), Seconds(SpellTimings.CooldownMs(spell, caster, rank)));
            AppendChange(lines, "Cast time",
                Seconds(SpellTimings.CastTimeMs(spell, caster, next)), Seconds(SpellTimings.CastTimeMs(spell, caster, rank)));
            AppendChange(lines, "Duration",
                Seconds(SpellUtils.CalculateDuration(spell, caster, next)), Seconds(SpellUtils.CalculateDuration(spell, caster, rank)));
            AppendChange(lines, "Range",
                TooltipPanel.FormatRangeCells(SpellUtils.RangeCells(spell, next)),
                TooltipPanel.FormatRangeCells(SpellUtils.RangeCells(spell, rank)));
            AppendChange(lines, "Radius",
                TooltipPanel.FormatRangeCells(LargestRadiusCells(spell, next)),
                TooltipPanel.FormatRangeCells(LargestRadiusCells(spell, rank)));
            AppendChange(lines, "Targets", Whole(SpellUtils.MaxTargets(spell, next)), Whole(SpellUtils.MaxTargets(spell, rank)));
        }

        /// <summary>Inner cooldown of every proc slot and the values of the spell it casts at the rank of the ability.</summary>
        private static void AppendProcs(
            StringBuilder lines, SpellTemplate spell, ICombatUnit caster, int rank, int next, Func<int, SpellTemplate> spellSource)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                if (!SpellEffectValueRules.IsSpellProc(spell.GetEffect(slot)))
                {
                    continue;
                }
                SpellProcData proc = spell.GetProc(slot);
                AppendChange(lines, "Proc cooldown",
                    Seconds(proc.AtRank(spell, next).CooldownMs), Seconds(proc.AtRank(spell, rank).CooldownMs));

                SpellTemplate triggered = proc.SpellEntry > 0 ? spellSource(proc.SpellEntry) : null;
                if (triggered == null)
                {
                    continue;
                }
                AppendEffectValues(lines, triggered, caster, rank, next, TriggeredPrefix);
                AppendChange(lines, Prefixed(TriggeredPrefix, "Duration"),
                    Seconds(SpellUtils.CalculateDuration(triggered, caster, next)),
                    Seconds(SpellUtils.CalculateDuration(triggered, caster, rank)));
            }
        }

        /// <summary>Appends <c>label: next (now current)</c> on its own line when the two texts differ.</summary>
        private static void AppendChange(StringBuilder lines, string label, string next, string current)
        {
            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return;
            }
            lines.Append('\n').Append(label).Append(": ").Append(next).Append(" (now ").Append(current).Append(')');
        }

        private static float LargestRadiusCells(SpellTemplate spell, int rank)
        {
            float largest = 0f;
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (effect.IsActive)
                {
                    largest = Math.Max(largest, SpellUtils.RadiusCells(spell, effect, rank));
                }
            }
            return largest;
        }

        /// <summary>What the value of the slot means; <c>Effect N</c> where the effect type does not tell.</summary>
        private static string EffectLabel(SpellTemplateEffect effect)
        {
            switch (effect.Effect)
            {
                case SpellEffect.SchoolDamage:
                    return "Damage";
                case SpellEffect.WeaponDamage:
                    return "Weapon damage";
                case SpellEffect.Heal:
                    return "Healing";
                case SpellEffect.ApplyAura:
                case SpellEffect.ApplyAreaAura:
                    return AuraLabel(effect);
                default:
                    return NumberedLabel(effect);
            }
        }

        private static string AuraLabel(SpellTemplateEffect effect)
        {
            if (SpellEffectValueRules.IsSpellProc(effect))
            {
                return "Proc chance";
            }
            switch ((AuraType)effect.Data1)
            {
                case AuraType.PeriodicDamage:
                case AuraType.PeriodicMeleeDamage:
                    return "Damage per tick";
                case AuraType.PeriodicHeal:
                    return "Healing per tick";
                case AuraType.AbsorbDamage:
                    return "Absorb";
                default:
                    return NumberedLabel(effect);
            }
        }

        private static string NumberedLabel(SpellTemplateEffect effect)
        {
            return "Effect " + effect.Index.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary><c>Damage</c> with the prefix <c>Triggered </c> becomes <c>Triggered damage</c>.</summary>
        private static string Prefixed(string prefix, string label)
        {
            return prefix.Length == 0 ? label : prefix + char.ToLowerInvariant(label[0]) + label.Substring(1);
        }

        private static string Whole(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Milliseconds as seconds with at most two decimals, e.g. <c>9.8 sec</c>.</summary>
        private static string Seconds(int milliseconds)
        {
            return (milliseconds / MillisecondsPerSecond).ToString("0.##", CultureInfo.InvariantCulture) + " sec";
        }
    }
}
