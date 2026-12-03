using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Rank steps of abilities: the factor rule, the defaults of the progression rules, the own
    /// <c>rank_*</c> keys of a spell, their effect on mana cost, cooldown, cast time and duration,
    /// the highest rank of a single spell and the formula tokens of the stats.
    /// </summary>
    public sealed class RankScalingTests
    {
        private const int TestEntry = 9400;
        private const float Tolerance = 1e-5f;

        private static readonly CharacterStart s_Start = new(
            healthPerLevel: 75, manaPerLevel: 30, stats: new[] { 15, 10, 5, 5, 15, 8 },
            startingStatPoints: 0, startingSkillPoints: 0,
            startingSpells: new[] { TestEntry }, startingItems: Array.Empty<StartingItem>());

        private ProgressionTables m_Tables;
        private ProgressionRules m_PreviousRules;

        [OneTimeSetUp]
        public void LoadShippedTables()
        {
            m_Tables = ProgressionTables.FromJson(ReadShipped(ProgressionLoader.LevelsFileName), Assert.Fail);
        }

        [SetUp]
        public void UseTheDefaultRules()
        {
            m_PreviousRules = ProgressionRules.Current;
            ProgressionRules.Current = ProgressionRules.Default;
        }

        [TearDown]
        public void RestoreTheRules()
        {
            ProgressionRules.Current = m_PreviousRules;
        }

        // ---- factor rule ----

        [Test]
        public void Factor_AtRankOne_IsExactlyOne()
        {
            Assert.That(RankScaling.Factor(25f, 1, 0.25f), Is.EqualTo(1f));
            Assert.That(RankScaling.Factor(-90f, 1, 0.25f), Is.EqualTo(1f));
            Assert.That(RankScaling.Factor(25f, 0, 0.25f), Is.EqualTo(1f));
        }

        [Test]
        public void Factor_ChangesByThePercentageForEveryRankAboveTheFirst()
        {
            Assert.That(RankScaling.Factor(5f, 2, 0.25f), Is.EqualTo(1.05f).Within(Tolerance));
            Assert.That(RankScaling.Factor(5f, 11, 0.25f), Is.EqualTo(1.5f).Within(Tolerance));
            Assert.That(RankScaling.Factor(-2f, 6, 0.25f), Is.EqualTo(0.9f).Within(Tolerance));
        }

        [Test]
        public void Factor_OfANegativeStep_StopsAtTheMinimum()
        {
            Assert.That(RankScaling.Factor(-10f, 8, 0.25f), Is.EqualTo(0.3f).Within(Tolerance));
            Assert.That(RankScaling.Factor(-10f, 9, 0.25f), Is.EqualTo(0.25f).Within(Tolerance));
            Assert.That(RankScaling.Factor(-10f, 50, 0.25f), Is.EqualTo(0.25f).Within(Tolerance));
        }

        [Test]
        public void Scale_RoundsKeepsZeroAndKeepsAPositiveValueAtLeastOne()
        {
            Assert.That(RankScaling.Scale(10, 5f, 2, 0.25f), Is.EqualTo(11));   // 10.5
            Assert.That(RankScaling.Scale(0, 50f, 5, 0.25f), Is.EqualTo(0));
            Assert.That(RankScaling.Scale(1, -50f, 5, 0.25f), Is.EqualTo(1));
            Assert.That(RankScaling.Scale(1000, -50f, 5, 0.25f), Is.EqualTo(250));
        }

        [Test]
        public void AdditionalTargets_AreWholeTargetsRoundedDown()
        {
            Assert.That(RankScaling.AdditionalTargets(0.5f, 1), Is.EqualTo(0));
            Assert.That(RankScaling.AdditionalTargets(0.5f, 2), Is.EqualTo(0));
            Assert.That(RankScaling.AdditionalTargets(0.5f, 4), Is.EqualTo(1));
            Assert.That(RankScaling.AdditionalTargets(0.1f, 11), Is.EqualTo(1));
            Assert.That(RankScaling.AdditionalTargets(-1f, 5), Is.EqualTo(0));
        }

        // ---- rules file ----

        [Test]
        public void ShippedRules_HoldTheCodeDefaultsOfTheRankSteps()
        {
            List<string> warnings = new();

            RankScalingRules shipped = ProgressionRules.FromJson(ReadShipped(ProgressionLoader.RulesFileName), warnings.Add).RankScaling;
            RankScalingRules defaults = ProgressionRules.Default.RankScaling;

            Assert.That(warnings, Is.Empty);
            for (int property = 0; property < RankScaling.PropertyCount; property++)
            {
                Assert.That(shipped.PercentPerRank((RankProperty)property),
                    Is.EqualTo(defaults.PercentPerRank((RankProperty)property)), ((RankProperty)property).ToString());
            }
            Assert.That(shipped.MaxTargetsPerRank, Is.EqualTo(defaults.MaxTargetsPerRank));
            Assert.That(shipped.MinFactor, Is.EqualTo(defaults.MinFactor));

            Assert.That(defaults.PercentPerRank(RankProperty.ManaCost), Is.EqualTo(5f));
            Assert.That(defaults.PercentPerRank(RankProperty.Cooldown), Is.EqualTo(-2f));
            Assert.That(defaults.PercentPerRank(RankProperty.CastTime), Is.EqualTo(-2f));
            Assert.That(defaults.PercentPerRank(RankProperty.Duration), Is.EqualTo(0f));
            Assert.That(defaults.PercentPerRank(RankProperty.Range), Is.EqualTo(0f));
            Assert.That(defaults.PercentPerRank(RankProperty.Radius), Is.EqualTo(0f));
            Assert.That(defaults.PercentPerRank(RankProperty.ProcCooldown), Is.EqualTo(0f));
            Assert.That(defaults.MaxTargetsPerRank, Is.EqualTo(0f));
            Assert.That(defaults.MinFactor, Is.EqualTo(0.25f));
        }

        [Test]
        public void InvalidRankSteps_KeepTheDefaultAndAreReported()
        {
            List<string> warnings = new();

            RankScalingRules rules = ProgressionRules.FromJson(
                "{ \"rank_scaling\": { \"mana_pct\": \"much\", \"cooldown_pct\": -10, \"min_factor\": 0 } }", warnings.Add).RankScaling;

            Assert.That(rules.PercentPerRank(RankProperty.ManaCost), Is.EqualTo(5f));
            Assert.That(rules.PercentPerRank(RankProperty.Cooldown), Is.EqualTo(-10f));
            Assert.That(rules.MinFactor, Is.EqualTo(0.25f));
            Assert.That(warnings, Has.Some.Contains("rank_scaling.mana_pct"));
            Assert.That(warnings, Has.Some.Contains("rank_scaling.min_factor"));
        }

        // ---- steps of one spell ----

        [Test]
        public void OwnStepOfASpell_BeatsTheDefault()
        {
            SpellTemplate spell = Parse("\"can_level_up\": 1, \"rank_cooldown_pct\": -10, \"rank_mana_pct\": 0");

            Assert.That(SpellRankScaling.Factor(spell, RankProperty.Cooldown, 3), Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(SpellRankScaling.Factor(spell, RankProperty.ManaCost, 3), Is.EqualTo(1f));
            Assert.That(SpellRankScaling.Factor(spell, RankProperty.CastTime, 3), Is.EqualTo(0.96f).Within(Tolerance));
        }

        [Test]
        public void DefaultStep_AppliesOnlyToSpellsWithRanks()
        {
            SpellTemplate withoutRanks = new() { Entry = TestEntry, Cooldown = 10000 };
            SpellTemplate ownStepWithoutRanks = Parse("\"rank_cooldown_pct\": -10");
            RankTestCaster caster = new() { Rank = 6 };

            Assert.That(SpellRankScaling.Factor(withoutRanks, RankProperty.Cooldown, 6), Is.EqualTo(1f));
            Assert.That(SpellRankScaling.Factor(withoutRanks, RankProperty.ManaCost, 6), Is.EqualTo(1f));
            Assert.That(SpellTimings.CooldownMs(withoutRanks, caster), Is.EqualTo(10000));
            Assert.That(SpellRankScaling.Factor(ownStepWithoutRanks, RankProperty.Cooldown, 6), Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(SpellRankScaling.Factor(ownStepWithoutRanks, RankProperty.ManaCost, 6), Is.EqualTo(1f));
            Assert.That(SpellRankScaling.Factor(null, RankProperty.Cooldown, 6), Is.EqualTo(1f));
        }

        [Test]
        public void OwnStep_FollowsTheMinimumFactorOfTheRules()
        {
            SpellTemplate spell = Parse("\"rank_cooldown_pct\": -30");
            ProgressionRules.Current = ProgressionRules.FromJson("{ \"rank_scaling\": { \"min_factor\": 0.5 } }", null);

            Assert.That(SpellRankScaling.Factor(spell, RankProperty.Cooldown, 2), Is.EqualTo(0.7f).Within(Tolerance));
            Assert.That(SpellRankScaling.Factor(spell, RankProperty.Cooldown, 4), Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void RangeRadiusProcCooldownAndTargetSteps_AreReadFromTheSpell()
        {
            SpellTemplate spell = Parse(
                "\"rank_range_pct\": 10, \"rank_radius_pct\": 2.5, \"rank_proc_cooldown_pct\": -5, \"rank_max_targets\": 0.5");
            SpellTemplate ranked = new() { Entry = TestEntry, CanLevelUp = 1 };

            Assert.That(SpellRankScaling.Factor(spell, RankProperty.Range, 3), Is.EqualTo(1.2f).Within(Tolerance));
            Assert.That(SpellRankScaling.Factor(spell, RankProperty.Radius, 3), Is.EqualTo(1.05f).Within(Tolerance));
            Assert.That(SpellRankScaling.Factor(spell, RankProperty.ProcCooldown, 3), Is.EqualTo(0.9f).Within(Tolerance));
            Assert.That(SpellRankScaling.AdditionalTargets(spell, 5), Is.EqualTo(2));
            Assert.That(SpellRankScaling.AdditionalTargets(spell, 1), Is.EqualTo(0));
            Assert.That(SpellRankScaling.AdditionalTargets(ranked, 10), Is.EqualTo(0));
            Assert.That(ranked.RankSteps, Is.SameAs(SpellRankSteps.None));
            Assert.That(spell.RankSteps.TryGetPercent(RankProperty.ManaCost, out _), Is.False);
        }

        // ---- mana cost, cooldown, cast time, duration ----

        [Test]
        public void AtRankOne_ManaCooldownCastTimeAndDurationAreTheDataValues()
        {
            SpellTemplate spell = RankedSpell();
            RankTestCaster caster = new() { Rank = 1 };

            Assert.That(SpellUtils.CalculateManaCost(spell, caster), Is.EqualTo(100));
            Assert.That(SpellTimings.CooldownMs(spell, caster), Is.EqualTo(10000));
            Assert.That(SpellTimings.CastTimeMs(spell, caster), Is.EqualTo(2000));
            Assert.That(SpellUtils.CalculateDuration(spell, caster), Is.EqualTo(8000));
            Assert.That(SpellTimings.CooldownMs(spell, null), Is.EqualTo(10000));
            Assert.That(SpellUtils.CalculateManaCost(spell, null), Is.EqualTo(100));
        }

        [Test]
        public void AHigherRank_CostsMoreManaAndShortensCooldownAndCastTime()
        {
            SpellTemplate spell = RankedSpell();
            RankTestCaster caster = new() { Rank = 6 };

            Assert.That(SpellUtils.CalculateManaCost(spell, caster), Is.EqualTo(125));    // +5 % x 5
            Assert.That(SpellTimings.CooldownMs(spell, caster), Is.EqualTo(9000));        // -2 % x 5
            Assert.That(SpellTimings.CastTimeMs(spell, caster), Is.EqualTo(1800));
            Assert.That(SpellUtils.CalculateDuration(spell, caster), Is.EqualTo(8000));   // default 0 %
        }

        [Test]
        public void ManaStep_ScalesTheFormulaAndThePercentOfMaximumManaTogether()
        {
            SpellTemplate spell = RankedSpell();
            spell.ManaPct = 10f;
            RankTestCaster caster = new() { Rank = 3, MaxMana = 200 };

            // (100 + 10 % of 200) x 1.10
            Assert.That(SpellUtils.CalculateManaCost(spell, caster), Is.EqualTo(132));
        }

        [Test]
        public void RankStep_AppliesBeforeTheCasterStats()
        {
            SpellTemplate spell = RankedSpell();
            RankTestCaster caster = new() { Rank = 6, CooldownReduction = 20, CastSpeed = 25 };

            Assert.That(SpellTimings.CooldownMs(spell, caster), Is.EqualTo(SpeedRules.CooldownMs(9000, 20)));
            Assert.That(SpellTimings.CastTimeMs(spell, caster), Is.EqualTo(SpeedRules.CastTimeMs(1800, 25)));
            Assert.That(SpellTimings.RankedCooldownMs(spell, 6), Is.EqualTo(9000));
        }

        [Test]
        public void AnExplicitRank_ReplacesTheRankOfTheCaster()
        {
            SpellTemplate spell = RankedSpell();
            spell.DurationFormula = "value+(splvl*1000)";
            RankTestCaster caster = new() { Rank = 1 };

            Assert.That(SpellUtils.CalculateManaCost(spell, caster, 6), Is.EqualTo(125));
            Assert.That(SpellTimings.CooldownMs(spell, caster, 6), Is.EqualTo(9000));
            Assert.That(SpellTimings.CastTimeMs(spell, caster, 6), Is.EqualTo(1800));
            Assert.That(SpellUtils.CalculateDuration(spell, caster, 6), Is.EqualTo(14000));
            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), caster, 6), Is.EqualTo(80));
            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), caster), Is.EqualTo(55));
        }

        [Test]
        public void DurationStep_ScalesTheResultOfTheFormula()
        {
            SpellTemplate spell = Parse(
                "\"can_level_up\": 1, \"duration\": 4000, \"duration_formula\": \"value+(splvl*1000)\", \"rank_duration_pct\": 10");

            Assert.That(SpellUtils.CalculateDuration(spell, new RankTestCaster { Rank = 1 }), Is.EqualTo(5000));
            // (4000 + 3 x 1000) x 1.2
            Assert.That(SpellUtils.CalculateDuration(spell, new RankTestCaster { Rank = 3 }), Is.EqualTo(8400));
        }

        [Test]
        public void DurationStep_LeavesAPermanentEffectPermanent()
        {
            SpellTemplate spell = Parse("\"can_level_up\": 1, \"rank_duration_pct\": 50");

            Assert.That(SpellUtils.CalculateDuration(spell, new RankTestCaster { Rank = 5 }), Is.EqualTo(0));
        }

        [Test]
        public void AnAutoAttack_KeepsItsWindUpAtEveryRank()
        {
            SpellTemplate attack = new()
            {
                Entry = TestEntry,
                CanLevelUp = 1,
                CastTime = 500,
                Effect1 = SpellEffect.MeleeAtk,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };

            Assert.That(SpellTimings.CastTimeMs(attack, new RankTestCaster { Rank = 8, CastSpeed = 50 }), Is.EqualTo(500));
        }

        // ---- highest rank of a spell ----

        [Test]
        public void OwnMaxRankAboveTheGlobalMaximum_CanBeReached()
        {
            const int ownMaxRank = 15;
            CharacterProgress progress = NewCharacter(ProgressionRules.Default);
            progress.SetLevel(25);

            for (int rank = 2; rank <= ownMaxRank; rank++)
            {
                Assert.That(progress.RaiseSpellRank(TestEntry, true, SpellPointPool.Skill, ownMaxRank),
                    Is.EqualTo(ProgressionResult.Ok), "rank " + rank);
            }

            Assert.That(progress.GetSpellRank(TestEntry), Is.EqualTo(ownMaxRank));
            Assert.That(progress.RaiseSpellRank(TestEntry, true, SpellPointPool.Skill, ownMaxRank),
                Is.EqualTo(ProgressionResult.RankAtMaximum));
            Assert.That(new KnownSpell(TestEntry, ownMaxRank).Rank, Is.EqualTo(ownMaxRank));
            Assert.That(SpellRankRules.RankOf(new RankTestCaster { Rank = ownMaxRank }, TestEntry), Is.EqualTo(ownMaxRank));
        }

        [Test]
        public void OwnMaxRank_IsStillLimitedByTheCharacterLevel()
        {
            CharacterProgress progress = NewCharacter(ProgressionRules.Default);
            progress.SetLevel(12);
            progress.GrantPoints(0, 20);

            for (int rank = 2; rank <= 12; rank++)
            {
                Assert.That(progress.RaiseSpellRank(TestEntry, true, SpellPointPool.Skill, 15), Is.EqualTo(ProgressionResult.Ok));
            }

            Assert.That(progress.RaiseSpellRank(TestEntry, true, SpellPointPool.Skill, 15),
                Is.EqualTo(ProgressionResult.RankNeedsLevel));
            Assert.That(progress.GetSpellRank(TestEntry), Is.EqualTo(12));
        }

        [Test]
        public void SpellWithoutMaxRank_StopsAtTheGlobalMaximum()
        {
            ProgressionRules low = ProgressionRules.FromJson("{ \"max_spell_rank\": 3 }", null);
            CharacterProgress progress = NewCharacter(low);
            progress.SetLevel(25);

            Assert.That(progress.RaiseSpellRank(TestEntry, true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.RaiseSpellRank(TestEntry, true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.RaiseSpellRank(TestEntry, true), Is.EqualTo(ProgressionResult.RankAtMaximum));
            Assert.That(progress.HighestRank(0), Is.EqualTo(3));
            Assert.That(progress.HighestRank(2), Is.EqualTo(2));
            Assert.That(progress.HighestRank(15), Is.EqualTo(15));
        }

        [Test]
        public void EveryRank_StopsAtTheTechnicalCeiling()
        {
            List<string> warnings = new();
            CharacterProgress progress = NewCharacter(ProgressionRules.Default);

            Assert.That(ProgressionRules.HighestSupportedSpellRank, Is.EqualTo(100));
            Assert.That(SpellRankRules.MaxRank, Is.EqualTo(ProgressionRules.HighestSupportedSpellRank));
            Assert.That(progress.HighestRank(500), Is.EqualTo(100));
            Assert.That(ProgressionRules.FromJson("{ \"max_spell_rank\": 100 }", null).MaxSpellRank, Is.EqualTo(100));
            Assert.That(ProgressionRules.FromJson("{ \"max_spell_rank\": 101 }", warnings.Add).MaxSpellRank, Is.EqualTo(10));
            Assert.That(warnings, Has.Some.Contains("max_spell_rank"));
            Assert.That(new KnownSpell(TestEntry, 300).Rank, Is.EqualTo(100));
        }

        // ---- formula tokens ----

        [Test]
        public void StatTokens_ReadAgilityFortitudeAndThePowers()
        {
            SpellFormulaContext context = new(clvl: 1, splvl: 1, agi: 2, frt: 3, ap: 5, rp: 7, sp: 11, healP: 13);

            Assert.That(SpellFormulaEvaluator.Evaluate("AGI", context), Is.EqualTo(2));
            Assert.That(SpellFormulaEvaluator.Evaluate("FRT", context), Is.EqualTo(3));
            Assert.That(SpellFormulaEvaluator.Evaluate("AP", context), Is.EqualTo(5));
            Assert.That(SpellFormulaEvaluator.Evaluate("RP", context), Is.EqualTo(7));
            Assert.That(SpellFormulaEvaluator.Evaluate("SP", context), Is.EqualTo(11));
            Assert.That(SpellFormulaEvaluator.Evaluate("HEALP", context), Is.EqualTo(13));
            Assert.That(SpellFormulaEvaluator.Evaluate("(AGI+FRT)*AP+RP*SP-HEALP", context), Is.EqualTo(89));
        }

        [Test]
        public void SpellPowerToken_IsNotTheRankToken()
        {
            SpellFormulaContext context = new(clvl: 1, splvl: 3, sp: 40);

            Assert.That(SpellFormulaEvaluator.Evaluate("SP+splvl", context), Is.EqualTo(43));
            Assert.That(SpellFormulaEvaluator.Evaluate("splvl", context), Is.EqualTo(3));
            Assert.That(SpellFormulaEvaluator.Evaluate("sp", context), Is.EqualTo(3), "legacy alias of the rank");
            Assert.That(SpellFormulaEvaluator.Evaluate("SPL+1", context), Is.EqualTo(1), "unknown identifier is 0");
            Assert.That(SpellFormulaEvaluator.Evaluate("HEAL+AP1", context), Is.EqualTo(0));
        }

        [Test]
        public void ContextCopies_KeepEveryStat()
        {
            SpellFormulaContext context = new(4, 2, 9, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

            SpellFormulaContext copy = context.WithRank(5).WithValue(20);

            Assert.That(SpellFormulaEvaluator.Evaluate("clvl+STR+INT+WIL+CUR+AGI+FRT+AP+RP+SP+HEALP", copy), Is.EqualTo(59));
            Assert.That(copy.Splvl, Is.EqualTo(5));
            Assert.That(copy.Value, Is.EqualTo(20));
        }

        [Test]
        public void Formula_ReadsTheStatsOfTheCaster()
        {
            SpellTemplate spell = RankedSpell();
            spell.Effect1ScaleFormula = "AGI+(FRT*10)+(AP*100)+(RP*1000)+(SP*10000)+(HEALP*100000)";
            RankTestCaster caster = new()
            {
                Agility = 1, Fortitude = 2, AttackPower = 3, RangedPower = 4, SpellPower = 5, HealingPower = 6,
            };

            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), caster), Is.EqualTo(654321));
            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), null), Is.EqualTo(0));
        }

        // ---- helpers ----

        /// <summary>Ranked damage spell: mana 100, cooldown 10 s, cast time 2 s, duration 8 s, value 50 + 5 per rank.</summary>
        private static SpellTemplate RankedSpell()
        {
            return new SpellTemplate
            {
                Entry = TestEntry,
                CanLevelUp = 1,
                ManaFormula = "100",
                Cooldown = 10000,
                CastTime = 2000,
                Duration = 8000,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)SpellSchool.Fire,
                Effect1Data2 = 50,
                Effect1ScaleFormula = "value+(splvl*5)",
            };
        }

        /// <summary>Spell with the entry <see cref="TestEntry"/> and <paramref name="fields"/> as further JSON fields.</summary>
        private static SpellTemplate Parse(string fields)
        {
            string json = $"{{ \"{TestEntry}\": {{ \"entry\": {TestEntry}, \"cooldown\": 10000, {fields} }} }}";
            return SpellDataOverlay.ParseMerged<SpellTemplate>(json, null)[TestEntry.ToString()];
        }

        private CharacterProgress NewCharacter(ProgressionRules rules)
        {
            CharacterProgress progress = new(m_Tables, rules);
            progress.Reset(s_Start);
            return progress;
        }

        private static string ReadShipped(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }
    }

    /// <summary>Caster with settable rank, level and stats for the rank and formula tests.</summary>
    internal sealed class RankTestCaster : ICombatUnit, IUnitStats
    {
        /// <summary>Rank reported for every spell.</summary>
        public int Rank { get; set; } = SpellRankRules.DefaultRank;

        public int Level { get; set; } = 1;
        public int Strength { get; set; }
        public int Agility { get; set; }
        public int Intelligence { get; set; }
        public int Willpower { get; set; }
        public int Courage { get; set; }
        public int Fortitude { get; set; }
        public int AttackPower { get; set; }
        public int RangedPower { get; set; }
        public int SpellPower { get; set; }
        public int HealingPower { get; set; }
        public int CastSpeed { get; set; }
        public int CooldownReduction { get; set; }
        public int Armor => 0;
        public int CurrentHp => Health;
        public int MaxHp => MaxHealth;
        public float HitRadius => 0.2f;

        public ulong Guid => 0UL;
        public int Health => 100;
        public int MaxHealth => 100;
        public int Mana { get; private set; } = 100;
        public int MaxMana { get; set; } = 100;
        public Vector3 Position { get; set; }
        public Vector3 Forward => Vector3.down;
        public bool IsStunned => false;
        public bool IsSilenced => false;
        public bool IsRooted => false;
        public bool IsDead => false;
        public bool IsPlayer => true;
        public int FactionId => 1;
        public AuraManager Auras => null;
        public CooldownManager Cooldowns => null;
        public IUnitStats Stats => this;
        public bool IsImpulseActive => false;

        public int GetSpellRank(int spellEntry) => Rank;
        public void TakeDamage(int amount, ICombatUnit attacker) { }
        public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker) { }
        public void Heal(int amount, ICombatUnit source) { }
        public bool ServerRevive(int health, int mana) => false;
        public void SetMana(int amount) => Mana = amount;
        public void ServerTeleportTo(Vector3 position) { }
        public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
        public void RegisterImpulseCompletion(Action onComplete) { }
        public void ServerInterruptCast() { }
        public void AddIncomingThreat(ICombatUnit source, int amount) { }
    }
}
