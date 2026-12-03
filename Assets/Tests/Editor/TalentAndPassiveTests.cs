using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Passive abilities (kept aura, refusals), the talent point pool and the talents shipped in the
    /// spell overlay.
    /// </summary>
    public sealed class TalentAndPassiveTests
    {
        private const int PassiveEntry = 9300;
        private const int TalentEntry = 9301;
        private const int FirstTalentEntry = 1100;
        private const int LastTalentRangeEntry = 1119;
        private const int MaxShippedTalentRank = 5;
        private const long HealthPercentMask = 1L << 60;

        private static readonly int[] s_ShippedTalents = { 1100, 1101, 1102, 1103, 1104, 1105 };
        private static readonly int[] s_ShippedProcSpells = { 1106, 1107 };

        private static readonly CharacterStart s_Start = new(
            healthPerLevel: 75, manaPerLevel: 30, stats: new[] { 15, 10, 5, 5, 15, 8 },
            startingStatPoints: 0, startingSkillPoints: 0,
            startingSpells: new[] { 13 }, startingItems: System.Array.Empty<StartingItem>());

        private ProgressionTables m_Tables;

        [OneTimeSetUp]
        public void LoadShippedTables()
        {
            SpellCatalogLoader.ResetCacheForTesting();
            m_Tables = ProgressionTables.FromJson(ReadShipped(ProgressionLoader.LevelsFileName), Assert.Fail);
        }

        // ---- passive abilities ----

        [Test]
        public void Passive_AppliedOnLearn_IsAnEndlessAuraThatCannotBeDispelled()
        {
            TalentTestUnit unit = new();

            Assert.That(PassiveAbilities.Apply(unit, TalentTestSpells.PassiveStrength(PassiveEntry)), Is.True);

            Aura aura = unit.Auras.GetAura(PassiveEntry);
            Assert.That(aura, Is.Not.Null);
            Assert.That(aura.MaxDurationMs, Is.EqualTo(0));
            Assert.That(aura.Flags & AuraFlags.Passive, Is.EqualTo(AuraFlags.Passive));
            Assert.That(unit.Auras.GetStatFlatModifierTotal(TalentTestSpells.StrengthMask), Is.EqualTo(3));
            Assert.That(unit.Auras.RemoveDispellable(removePositive: true), Is.EqualTo(0));
            Assert.That(unit.Auras.RemoveDispellable(removePositive: false), Is.EqualTo(0));
            unit.Auras.Update(600000);
            Assert.That(unit.Auras.HasAura(PassiveEntry), Is.True);
        }

        [Test]
        public void Passive_ReappliedOnRankChange_CarriesTheNewValueInOneAura()
        {
            TalentTestUnit unit = new();
            SpellTemplate passive = TalentTestSpells.PassiveStrength(PassiveEntry);
            PassiveAbilities.Apply(unit, passive);

            unit.Rank = 4;
            PassiveAbilities.Apply(unit, passive);

            Assert.That(unit.Auras.Count, Is.EqualTo(1));
            Assert.That(unit.Auras.GetStatFlatModifierTotal(TalentTestSpells.StrengthMask), Is.EqualTo(12));
        }

        [Test]
        public void Passive_SurvivesDeathAndIsRemovedWhenUnlearned()
        {
            TalentTestUnit unit = new();
            PassiveAbilities.Apply(unit, TalentTestSpells.PassiveStrength(PassiveEntry));
            unit.Auras.ApplyAuraFromSpell(unit, TalentTestSpells.SelfBuff(), 1);

            unit.Auras.ClearAll();

            Assert.That(AuraDeathRules.SurvivesDeath(unit.Auras.GetAura(PassiveEntry)), Is.True);
            Assert.That(unit.Auras.HasAura(PassiveEntry), Is.True);
            Assert.That(unit.Auras.HasAura(TalentTestSpells.SelfBuffEntry), Is.False);

            PassiveAbilities.Remove(unit, PassiveEntry);
            Assert.That(unit.Auras.HasAura(PassiveEntry), Is.False);
        }

        [Test]
        public void Passive_IsRefusedAsACastAndAsABarSlot()
        {
            TalentTestUnit unit = new();
            SpellTemplate passive = TalentTestSpells.PassiveStrength(PassiveEntry);
            SpellTemplate byAttribute = new() { Entry = 9302, Attributes = SpellAttributes.Passive, Effect1 = SpellEffect.ApplyAura };

            Assert.That(SpellCaster.Validate(unit, passive, unit), Is.EqualTo(CastResult.PassiveSpell));
            Assert.That(SpellCaster.ValidateIgnoringCooldowns(unit, passive, unit), Is.EqualTo(CastResult.PassiveSpell));
            Assert.That(SpellCaster.ValidateRelease(unit, passive, unit), Is.EqualTo(CastResult.PassiveSpell));
            Assert.That(PassiveAbilities.CanBeCast(passive), Is.False);
            Assert.That(PassiveAbilities.CanBeCast(byAttribute), Is.False);
            Assert.That(PassiveAbilities.CanBeCast(TalentTestSpells.SelfBuff()), Is.True);
            Assert.That(PassiveAbilities.CanBeCast(null), Is.False);
            Assert.That(PassiveAbilities.Apply(unit, TalentTestSpells.SelfBuff()), Is.False, "only passive abilities are kept");
            Assert.That(CastResultStrings.Get(CastResult.PassiveSpell), Is.EqualTo("That ability is passive."));
        }

        [Test]
        public void Passive_Sync_AppliesEveryKnownPassiveAtItsRank()
        {
            TalentTestUnit unit = new() { Rank = 2 };
            Dictionary<int, int> known = new() { { 81, 1 }, { 1100, 2 }, { 1005, 1 } };

            Assert.That(PassiveAbilities.Sync(unit, known), Is.EqualTo(1));

            Assert.That(unit.Auras.Count, Is.EqualTo(1));
            Assert.That(unit.Auras.GetStatFlatModifierTotal(HealthPercentMask), Is.EqualTo(4));
        }

        // ---- talent points ----

        [Test]
        public void TalentPoints_AreGrantedPerLevelAndStartAtTheRuleValue()
        {
            CharacterProgress progress = NewCharacter(ProgressionRules.Default);
            Assert.That(progress.TalentPoints, Is.EqualTo(0));

            progress.SetLevel(4);
            Assert.That(progress.TalentPoints, Is.EqualTo(3));
            Assert.That(progress.SkillPoints, Is.EqualTo(3));

            ProgressionRules generous = ProgressionRules.FromJson(
                "{ \"talent_points_per_level\": 3, \"starting_talent_points\": 2 }", null);
            CharacterProgress rich = NewCharacter(generous);
            rich.AddExperience(100);
            Assert.That(rich.TalentPoints, Is.EqualTo(5));
        }

        [Test]
        public void Talent_IsLearnedWithATalentPoint_AnAbilityWithASkillPoint()
        {
            CharacterProgress progress = NewCharacter(ProgressionRules.Default);
            progress.GrantPoints(0, 1);

            Assert.That(progress.LearnSpell(TalentEntry, true, SpellPointPool.Talent), Is.EqualTo(ProgressionResult.NoTalentPoints));
            Assert.That(progress.SkillPoints, Is.EqualTo(1));

            progress.GrantPoints(0, 0, 1);
            Assert.That(progress.LearnSpell(TalentEntry, true, SpellPointPool.Talent), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.TalentPoints, Is.EqualTo(0));
            Assert.That(progress.SkillPoints, Is.EqualTo(1));

            Assert.That(progress.LearnSpell(500, true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.LearnSpell(501, true), Is.EqualTo(ProgressionResult.NoSkillPoints));
        }

        [Test]
        public void TalentRank_UsesTalentPointsAndStopsAtItsMaxRank()
        {
            CharacterProgress progress = NewCharacter(ProgressionRules.Default);
            progress.GrantPoints(0, 0, 1);
            progress.LearnSpell(TalentEntry, true, SpellPointPool.Talent);

            Assert.That(progress.RaiseSpellRank(TalentEntry, true, SpellPointPool.Talent, MaxShippedTalentRank),
                Is.EqualTo(ProgressionResult.RankNeedsLevel));

            progress.SetLevel(25);
            int skillPoints = progress.SkillPoints;
            for (int rank = 2; rank <= MaxShippedTalentRank; rank++)
            {
                Assert.That(progress.RaiseSpellRank(TalentEntry, true, SpellPointPool.Talent, MaxShippedTalentRank),
                    Is.EqualTo(ProgressionResult.Ok));
            }
            Assert.That(progress.GetSpellRank(TalentEntry), Is.EqualTo(MaxShippedTalentRank));
            Assert.That(progress.TalentPoints, Is.EqualTo(24 - 4));
            Assert.That(progress.SkillPoints, Is.EqualTo(skillPoints));
            Assert.That(progress.RaiseSpellRank(TalentEntry, true, SpellPointPool.Talent, MaxShippedTalentRank),
                Is.EqualTo(ProgressionResult.RankAtMaximum));
            Assert.That(progress.HighestRank(0), Is.EqualTo(10));
            Assert.That(progress.HighestRank(20), Is.EqualTo(10));
        }

        [Test]
        public void TalentRank_WithoutTalentPoints_NamesTheMissingPool()
        {
            CharacterProgress progress = NewCharacter(ProgressionRules.FromJson("{ \"talent_points_per_level\": 0 }", null));
            progress.SetLevel(5);
            progress.GrantPoints(0, 0, 1);
            progress.LearnSpell(TalentEntry, true, SpellPointPool.Talent);

            Assert.That(progress.CheckRaiseSpellRank(TalentEntry, true, SpellPointPool.Talent, MaxShippedTalentRank),
                Is.EqualTo(ProgressionResult.NoTalentPoints));
            Assert.That(ProgressionResultStrings.Get(ProgressionResult.NoTalentPoints), Is.EqualTo("No talent points left."));
        }

        [Test]
        public void LearnRules_ChooseThePoolByTabAndPassive()
        {
            SpellTemplate talent = new() { Entry = 990, AbilitiesTab = 2, PassiveFlag = 1, MaxRank = 5, Effect1 = SpellEffect.ApplyAura };
            SpellTemplate ability = new() { Entry = 991, AbilitiesTab = 1, Effect1 = SpellEffect.SchoolDamage };
            SpellTemplate activeOnTalentTab = new() { Entry = 992, AbilitiesTab = 2, Effect1 = SpellEffect.SchoolDamage };

            Assert.That(SpellLearnRules.IsTalent(talent), Is.True);
            Assert.That(SpellLearnRules.IsLearnable(talent), Is.True);
            Assert.That(SpellLearnRules.PoolOf(talent), Is.EqualTo(SpellPointPool.Talent));
            Assert.That(SpellLearnRules.MaxRankOf(talent), Is.EqualTo(5));
            Assert.That(SpellLearnRules.PoolOf(ability), Is.EqualTo(SpellPointPool.Skill));
            Assert.That(SpellLearnRules.MaxRankOf(ability), Is.EqualTo(0));
            Assert.That(SpellLearnRules.IsLearnable(activeOnTalentTab), Is.False);
            Assert.That(SpellLearnRules.PoolOf(null), Is.EqualTo(SpellPointPool.Skill));
        }

        [Test]
        public void OwnerState_CarriesTalentPointsToTheMirror()
        {
            CharacterProgress server = NewCharacter(ProgressionRules.Default);
            server.GrantPoints(0, 0, 7);

            CharacterProgress mirror = new(m_Tables, ProgressionRules.Default);
            OwnerProgressState.From(server).CopyTo(mirror, server.Level);

            Assert.That(mirror.TalentPoints, Is.EqualTo(7));
            Assert.That(OwnerProgressState.From(server).Equals(OwnerProgressState.From(mirror)), Is.True);
            server.GrantPoints(0, 0, 1);
            Assert.That(OwnerProgressState.From(server).Equals(OwnerProgressState.From(mirror)), Is.False);
        }

        [Test]
        public void ShippedRulesFile_HoldsTheCodeDefaultsOfTheTalentPool()
        {
            ProgressionRules shipped = ProgressionRules.FromJson(ReadShipped(ProgressionLoader.RulesFileName), Assert.Fail);

            Assert.That(shipped.TalentPointsPerLevel, Is.EqualTo(ProgressionRules.Default.TalentPointsPerLevel));
            Assert.That(shipped.StartingTalentPoints, Is.EqualTo(ProgressionRules.Default.StartingTalentPoints));
            Assert.That(ProgressionRules.Default.TalentPointsPerLevel, Is.EqualTo(1));
            Assert.That(ProgressionRules.Default.StartingTalentPoints, Is.EqualTo(0));
        }

        // ---- shipped talents ----

        [TestCaseSource(nameof(s_ShippedTalents))]
        public void ShippedTalent_LoadsIsLearnableWithTalentPointsAndExecutable(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(spell, Is.Not.Null);
            Assert.That(entry, Is.InRange(FirstTalentEntry, LastTalentRangeEntry));
            Assert.That(SpellLearnRules.IsTalent(spell), Is.True);
            Assert.That(SpellLearnRules.IsLearnable(spell), Is.True);
            Assert.That(SpellLearnRules.HasRanks(spell), Is.True);
            Assert.That(spell.MaxRank, Is.InRange(1, MaxShippedTalentRank));
            Assert.That(PassiveAbilities.CanBeCast(spell), Is.False);
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                Assert.That(AuraFactory.IsApplyAuraEffect(effect.Effect), Is.True, "slot " + slot + " is not an aura");
                if (!SpellEffectValueRules.IsSpellProc(effect))
                {
                    continue;
                }
                SpellTemplate triggered = SpellCatalogLoader.GetTemplateOrNull(spell.GetProc(slot).SpellEntry);
                Assert.That(triggered, Is.Not.Null, "proc spell of slot " + slot);
                Assert.That(SpellEffectSupport.HasSupportedEffect(triggered), Is.True);
                Assert.That(effect.Data2, Is.GreaterThan(0), "no event flag");
            }
        }

        [TestCaseSource(nameof(s_ShippedTalents))]
        public void ShippedTalent_HasAnIconAndATooltipWithoutOpenTokens_AndGrowsWithItsRank(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);
            TalentTestUnit low = new() { Rank = 1 };
            TalentTestUnit high = new() { Rank = spell.MaxRank };

            Assert.That(File.Exists(Path.Combine(Application.dataPath, "Art", "spell_icons", spell.Icon)), Is.True, spell.Icon);
            Assert.That(spell.Description, Is.Not.Empty);
            Assert.That(SpellTooltipFormatter.Format(spell.Description, spell, null), Does.Not.Contain("$"));
            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), low), Is.GreaterThan(0));
            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), high),
                Is.GreaterThan(SpellUtils.CalculateEffectValue(spell.GetEffect(1), low)));
        }

        [TestCaseSource(nameof(s_ShippedProcSpells))]
        public void ShippedProcSpell_IsExecutableAndNotLearnable(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(spell, Is.Not.Null);
            Assert.That(SpellEffectSupport.HasSupportedEffect(spell), Is.True);
            Assert.That(SpellLearnRules.IsLearnable(spell), Is.False);
            Assert.That(spell.IsPassive, Is.False);
            Assert.That(spell.Duration, Is.GreaterThan(0));
            Assert.That(File.Exists(Path.Combine(Application.dataPath, "Art", "spell_icons", spell.Icon)), Is.True, spell.Icon);
            Assert.That(SpellTooltipFormatter.Format(spell.Description, spell, null), Does.Not.Contain("$"));
        }

        [TestCase(1, 6)]
        [TestCase(5, 14)]
        public void ChainLightningStrikes_ProcsShockOnMeleeHitsWithFourPlusTwoPerRankPercent(int rank, int chance)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(1103);
            SpellProcData proc = spell.GetProc(1);

            Assert.That(spell.GetEffect(1).Data2, Is.EqualTo((long)ProcFlags.HolderDealtMeleeDamage));
            Assert.That(proc.SpellEntry, Is.EqualTo(1005));
            Assert.That(proc.CooldownMs, Is.EqualTo(3000));
            Assert.That(proc.Target, Is.EqualTo(ProcTarget.Other));
            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), new TalentTestUnit { Rank = rank }), Is.EqualTo(chance));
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
}
