using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Progression data: the shipped files, health and mana a class gives per level and the
    /// regeneration amounts per tick.
    /// </summary>
    public sealed class ProgressionDataTests
    {
        private const int Paladin = 1;
        private const int Mage = 2;

        private ProgressionTables m_Tables;
        private ProgressionRules m_Rules;

        [OneTimeSetUp]
        public void LoadShippedTables()
        {
            m_Tables = ProgressionTables.FromJson(
                ReadShipped(ProgressionLoader.LevelsFileName), ReadShipped(ProgressionLoader.ClassesFileName), Assert.Fail);
            m_Rules = ProgressionRules.Default;
        }

        // ---- shipped files ----

        [Test]
        public void ShippedLevels_HoldTheTwentyFiveOriginalRows()
        {
            Assert.That(m_Tables.MaxLevel, Is.EqualTo(25));
            Assert.That(m_Tables.GetLevel(1).ExperienceToNext, Is.EqualTo(100));
            Assert.That(m_Tables.GetLevel(1).KillExperience, Is.EqualTo(20));
            Assert.That(m_Tables.GetLevel(1).Title, Is.Empty);
            Assert.That(m_Tables.GetLevel(2).Title, Is.EqualTo("Private"));
            Assert.That(m_Tables.GetLevel(20).VitalsFactor, Is.EqualTo(1f));
            Assert.That(m_Tables.GetLevel(21).VitalsFactor, Is.EqualTo(1.5f));
            Assert.That(m_Tables.GetLevel(25).KillExperience, Is.EqualTo(2389));
            Assert.That(m_Tables.GetLevel(25).Title, Is.EqualTo("Champion"));
        }

        [Test]
        public void ShippedClasses_HoldTheFourOriginalArchetypes()
        {
            Assert.That(m_Tables.Classes.Count, Is.EqualTo(4));
            ClassArchetype paladin = m_Tables.FindClass(Paladin);
            Assert.That(paladin.Name, Is.EqualTo("Paladin"));
            Assert.That(paladin.HealthPerLevel, Is.EqualTo(75));
            Assert.That(paladin.ManaPerLevel, Is.EqualTo(30));
            Assert.That(paladin.GetStat(PrimaryStat.Strength), Is.EqualTo(15));
            Assert.That(paladin.GetStat(PrimaryStat.Agility), Is.EqualTo(10));
            Assert.That(paladin.GetStat(PrimaryStat.Willpower), Is.EqualTo(5));
            Assert.That(paladin.GetStat(PrimaryStat.Intelligence), Is.EqualTo(5));
            Assert.That(paladin.GetStat(PrimaryStat.Courage), Is.EqualTo(15));
            Assert.That(paladin.StartingSpells, Is.EquivalentTo(new[] { 81, 82, 13, 10, 9, 245, 273 }));
            Assert.That(paladin.StartingItems.Count, Is.EqualTo(8));
            Assert.That(m_Tables.FindClass(Mage).Name, Is.EqualTo("Mage"));
            Assert.That(m_Tables.FindClass(3).Name, Is.EqualTo("Ranger"));
            Assert.That(m_Tables.FindClass(4).Name, Is.EqualTo("Bishop"));
            Assert.That(m_Tables.FindClass(5), Is.Null);
        }

        [Test]
        public void ShippedRules_HoldEveryKeyWithTheDefaultFromCode()
        {
            List<string> warnings = new();

            ProgressionRules shipped = ProgressionRules.FromJson(ReadShipped(ProgressionLoader.RulesFileName), warnings.Add);

            Assert.That(warnings, Is.Empty);
            Assert.That(shipped.StatPointsPerLevel, Is.EqualTo(5));
            Assert.That(shipped.SkillPointsPerLevel, Is.EqualTo(1));
            Assert.That(shipped.StartingSkillPoints, Is.EqualTo(0));
            Assert.That(shipped.MaxSpellRank, Is.EqualTo(10));
            Assert.That(shipped.AlwaysKnownSpells, Is.EqualTo(new[] { 81, 82, 245, 273 }));
            Assert.That(shipped.IsSpendable(PrimaryStat.Courage), Is.True);
            Assert.That(shipped.GreyLevelDifference, Is.EqualTo(10));
            Assert.That(shipped.EliteMultiplier, Is.EqualTo(2f));
            Assert.That(shipped.BossMultiplier, Is.EqualTo(5f));
            Assert.That(shipped.ShareRangeCells, Is.EqualTo(40f));
            Assert.That(shipped.RegenerationTickSeconds, Is.EqualTo(5f));
            Assert.That(shipped.NpcInCombatManaPercent, Is.EqualTo(5f));
        }

        [Test]
        public void MissingOrBrokenFiles_LeaveOneLevelAndNoClass()
        {
            List<string> warnings = new();

            ProgressionTables tables = ProgressionTables.FromJson(null, "{ \"classes\": [ { \"id\": 1 } ] }", warnings.Add);

            Assert.That(tables.MaxLevel, Is.EqualTo(1));
            Assert.That(tables.Classes, Is.Empty);
            Assert.That(warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void InvalidRuleValues_KeepTheDefaultAndAreReported()
        {
            List<string> warnings = new();

            ProgressionRules rules = ProgressionRules.FromJson(
                "{ \"stat_points_per_level\": -1, \"always_known_spells\": [81, \"x\"], \"spendable_stats\": [\"luck\"] }", warnings.Add);

            Assert.That(rules.StatPointsPerLevel, Is.EqualTo(5));
            Assert.That(rules.AlwaysKnownSpells, Is.EqualTo(new[] { 81, 82, 245, 273 }));
            Assert.That(rules.IsSpendable(PrimaryStat.Strength), Is.False);
            Assert.That(warnings, Has.Some.Contains("stat_points_per_level"));
            Assert.That(warnings, Has.Some.Contains("always_known_spells"));
            Assert.That(warnings, Has.Some.Contains("luck"));
        }

        // ---- vitals per level ----

        [Test]
        public void Vitals_GrowLinearlyUpToLevelTwenty()
        {
            ClassArchetype paladin = m_Tables.FindClass(Paladin);

            Assert.That(m_Tables.MaxHealth(paladin, 1), Is.EqualTo(75));
            Assert.That(m_Tables.MaxMana(paladin, 1), Is.EqualTo(30));
            Assert.That(m_Tables.MaxHealth(paladin, 20), Is.EqualTo(1500));
            Assert.That(m_Tables.MaxMana(paladin, 20), Is.EqualTo(600));
        }

        [Test]
        public void Vitals_FromLevelTwentyOne_AreOneAndAHalfTimesAsHigh()
        {
            ClassArchetype mage = m_Tables.FindClass(Mage);

            Assert.That(m_Tables.MaxHealth(mage, 21), Is.EqualTo(1260));
            Assert.That(m_Tables.MaxMana(mage, 21), Is.EqualTo(2205));
            Assert.That(m_Tables.MaxHealth(mage, 25), Is.EqualTo(1500));
            Assert.That(m_Tables.MaxHealth(m_Tables.FindClass(Paladin), 21), Is.EqualTo(2363));   // 2362.5 rounded
        }

        // ---- regeneration ----

        [Test]
        public void InCombat_APlayerRegeneratesATenthOfTheStats()
        {
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: true, maxHealth: 200, regeneration: 30), Is.EqualTo(3));
            Assert.That(RegenerationRules.PlayerManaPerTick(m_Rules, inCombat: true, maxMana: 100, meditate: 20), Is.EqualTo(2));
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: true, maxHealth: 200, regeneration: 0), Is.EqualTo(0));
        }

        [Test]
        public void OutOfCombat_APlayerRegeneratesFivePercentPlusHalfTheStats()
        {
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: false, maxHealth: 200, regeneration: 30), Is.EqualTo(25));
            Assert.That(RegenerationRules.PlayerManaPerTick(m_Rules, inCombat: false, maxMana: 100, meditate: 20), Is.EqualTo(15));
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: false, maxHealth: 75, regeneration: 0), Is.EqualTo(4));
        }

        [Test]
        public void AnNpcRegeneratesManaOnlyInCombat()
        {
            Assert.That(RegenerationRules.NpcManaPerTick(m_Rules, inCombat: true, maxMana: 300), Is.EqualTo(15));
            Assert.That(RegenerationRules.NpcManaPerTick(m_Rules, inCombat: false, maxMana: 300), Is.EqualTo(0));
        }

        private static string ReadShipped(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }
    }
}
