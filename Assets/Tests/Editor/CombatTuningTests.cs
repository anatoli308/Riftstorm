using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Riftstorm.Game.Npc;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Combat and NPC tuning: the shipped JSON files equal the defaults in code, a changed
    /// coefficient reaches its formula, and bad input keeps the default.
    /// </summary>
    public sealed class CombatTuningTests
    {
        private CombatTuning m_SavedCombat;
        private NpcTuning m_SavedNpc;

        [SetUp]
        public void UseDefaults()
        {
            m_SavedCombat = CombatTuning.Current;
            m_SavedNpc = NpcTuning.Current;
            CombatTuning.Current = CombatTuning.Default;
            NpcTuning.Current = NpcTuning.Default;
        }

        [TearDown]
        public void RestoreSettings()
        {
            CombatTuning.Current = m_SavedCombat;
            NpcTuning.Current = m_SavedNpc;
        }

        [Test]
        public void ShippedFormulasFile_HoldsEveryKeyWithTheDefaultFromCode()
        {
            List<string> warnings = new();
            string json = ReadStreamingAsset(CombatTuningLoader.SubFolder, CombatTuningLoader.FileName);

            CombatTuning shipped = CombatTuning.FromJson(json, warnings.Add);

            Assert.That(warnings, Is.Empty);
            AssertSameValues(CombatTuning.Default, shipped);
        }

        [Test]
        public void ShippedNpcScalingFile_HoldsEveryKeyWithTheDefaultFromCode()
        {
            List<string> warnings = new();
            string json = ReadStreamingAsset(NpcCatalogLoader.SubFolder, NpcTuningLoader.FileName);

            NpcTuning shipped = NpcTuning.FromJson(json, warnings.Add);

            Assert.That(warnings, Is.Empty);
            AssertSameValues(NpcTuning.Default, shipped);
        }

        [Test]
        public void ChangedHitBase_ChangesTheHitChance()
        {
            Stats attacker = new();
            Stats victim = new();
            Assert.That(CombatFormulas.GetHitChance(attacker, victim), Is.EqualTo(95));

            CombatTuning.Current = CombatTuning.FromJson("{\"hit\":{\"base_chance_percent\":80}}", Ignore);

            Assert.That(CombatFormulas.GetHitChance(attacker, victim), Is.EqualTo(80));
        }

        [Test]
        public void ChangedArmorConstant_ChangesTheArmorReduction()
        {
            Assert.That(CombatFormulas.ApplyArmorReduction(1000, 55, 1), Is.EqualTo(500));

            CombatTuning.Current = CombatTuning.FromJson("{\"mitigation\":{\"armor_constant_per_level\":125}}", Ignore);

            Assert.That(CombatFormulas.ApplyArmorReduction(1000, 55, 1), Is.EqualTo(750));

            CombatTuning.Current = CombatTuning.FromJson("{\"mitigation\":{\"armor_constant_base\":150}}", Ignore);

            Assert.That(CombatFormulas.ApplyArmorReduction(1000, 55, 1), Is.EqualTo(750));
        }

        [Test]
        public void ChangedAgilityPerDodgePercent_ChangesTheDodgeChance()
        {
            Stats victim = new() { Agility = 100 };
            Assert.That(CombatFormulas.GetDodgeChance(victim), Is.EqualTo(10));

            CombatTuning.Current = CombatTuning.FromJson("{\"dodge\":{\"agility_per_dodge_percent\":10}}", Ignore);

            Assert.That(CombatFormulas.GetDodgeChance(victim), Is.EqualTo(15));
        }

        [Test]
        public void ChangedCombatDuration_ChangesTheCombatWindow()
        {
            CombatTuning.Current = CombatTuning.FromJson("{\"combat_state\":{\"duration_seconds\":10}}", Ignore);
            Riftstorm.Game.Combat.CombatStateTimer timer = default;

            timer.Touch(0f);

            Assert.That(timer.IsActive(9f), Is.True);
            Assert.That(timer.IsActive(10f), Is.False);
        }

        [Test]
        public void ChangedHealthPerLevel_ChangesTheDerivedNpcHealth()
        {
            Assert.That(NpcTuning.Default.DerivedHealth(10, isElite: false, isBoss: false), Is.EqualTo(150));
            Assert.That(NpcTuning.Default.DerivedHealth(10, isElite: true, isBoss: true), Is.EqualTo(4500));
            Assert.That(NpcTuning.Default.DerivedMana(10), Is.EqualTo(100));

            NpcTuning changed = NpcTuning.FromJson("{\"level_scaling\":{\"health_per_level\":20}}", Ignore);

            Assert.That(changed.DerivedHealth(10, isElite: false, isBoss: false), Is.EqualTo(250));
        }

        [Test]
        public void ChangedHealPerThreatPoint_ChangesTheHealThreat()
        {
            Assert.That(NpcThreatRules.HealThreat(10), Is.EqualTo(5));

            NpcTuning.Current = NpcTuning.FromJson("{\"threat\":{\"heal_per_threat_point\":5}}", Ignore);

            Assert.That(NpcThreatRules.HealThreat(10), Is.EqualTo(2));
        }

        [Test]
        public void InvalidValues_KeepTheDefaultAndNameTheKey()
        {
            List<string> warnings = new();
            const string json = "{"
                + "\"dodge\":{\"base_chance_percent\":5,\"agility_per_dodge_percent\":0,\"max_chance_percent\":75},"
                + "\"mitigation\":{\"armor_constant_per_level\":-5,\"max_armor_reduction_percent\":75,"
                + "\"resist_constant\":0,\"max_resist_reduction_percent\":250},"
                + "\"multipliers\":{\"critical\":NaN,\"glancing\":\"0.9\",\"block\":0.7,\"partial_resist\":0.5},"
                + "\"damage\":{\"variance_fraction\":0.1,\"min_damage\":1.5,\"strength_per_physical_damage_point\":10,"
                + "\"agility_per_ranged_damage_point\":14,\"intelligence_per_spell_damage_point\":20}}";

            CombatTuning tuning = CombatTuning.FromJson(json, warnings.Add);

            Assert.That(tuning.DodgeAgilityPerPercent, Is.EqualTo(20));
            Assert.That(tuning.ArmorConstantPerLevel, Is.EqualTo(15f));
            Assert.That(tuning.ResistConstant, Is.EqualTo(100f));
            Assert.That(tuning.MaxResistReductionPercent, Is.EqualTo(75));
            Assert.That(tuning.CritMultiplier, Is.EqualTo(2f));
            Assert.That(tuning.GlancingMultiplier, Is.EqualTo(0.7f));
            Assert.That(tuning.MinDamage, Is.EqualTo(1));
            AssertOneWarningNames(warnings, "'dodge.agility_per_dodge_percent'");
            AssertOneWarningNames(warnings, "'mitigation.armor_constant_per_level'");
            AssertOneWarningNames(warnings, "'mitigation.resist_constant'");
            AssertOneWarningNames(warnings, "'mitigation.max_resist_reduction_percent'");
            AssertOneWarningNames(warnings, "'multipliers.critical'");
            AssertOneWarningNames(warnings, "'multipliers.glancing'");
            AssertOneWarningNames(warnings, "'damage.min_damage'");
        }

        [Test]
        public void MissingAndUnknownKeys_KeepTheDefaultAndNameTheKey()
        {
            List<string> warnings = new();
            const string json = "{\"_comment\":\"x\","
                + "\"threat\":{\"_comment\":\"x\",\"heal_per_treat_point\":4},"
                + "\"corpse\":{\"visible_seconds\":12},"
                + "\"loot\":{\"gold\":1}}";

            NpcTuning tuning = NpcTuning.FromJson(json, warnings.Add);

            Assert.That(tuning.HealPerThreatPoint, Is.EqualTo(2));
            Assert.That(tuning.CorpseVisibleSeconds, Is.EqualTo(12f));
            AssertOneWarningNames(warnings, "missing key 'threat.heal_per_threat_point'");
            AssertOneWarningNames(warnings, "unknown key 'threat.heal_per_treat_point'");
            AssertOneWarningNames(warnings, "unknown group 'loot'");
            AssertOneWarningNames(warnings, "missing group 'wander'");
            Assert.That(CountWarnings(warnings, "_comment"), Is.Zero);
            Assert.That(CountWarnings(warnings, "corpse"), Is.Zero);
        }

        [Test]
        public void MinimumAboveMaximum_KeepsBothDefaults()
        {
            List<string> warnings = new();

            NpcTuning tuning = NpcTuning.FromJson(
                "{\"wander\":{\"min_pause_seconds\":9,\"max_pause_seconds\":4}}", warnings.Add);

            Assert.That(tuning.WanderMinPauseSeconds, Is.EqualTo(NpcWander.MinPauseSeconds));
            Assert.That(tuning.WanderMaxPauseSeconds, Is.EqualTo(NpcWander.MaxPauseSeconds));
            AssertOneWarningNames(warnings, "'wander.min_pause_seconds' is above");
        }

        [Test]
        public void BrokenDocument_ReturnsTheDefaultsWithOneWarning()
        {
            List<string> warnings = new();

            CombatTuning broken = CombatTuning.FromJson("{ \"hit\": ", warnings.Add);
            NpcTuning notAnObject = NpcTuning.FromJson("[1, 2]", warnings.Add);

            Assert.That(broken, Is.SameAs(CombatTuning.Default));
            Assert.That(notAnObject, Is.SameAs(NpcTuning.Default));
            Assert.That(warnings, Has.Count.EqualTo(2));
        }

        [Test]
        public void NullAssignment_SelectsTheDefaults()
        {
            CombatTuning.Current = null;
            NpcTuning.Current = null;

            Assert.That(CombatTuning.Current, Is.SameAs(CombatTuning.Default));
            Assert.That(NpcTuning.Current, Is.SameAs(NpcTuning.Default));
        }

        private static void Ignore(string warning)
        {
        }

        private static string ReadStreamingAsset(string subFolder, string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, subFolder, fileName));
        }

        private static void AssertSameValues<T>(T expected, T actual)
        {
            PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(properties, Is.Not.Empty);
            foreach (PropertyInfo property in properties)
            {
                if (property.PropertyType == typeof(StatTuning))
                {
                    AssertSameValues((StatTuning)property.GetValue(expected), (StatTuning)property.GetValue(actual));
                    continue;
                }
                Assert.That(property.GetValue(actual), Is.EqualTo(property.GetValue(expected)), property.Name);
            }
        }

        private static void AssertOneWarningNames(List<string> warnings, string text)
        {
            Assert.That(CountWarnings(warnings, text), Is.EqualTo(1), text + " in:\n" + string.Join("\n", warnings));
        }

        private static int CountWarnings(List<string> warnings, string text)
        {
            int matches = 0;
            foreach (string warning in warnings)
            {
                if (warning.IndexOf(text, StringComparison.Ordinal) >= 0) { matches++; }
            }
            return matches;
        }

        private sealed class Stats : IUnitStats
        {
            public int CurrentHp => 100;
            public int MaxHp => 100;
            public int Strength { get; set; }
            public int Agility { get; set; }
            public int Armor { get; set; }
            public int Level { get; set; } = 10;
            public float HitRadius => 0.2f;
        }
    }
}
