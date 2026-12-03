using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Rank of a proc: the aura remembers the rank it was applied with, its inner cooldown follows that
    /// rank, the spell it casts is evaluated at that rank, and the rank of the holder is untouched afterwards.
    /// </summary>
    public sealed class ProcRankTests
    {
        private const int TalentEntry = 9300;
        private const int BuffEntry = 9301;
        private const int OtherFaction = 2;
        private const ProcFlags Event = ProcFlags.HolderDealtDamage;

        private readonly Dictionary<int, SpellTemplate> m_Spells = new();
        private ProgressionRules m_PreviousRules;
        private double m_Time;

        [SetUp]
        public void InjectSources()
        {
            m_PreviousRules = ProgressionRules.Current;
            ProgressionRules.Current = ProgressionRules.Default;
            m_Spells.Clear();
            Register(RankedStrike());
            Register(RankedBuff());
            m_Time = 100.0;
            ProcEngine.RollSource = () => 0;
            ProcEngine.TimeSource = () => m_Time;
            ProcEngine.SpellSource = entry => m_Spells.TryGetValue(entry, out SpellTemplate spell) ? spell : null;
        }

        [TearDown]
        public void RestoreSources()
        {
            ProcEngine.ResetSources();
            ProgressionRules.Current = m_PreviousRules;
        }

        // ---- rank of the aura ----

        [Test]
        public void ProcAura_RemembersTheRankOfTheUnitThatAppliedIt()
        {
            TalentTestUnit holder = TalentHolder(4, Talent(TalentTestSpells.StrikeEntry));
            TalentTestUnit buffer = new() { Rank = 3 };
            TalentTestUnit npc = new();
            npc.Auras.ApplyAuraFromSpell(buffer, Talent(TalentTestSpells.StrikeEntry, passive: false), 1);

            Assert.That(ProcEffect(holder).SourceRank, Is.EqualTo(4));
            Assert.That(ProcEffect(npc).SourceRank, Is.EqualTo(3), "the rank of the applier, not of the holder");
        }

        [Test]
        public void RaisingTheTalentRank_ReappliesTheProcAtTheNewRankAndKeepsItsRunningCooldown()
        {
            SpellTemplate talent = Talent(TalentTestSpells.StrikeEntry, cooldownMs: 3000, extraFields: "\"rank_proc_cooldown_pct\": -10");
            TalentTestUnit holder = TalentHolder(1, talent);
            ProcEngine.Dispatch(holder, Event, new TalentTestUnit(OtherFaction));
            double readyAt = ProcEffect(holder).ProcReadyAt;

            holder.SpellRanks[TalentEntry] = 4;
            PassiveAbilities.Apply(holder, talent);

            Assert.That(ProcEffect(holder).SourceRank, Is.EqualTo(4));
            Assert.That(ProcEffect(holder).Proc.CooldownMs, Is.EqualTo(2100));
            Assert.That(ProcEffect(holder).ProcReadyAt, Is.EqualTo(readyAt));
            Assert.That(readyAt, Is.EqualTo(103.0).Within(1e-6));
        }

        // ---- inner cooldown ----

        [Test]
        public void ProcCooldown_AtRankOne_IsTheCooldownOfTheData()
        {
            SpellTemplate talent = Talent(TalentTestSpells.StrikeEntry, cooldownMs: 3000, extraFields: "\"rank_proc_cooldown_pct\": -10");

            Assert.That(ProcEffect(TalentHolder(1, talent)).Proc.CooldownMs, Is.EqualTo(3000));
            Assert.That(talent.GetProc(1).AtRank(talent, 1).CooldownMs, Is.EqualTo(3000));
        }

        [Test]
        public void ProcCooldown_ShrinksWithTheRankOfTheTalent()
        {
            SpellTemplate talent = Talent(TalentTestSpells.StrikeEntry, cooldownMs: 3000, extraFields: "\"rank_proc_cooldown_pct\": -10");
            TalentTestUnit holder = TalentHolder(4, talent);
            TalentTestUnit enemy = new(OtherFaction);

            Assert.That(ProcEffect(holder).Proc.CooldownMs, Is.EqualTo(2100));

            ProcEngine.Dispatch(holder, Event, enemy);
            m_Time = 102.0;
            ProcEngine.Dispatch(holder, Event, enemy);
            Assert.That(holder.ProcCasts.Count, Is.EqualTo(1), "2.1 s have not passed");

            m_Time = 102.2;
            ProcEngine.Dispatch(holder, Event, enemy);
            Assert.That(holder.ProcCasts.Count, Is.EqualTo(2), "the data cooldown of 3 s would still block");
        }

        [Test]
        public void ProcCooldown_FollowsTheDefaultStepOnlyForATalentWithRanks()
        {
            ProgressionRules.Current = ProgressionRules.FromJson("{ \"rank_scaling\": { \"proc_cooldown_pct\": -10 } }", null);
            SpellTemplate ranked = Talent(TalentTestSpells.StrikeEntry, cooldownMs: 3000, extraFields: "\"can_level_up\": 1");
            SpellTemplate withoutRanks = Talent(TalentTestSpells.StrikeEntry, cooldownMs: 3000);

            Assert.That(ProcEffect(TalentHolder(3, ranked)).Proc.CooldownMs, Is.EqualTo(2400));
            Assert.That(ProcEffect(TalentHolder(3, withoutRanks)).Proc.CooldownMs, Is.EqualTo(3000));
        }

        [Test]
        public void ProcWithoutCooldown_StaysWithoutCooldown()
        {
            SpellTemplate talent = Talent(TalentTestSpells.StrikeEntry, extraFields: "\"rank_proc_cooldown_pct\": 50");

            Assert.That(ProcEffect(TalentHolder(5, talent)).Proc.CooldownMs, Is.EqualTo(0));
        }

        // ---- rank of the triggered spell ----

        [Test]
        public void TriggeredSpell_IsEvaluatedAtTheRankOfTheProcAura()
        {
            TalentTestUnit holder = TalentHolder(3, Talent(BuffEntry, target: ProcTarget.Holder));

            ProcEngine.Dispatch(holder, Event, null);

            Aura buff = holder.Auras.GetAura(BuffEntry);
            Assert.That(buff, Is.Not.Null);
            Assert.That(buff.Effects[0].BaseValue, Is.EqualTo(15), "effect formula value*splvl with value 5");
            Assert.That(buff.MaxDurationMs, Is.EqualTo(8000), "own rank_duration_pct 50 of the triggered spell on 4 s");
            Assert.That(buff.Effects[0].SourceRank, Is.EqualTo(3));
        }

        [Test]
        public void TriggeredSpell_IgnoresTheRankOfTheHolderInThatSpell()
        {
            TalentTestUnit holder = TalentHolder(2, Talent(BuffEntry, target: ProcTarget.Holder));
            holder.SpellRanks[BuffEntry] = 7;

            ProcEngine.Dispatch(holder, Event, null);

            Assert.That(holder.Auras.GetAura(BuffEntry).Effects[0].BaseValue, Is.EqualTo(10));
        }

        [Test]
        public void TriggeredDamage_GrowsWithTheRankOfTheProcAura()
        {
            TalentTestUnit weakVictim = new(OtherFaction);
            TalentTestUnit strongVictim = new(OtherFaction);

            ProcEngine.Dispatch(TalentHolder(1, Talent(TalentTestSpells.StrikeEntry)), Event, weakVictim);
            ProcEngine.Dispatch(TalentHolder(4, Talent(TalentTestSpells.StrikeEntry)), Event, strongVictim);

            Assert.That(weakVictim.DamagingHits, Is.EqualTo(1));
            Assert.That(strongVictim.Health, Is.LessThan(weakVictim.Health));
        }

        // ---- the rank does not leak ----

        [Test]
        public void RankOfTheHolder_IsItsOwnAgainAfterTheProc()
        {
            TalentTestUnit holder = TalentHolder(3, Talent(BuffEntry, target: ProcTarget.Holder));
            SpellTemplate buff = m_Spells[BuffEntry];

            ProcEngine.Dispatch(holder, Event, null);

            Assert.That(holder.ProcCasts, Is.EqualTo(new[] { BuffEntry }));
            Assert.That(SpellRankRules.RankOf(holder, BuffEntry), Is.EqualTo(1));
            Assert.That(SpellUtils.CalculateEffectValue(buff.GetEffect(1), holder), Is.EqualTo(5));
            Assert.That(SpellUtils.CalculateDuration(buff, holder), Is.EqualTo(4000));
        }

        [Test]
        public void RankOfTheHolder_IsItsOwnAgainWhenTheTriggeredSpellIsRefused()
        {
            TalentTestUnit holder = TalentHolder(5, Talent(TalentTestSpells.StrikeEntry));

            ProcEngine.Dispatch(holder, Event, new TalentTestUnit(OtherFaction) { Health = 0 });

            Assert.That(holder.ProcCasts, Is.Empty);
            Assert.That(SpellRankRules.RankOf(holder, TalentTestSpells.StrikeEntry), Is.EqualTo(1));
        }

        [Test]
        public void RankOfTheHolder_IsItsOwnAgainWhenTheTriggeredSpellThrows()
        {
            TalentTestUnit holder = TalentHolder(5, Talent(TalentTestSpells.StrikeEntry));
            TalentTestUnit enemy = new(OtherFaction) { ThrowsWhenHit = true };

            Assert.Throws<InvalidOperationException>(() => ProcEngine.Dispatch(holder, Event, enemy));

            Assert.That(SpellRankRules.RankOf(holder, TalentTestSpells.StrikeEntry), Is.EqualTo(1));
            Assert.That(ProcEngine.IsSuppressed, Is.False);
        }

        [Test]
        public void RankOverride_CountsOnlyForItsCasterAndSpellAndEndsWithItsScope()
        {
            RankTestCaster caster = new() { Rank = 2 };
            RankTestCaster other = new() { Rank = 2 };

            using (SpellRankRules.OverrideRank(caster, BuffEntry, 5))
            {
                Assert.That(SpellRankRules.RankOf(caster, BuffEntry), Is.EqualTo(5));
                Assert.That(SpellRankRules.RankOf(caster, TalentEntry), Is.EqualTo(2));
                Assert.That(SpellRankRules.RankOf(other, BuffEntry), Is.EqualTo(2));
                using (SpellRankRules.OverrideRank(caster, TalentEntry, 7))
                {
                    Assert.That(SpellRankRules.RankOf(caster, TalentEntry), Is.EqualTo(7));
                }
                Assert.That(SpellRankRules.RankOf(caster, BuffEntry), Is.EqualTo(5), "the outer scope is back");
            }

            Assert.That(SpellRankRules.RankOf(caster, BuffEntry), Is.EqualTo(2));
            Assert.That(SpellRankRules.RankOf(caster, TalentEntry), Is.EqualTo(2));
        }

        [Test]
        public void RankOverride_IsLimitedToTheSupportedRanks()
        {
            RankTestCaster caster = new();

            using (SpellRankRules.OverrideRank(caster, BuffEntry, SpellRankRules.MaxRank + 50))
            {
                Assert.That(SpellRankRules.RankOf(caster, BuffEntry), Is.EqualTo(SpellRankRules.MaxRank));
            }
            using (SpellRankRules.OverrideRank(caster, BuffEntry, 0))
            {
                Assert.That(SpellRankRules.RankOf(caster, BuffEntry), Is.EqualTo(SpellRankRules.DefaultRank));
            }
        }

        // ---- helpers ----

        private void Register(SpellTemplate spell) => m_Spells[spell.Entry] = spell;

        /// <summary>Proc aura with the entry <see cref="TalentEntry"/> that casts <paramref name="procSpell"/> on <see cref="Event"/>.</summary>
        private static SpellTemplate Talent(
            int procSpell, int cooldownMs = 0, ProcTarget target = ProcTarget.Other, bool passive = true, string extraFields = null)
        {
            return TalentTestSpells.ProcAura(TalentEntry, Event, procSpell, 100, cooldownMs, target, null, passive, extraFields);
        }

        /// <summary>Unit that knows <paramref name="talent"/> at <paramref name="talentRank"/> and every other spell at rank 1.</summary>
        private static TalentTestUnit TalentHolder(int talentRank, SpellTemplate talent)
        {
            TalentTestUnit holder = new();
            holder.SpellRanks[talent.Entry] = talentRank;
            PassiveAbilities.Apply(holder, talent);
            return holder;
        }

        private static AuraEffect ProcEffect(TalentTestUnit holder)
        {
            return holder.Auras.GetAura(TalentEntry).Effects[0];
        }

        /// <summary>The strike of the shared test spells with 100 more damage per rank.</summary>
        private static SpellTemplate RankedStrike()
        {
            SpellTemplate strike = TalentTestSpells.Strike();
            strike.Effect1ScaleFormula = "value+(splvl*100)";
            return strike;
        }

        /// <summary>Buff on the caster: +5 Strength per rank for 4 s, 50 % longer with every rank.</summary>
        private static SpellTemplate RankedBuff()
        {
            string json = $"{{ \"{BuffEntry}\": {{ \"entry\": {BuffEntry}, \"duration\": 4000, \"rank_duration_pct\": 50,"
                + " \"effect1\": 3, \"effect1_targetType\": 1, \"effect1_data1\": 4,"
                + $" \"effect1_data2\": {TalentTestSpells.StrengthMask}, \"effect1_data3\": 5, \"effect1_positive\": 1,"
                + " \"effect1_scale_formula\": \"value*splvl\" } }";
            return SpellDataOverlay.ParseMerged<SpellTemplate>(json, null)[BuffEntry.ToString()];
        }
    }
}
