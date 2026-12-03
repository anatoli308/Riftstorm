using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// The talents shipped in the spell overlay and the spells their procs cast: data checks over
    /// every entry and the behaviour of representative talents through the proc engine.
    /// </summary>
    public sealed class TalentContentTests
    {
        private const int FirstTalentEntry = 1100;
        private const int LastTalentEntry = 1199;
        private const int HighestShippedTalentRank = 15;
        private const int OtherFaction = 2;
        private const int LowStat = 10;
        private const int HighStat = 100;
        private const string RankToken = "splvl";

        private ProgressionRules m_PreviousRules;

        private static Dictionary<string, SpellTemplate> Overlay()
        {
            string table = Path.Combine(Application.streamingAssetsPath, "spells", "_templates.json");
            return SpellDataOverlay.ParseMerged<SpellTemplate>(File.ReadAllText(SpellDataOverlay.OverlayPath(table)), null);
        }

        /// <summary>Entries of the overlay from 1100 on that are talents (<paramref name="talents"/>) or the spells procs cast.</summary>
        private static IEnumerable<int> EntriesFrom1100(bool talents)
        {
            foreach (SpellTemplate spell in Overlay().Values)
            {
                if (spell.Entry >= FirstTalentEntry && SpellLearnRules.IsTalent(spell) == talents)
                {
                    yield return spell.Entry;
                }
            }
        }

        private static IEnumerable<int> Talents() => EntriesFrom1100(talents: true);

        private static IEnumerable<int> TriggeredSpells() => EntriesFrom1100(talents: false);

        [OneTimeSetUp]
        public void LoadCatalog()
        {
            SpellCatalogLoader.ResetCacheForTesting();
        }

        [SetUp]
        public void UseDefaultRulesAndACertainRoll()
        {
            m_PreviousRules = ProgressionRules.Current;
            ProgressionRules.Current = ProgressionRules.Default;
            ProcEngine.RollSource = () => 0;
            ProcEngine.TimeSource = () => 100.0;
        }

        [TearDown]
        public void RestoreSources()
        {
            ProcEngine.ResetSources();
            ProgressionRules.Current = m_PreviousRules;
        }

        // ---- data of every talent ----

        [Test]
        public void OverlayShipsTalentsWithDifferentRankCounts()
        {
            HashSet<int> rankCounts = new();
            int count = 0;
            foreach (int entry in Talents())
            {
                count++;
                rankCounts.Add(SpellCatalogLoader.GetTemplateOrNull(entry).MaxRank);
            }

            Assert.That(count, Is.GreaterThanOrEqualTo(40));
            Assert.That(rankCounts, Is.SupersetOf(new[] { 3, 5, 10, 15 }));
        }

        [TestCaseSource(nameof(Talents))]
        public void Talent_IsLearnableWithTalentPointsAndHasIconAndTooltip(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(spell, Is.Not.Null);
            Assert.That(entry, Is.InRange(FirstTalentEntry, LastTalentEntry));
            Assert.That(SpellLearnRules.IsLearnable(spell), Is.True);
            Assert.That(SpellLearnRules.PoolOf(spell), Is.EqualTo(SpellPointPool.Talent));
            Assert.That(SpellLearnRules.HasRanks(spell), Is.True);
            Assert.That(spell.MaxRank, Is.InRange(1, HighestShippedTalentRank));
            Assert.That(PassiveAbilities.CanBeCast(spell), Is.False);
            Assert.That(IconExists(spell), Is.True, spell.Icon);
            Assert.That(spell.Description, Is.Not.Empty);
            Assert.That(SpellTooltipFormatter.Format(spell.Description, spell, new TalentTestUnit()), Does.Not.Contain("$"));
            Assert.That(
                SpellTooltipFormatter.Format(spell.Description, spell, new TalentTestUnit { Rank = spell.MaxRank }),
                Does.Not.Contain("$"));
        }

        [TestCaseSource(nameof(Talents))]
        public void Talent_EverySlotGrowsWithTheRank(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);
            TalentTestUnit low = new();
            TalentTestUnit high = new() { Rank = spell.MaxRank };

            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                string label = "slot " + slot;
                Assert.That(AuraFactory.IsApplyAuraEffect(effect.Effect), Is.True, label + " is not an aura");
                int atFirstRank = Math.Abs(SpellUtils.CalculateEffectValue(effect, low));
                int atHighestRank = Math.Abs(SpellUtils.CalculateEffectValue(effect, high));
                Assert.That(atFirstRank, Is.GreaterThan(0), label);

                if (!SpellEffectValueRules.IsSpellProc(effect))
                {
                    Assert.That(atHighestRank, Is.GreaterThan(atFirstRank), label);
                    continue;
                }
                SpellTemplate triggered = SpellCatalogLoader.GetTemplateOrNull(spell.GetProc(slot).SpellEntry);
                Assert.That(triggered, Is.Not.Null, label + ": proc spell");
                Assert.That(effect.Data2, Is.GreaterThan(0), label + ": no event flag");
                Assert.That(atFirstRank, Is.InRange(1, ProcEngine.FullChancePercent), label + ": chance");
                Assert.That(atHighestRank, Is.InRange(atFirstRank, ProcEngine.FullChancePercent), label + ": chance");
                Assert.That(atHighestRank > atFirstRank || UsesRank(triggered), Is.True,
                    label + ": neither the chance nor the triggered spell changes with the rank");
            }
        }

        [TestCaseSource(nameof(Talents))]
        public void Talent_ProcSpellIsAcceptedForTheUnitTheEventNames(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);
            TalentTestUnit holder = new();

            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (!SpellEffectValueRules.IsSpellProc(effect))
                {
                    continue;
                }
                SpellProcData proc = spell.GetProc(slot);
                TalentTestUnit other = OtherUnitOf((ProcFlags)effect.Data2);
                TalentTestUnit target = proc.Target == ProcTarget.Other ? other : holder;

                Assert.That(
                    ProcEngine.ValidateTriggeredSpell(holder, SpellCatalogLoader.GetTemplateOrNull(proc.SpellEntry), target),
                    Is.EqualTo(CastResult.Success), "slot " + slot);
            }
        }

        // ---- data of every triggered spell ----

        [TestCaseSource(nameof(TriggeredSpells))]
        public void TriggeredSpell_IsExecutableHiddenFromTheSpellbookAndCastByATalent(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(spell, Is.Not.Null);
            Assert.That(SpellEffectSupport.HasSupportedEffect(spell), Is.True);
            Assert.That(spell.IsPlayerAbility, Is.False);
            Assert.That(SpellLearnRules.IsLearnable(spell), Is.False);
            Assert.That(spell.IsPassive, Is.False);
            Assert.That(spell.Attributes & SpellAttributes.Triggered, Is.EqualTo(SpellAttributes.Triggered));
            Assert.That(IconExists(spell), Is.True, spell.Icon);
            Assert.That(SpellTooltipFormatter.Format(spell.Description, spell, new TalentTestUnit()), Does.Not.Contain("$"));
            Assert.That(IsCastByATalent(entry), Is.True, "no talent casts this spell");
        }

        [TestCaseSource(nameof(TriggeredSpells))]
        public void TriggeredSpell_AmountsGrowWithTheStatsOfTheCaster(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (!IsAmountEffect(effect))
                {
                    continue;
                }
                int weak = SpellEffectValueRules.Evaluate(effect, StatContext(LowStat));
                int strong = SpellEffectValueRules.Evaluate(effect, StatContext(HighStat));
                Assert.That(strong, Is.GreaterThan(weak), "slot " + slot + " does not scale with any stat");
            }
        }

        // ---- behaviour of representative talents ----

        [Test]
        public void Combustion_BurnsTheVictimOfACritAtTheRankOfTheTalent()
        {
            TalentTestUnit holder = HolderOf(1131, rank: 3);
            TalentTestUnit enemy = new(OtherFaction);

            enemy.ApplyDamageInfo(new DamageInfo { FinalDamage = 10, HitResult = HitResult.Hit, Kind = DamageKind.Spell }, holder);
            Assert.That(enemy.Auras.HasAura(1150), Is.False, "a normal hit does not burn");

            enemy.ApplyDamageInfo(new DamageInfo { FinalDamage = 10, HitResult = HitResult.Crit, Kind = DamageKind.Spell }, holder);

            Aura burn = enemy.Auras.GetAura(1150);
            Assert.That(burn, Is.Not.Null);
            SpellTemplateEffect burnEffect = SpellCatalogLoader.GetTemplateOrNull(1150).GetEffect(1);
            Assert.That(burn.Effects[0].SourceRank, Is.EqualTo(3));
            Assert.That(burn.Effects[0].BaseValue, Is.EqualTo(SpellUtils.CalculateEffectValue(burnEffect, holder, 3)));
            Assert.That(burn.Effects[0].BaseValue, Is.GreaterThan(SpellUtils.CalculateEffectValue(burnEffect, holder, 1)));
        }

        [Test]
        public void SoulHarvest_RestoresHealthAndManaOnAKill()
        {
            TalentTestUnit holder = HolderOf(1133, rank: 2);
            holder.Health = 500;
            holder.Mana = 50;
            TalentTestUnit enemy = new(OtherFaction) { Health = 5 };

            enemy.TakeDamage(10, holder);

            Assert.That(holder.ProcCasts, Is.EqualTo(new[] { 1152 }));
            Assert.That(holder.Health, Is.EqualTo(540), "2 + rank percent of 1000 health");
            Assert.That(holder.Mana, Is.EqualTo(54), "2 + rank percent of 100 mana");
        }

        [Test]
        public void CorpseExplosion_IsCastOnTheDeadVictim()
        {
            TalentTestUnit holder = HolderOf(1132, rank: 5);
            TalentTestUnit enemy = new(OtherFaction) { Health = 5 };

            enemy.TakeDamage(10, holder);

            Assert.That(holder.ProcCasts, Is.EqualTo(new[] { 1151 }));
            Assert.That(holder.LastProcTarget, Is.SameAs(enemy));
        }

        [Test]
        public void Retaliation_StrikesTheAttackerAfterABlock()
        {
            TalentTestUnit holder = HolderOf(1136, rank: 1);
            TalentTestUnit attacker = new(OtherFaction);

            holder.ApplyDamageInfo(new DamageInfo { FinalDamage = 7, HitResult = HitResult.Block, Kind = DamageKind.Melee }, attacker);

            Assert.That(holder.ProcCasts, Is.EqualTo(new[] { 1155 }));
            Assert.That(holder.LastProcTarget, Is.SameAs(attacker));
        }

        [Test]
        public void SecondWind_ShortensItsInnerCooldownWithTheRank()
        {
            SpellTemplate talent = SpellCatalogLoader.GetTemplateOrNull(1139);

            Assert.That(talent.GetProc(1).AtRank(talent, 1).CooldownMs, Is.EqualTo(20000));
            Assert.That(talent.GetProc(1).AtRank(talent, 5).CooldownMs, Is.EqualTo(16000));
        }

        // ---- helpers ----

        private static TalentTestUnit HolderOf(int talentEntry, int rank)
        {
            TalentTestUnit holder = new();
            holder.SpellRanks[talentEntry] = rank;
            Assert.That(PassiveAbilities.Apply(holder, SpellCatalogLoader.GetTemplateOrNull(talentEntry)), Is.True);
            return holder;
        }

        /// <summary>The other unit of an event: the dead victim of a kill, the friend that was healed, otherwise a living enemy.</summary>
        private static TalentTestUnit OtherUnitOf(ProcFlags events)
        {
            if ((events & ProcFlags.HolderKilledUnit) != 0)
            {
                return new TalentTestUnit(OtherFaction) { Health = 0 };
            }
            return (events & ProcFlags.HolderHealedUnit) != 0 ? new TalentTestUnit() : new TalentTestUnit(OtherFaction);
        }

        private static SpellFormulaContext StatContext(int stat)
        {
            return new SpellFormulaContext(
                clvl: 10, splvl: 1, value: 0, str: stat, intStat: stat, wil: stat, cur: stat,
                agi: stat, frt: stat, ap: stat, rp: stat, sp: stat, healP: stat);
        }

        /// <summary>True for slots whose value is an amount of damage, healing, absorption or mana.</summary>
        private static bool IsAmountEffect(SpellTemplateEffect effect)
        {
            switch (effect.Effect)
            {
                case SpellEffect.SchoolDamage:
                case SpellEffect.Heal:
                case SpellEffect.RestoreMana:
                    return true;
                case SpellEffect.ApplyAura:
                case SpellEffect.ApplyAreaAura:
                    AuraType auraType = (AuraType)effect.Data1;
                    return auraType == AuraType.PeriodicDamage || auraType == AuraType.PeriodicHeal
                        || auraType == AuraType.AbsorbDamage;
                default:
                    return false;
            }
        }

        private static bool UsesRank(SpellTemplate spell)
        {
            if (!string.IsNullOrEmpty(spell.DurationFormula) && spell.DurationFormula.Contains(RankToken))
            {
                return true;
            }
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                string formula = spell.GetEffect(slot).ScaleFormula;
                if (!string.IsNullOrEmpty(formula) && formula.Contains(RankToken))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsCastByATalent(int spellEntry)
        {
            foreach (int talentEntry in Talents())
            {
                SpellTemplate talent = SpellCatalogLoader.GetTemplateOrNull(talentEntry);
                for (int slot = 1; slot <= talent.EffectCount; slot++)
                {
                    if (talent.GetProc(slot).SpellEntry == spellEntry)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IconExists(SpellTemplate spell)
        {
            return !string.IsNullOrEmpty(spell.Icon)
                && File.Exists(Path.Combine(Application.dataPath, "Art", "spell_icons", spell.Icon));
        }
    }
}
