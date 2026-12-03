using System.Collections.Generic;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// Text of the stats column of the character window: the vitals above the attribute rows and
    /// the blocks Offense, Defense, Resources and Utility below them, one stat per line with
    /// <see cref="StatLineColumns.Separator"/> between name and value. Names and display rules come
    /// from <see cref="StatCatalog"/>; chances and damage come from the functions the server rolls with.
    /// </summary>
    internal static class CharacterStatsText
    {
        private const string HeaderColor = "#C7A633";
        private const string PercentUnit = "%";
        private const float MillisecondsPerSecond = 1000f;
        private const int PercentScale = 100;

        /// <summary>Health and mana of <paramref name="stats"/> as "current / maximum".</summary>
        /// <param name="stats">Stats of the local player.</param>
        /// <param name="sb">Builder to use; cleared first.</param>
        public static string BuildVitals(UnitStats stats, StringBuilder sb)
        {
            sb.Clear();
            sb.Append(StatCatalog.Name((int)StatId.Health)).Append(StatLineColumns.Separator)
                .Append(stats.CurrentHp).Append(" / ").Append(stats.MaxHp);
            if (stats.HasMana)
            {
                sb.Append('\n').Append(StatCatalog.Name((int)StatId.Mana)).Append(StatLineColumns.Separator)
                    .Append(stats.CurrentMana).Append(" / ").Append(stats.MaxMana);
            }
            return sb.ToString();
        }

        /// <summary>The four stat blocks with the effective values of <paramref name="stats"/>.</summary>
        /// <param name="stats">Stats of the local player.</param>
        /// <param name="combat">Combat component of the local player (equipped weapons); may be <c>null</c>.</param>
        /// <param name="sb">Builder to use; cleared first.</param>
        public static string BuildGroups(UnitStats stats, PlayerCombat combat, StringBuilder sb)
        {
            sb.Clear();
            AppendOffense(sb, stats, combat);
            sb.Append('\n');
            AppendDefense(sb, stats);
            sb.Append('\n');
            AppendHeader(sb, StatGroup.Resources);
            AppendCatalogLines(sb, stats, StatGroup.Resources);
            sb.Append('\n');
            AppendHeader(sb, StatGroup.Utility);
            AppendCatalogLines(sb, stats, StatGroup.Utility);
            return sb.ToString().TrimEnd('\n');
        }

        private static void AppendOffense(StringBuilder sb, UnitStats stats, PlayerCombat combat)
        {
            AppendHeader(sb, StatGroup.Offense);
            AppendMeleeDamage(sb, stats, combat != null ? combat.CurrentWeapon : null);
            WeaponDefinition ranged = combat != null ? combat.CurrentRangedWeapon : null;
            AppendRangedDamage(sb, stats, ranged);
            AppendCatalogLines(sb, stats, StatGroup.Offense);

            // Chancen gegen einen Gegner gleichen Levels, aus den Funktionen des Servers.
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.MeleeCritical),
                CombatFormulas.GetCritChance(stats, stats, stats.MeleeCritChance));
            if (ranged != null)
            {
                AppendPercentLine(sb, StatCatalog.Name((int)StatId.RangedCritical),
                    CombatFormulas.GetCritChance(stats, stats, stats.RangedCritChance));
            }
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.SpellCritical),
                CombatFormulas.GetCritChance(stats, stats, stats.SpellCritChance));
            AppendPercentLine(sb, "Heal Crit", CombatFormulas.GetHealCritChance(stats));
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.CriticalDamage),
                Mathf.RoundToInt(PowerRules.CriticalFactor(stats) * PercentScale));
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.HitRating),
                CombatFormulas.GetHitChance(stats, stats, stats.MeleeHitBonus));
            AppendSignedPercentLine(sb, "Damage Dealt", stats.DamageDealtPctMod);
            AppendSignedPercentLine(sb, "Healing Done", stats.HealingDealtPctMod);
        }

        private static void AppendDefense(StringBuilder sb, UnitStats stats)
        {
            AppendHeader(sb, StatGroup.Defense);
            sb.Append(StatCatalog.Name((int)StatId.ArmorValue)).Append(StatLineColumns.Separator);
            CharacterStatRow.AppendModified(sb, stats, StatId.ArmorValue);
            sb.Append('\n');
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.DodgeRating), CombatFormulas.GetDodgeChance(stats));
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.ParryRating), stats.ParryChance);
            AppendPercentLine(sb, StatCatalog.Name((int)StatId.BlockRating), stats.BlockChance);
            AppendPercentLine(sb, "Crowd Control Resist", stats.MechanicResistChance);
            AppendResist(sb, stats, StatId.ResistFire, SpellSchool.Fire);
            AppendResist(sb, stats, StatId.ResistFrost, SpellSchool.Frost);
            AppendResist(sb, stats, StatId.ResistShadow, SpellSchool.Shadow);
            AppendResist(sb, stats, StatId.ResistHoly, SpellSchool.Holy);
            AppendCatalogLines(sb, stats, StatGroup.Defense);
            AppendSignedPercentLine(sb, "Damage Taken", stats.DamageReceivedPctMod);
            AppendSignedPercentLine(sb, "Healing Received", stats.HealingReceivedPctMod);
        }

        /// <summary>One line per catalog stat of <paramref name="group"/> that the window lists on its own.</summary>
        private static void AppendCatalogLines(StringBuilder sb, UnitStats stats, StatGroup group)
        {
            IReadOnlyList<StatInfo> all = StatCatalog.All;
            for (int index = 0; index < all.Count; index++)
            {
                StatInfo info = all[index];
                if (info.Group != group || info.Window == StatWindowRule.Hidden)
                {
                    continue;
                }
                if (info.Window == StatWindowRule.WhenNonZero && stats.GetStat(info.Id) == 0)
                {
                    continue;
                }
                sb.Append(info.Name).Append(StatLineColumns.Separator);
                CharacterStatRow.AppendModified(sb, stats, info.Id, info.IsPercent ? PercentUnit : null);
                sb.Append('\n');
            }
        }

        /// <summary>Base damage of a melee auto-attack (weapon + weapon stat + attack power bonus) and its interval.</summary>
        private static void AppendMeleeDamage(StringBuilder sb, UnitStats stats, WeaponDefinition weapon)
        {
            int damage = (weapon != null ? stats.BaseWeaponDamage : 0) + stats.WeaponDamage + PowerRules.PhysicalDamageBonus(stats);
            sb.Append("Damage").Append(StatLineColumns.Separator).Append(damage);
            AppendAttackInterval(sb, stats.MeleeAttackIntervalMs);
        }

        /// <summary>Base damage of a shot; "-" without a ranged weapon, because ranged abilities are refused then.</summary>
        private static void AppendRangedDamage(StringBuilder sb, UnitStats stats, WeaponDefinition ranged)
        {
            if (ranged == null)
            {
                sb.Append("Ranged").Append(StatLineColumns.Separator).Append("-\n");
                return;
            }
            int damage = stats.BaseRangedWeaponDamage + stats.RangedWeaponDamage + PowerRules.RangedDamageBonus(stats);
            sb.Append("Ranged").Append(StatLineColumns.Separator).Append(damage);
            AppendAttackInterval(sb, stats.RangedAttackIntervalMs);
        }

        private static void AppendAttackInterval(StringBuilder sb, int intervalMs)
        {
            sb.Append(" (").Append((intervalMs / MillisecondsPerSecond).ToString("0.00")).Append("s)\n");
        }

        private static void AppendResist(StringBuilder sb, UnitStats stats, StatId stat, SpellSchool school)
        {
            sb.Append(StatCatalog.Name((int)stat)).Append(StatLineColumns.Separator).Append(SpellSchools.ResistOf(stats, school)).Append('\n');
        }

        private static void AppendPercentLine(StringBuilder sb, string name, int percent)
        {
            sb.Append(name).Append(StatLineColumns.Separator).Append(percent).Append(PercentUnit).Append('\n');
        }

        /// <summary>Line for an aura modifier; nothing while it is 0.</summary>
        private static void AppendSignedPercentLine(StringBuilder sb, string name, int percent)
        {
            if (percent == 0)
            {
                return;
            }
            sb.Append(name).Append(StatLineColumns.Separator);
            if (percent > 0)
            {
                sb.Append('+');
            }
            sb.Append(percent).Append(PercentUnit).Append('\n');
        }

        private static void AppendHeader(StringBuilder sb, StatGroup group)
        {
            sb.Append("<color=").Append(HeaderColor).Append('>').Append(group.ToString()).Append("</color>\n");
        }
    }
}
