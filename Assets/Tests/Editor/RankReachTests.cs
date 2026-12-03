using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Spells.Projectiles;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Rank steps of the reach of an ability: cast range, area radius and the cap of area targets, each
    /// at rank 1 and above, with the own key of the spell and with the default of the progression rules.
    /// </summary>
    public sealed class RankReachTests
    {
        private const int TestEntry = 9410;
        private const int OtherFaction = 2;
        private const float RangePixels = 640f;
        private const float Tolerance = 1e-4f;

        private ProgressionRules m_PreviousRules;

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

        // ---- range ----

        [Test]
        public void Range_AtRankOne_IsTheRangeOfTheData()
        {
            SpellTemplate spell = Parse("\"range\": 640, \"rank_range_pct\": 10");
            float dataCells = SpellUtils.RangeToCells(RangePixels);

            Assert.That(SpellUtils.RangeCells(spell, 1), Is.EqualTo(dataCells).Within(Tolerance));
            Assert.That(SpellUtils.RangeCells(spell, new RankTestCaster()), Is.EqualTo(dataCells).Within(Tolerance));
            Assert.That(SpellUtils.RangeCells(spell, (ICombatUnit)null), Is.EqualTo(dataCells).Within(Tolerance));
        }

        [Test]
        public void Range_GrowsByTheOwnStepOfTheSpell()
        {
            SpellTemplate spell = Parse("\"range\": 640, \"rank_range_pct\": 10");
            float dataCells = SpellUtils.RangeToCells(RangePixels);

            Assert.That(SpellUtils.RangeCells(spell, 4), Is.EqualTo(dataCells * 1.3f).Within(Tolerance));
            Assert.That(SpellUtils.RangeCells(spell, new RankTestCaster { Rank = 4 }), Is.EqualTo(dataCells * 1.3f).Within(Tolerance));
        }

        [Test]
        public void Range_FollowsTheDefaultStepOnlyForASpellWithRanks()
        {
            ProgressionRules.Current = ProgressionRules.FromJson("{ \"rank_scaling\": { \"range_pct\": 5 } }", null);
            SpellTemplate ranked = new() { Entry = TestEntry, CanLevelUp = 1, Range = RangePixels };
            SpellTemplate withoutRanks = new() { Entry = TestEntry, Range = RangePixels };
            float dataCells = SpellUtils.RangeToCells(RangePixels);

            Assert.That(SpellUtils.RangeCells(ranked, 3), Is.EqualTo(dataCells * 1.1f).Within(Tolerance));
            Assert.That(SpellUtils.RangeCells(withoutRanks, 3), Is.EqualTo(dataCells).Within(Tolerance));
        }

        [Test]
        public void Range_OfASpellWithoutRange_StaysZero()
        {
            SpellTemplate spell = Parse("\"rank_range_pct\": 50");

            Assert.That(SpellUtils.RangeCells(spell, 5), Is.EqualTo(0f));
            Assert.That(SpellUtils.RangeCells(null, 5), Is.EqualTo(0f));
        }

        [Test]
        public void ServerRangeCheck_UsesTheRankOfTheCaster()
        {
            // 640 px sind rund 14.1 Zellen; Rang 3 reicht 20 % weiter.
            SpellTemplate spell = HostileSpell("\"range\": 640, \"rank_range_pct\": 10");
            TalentTestUnit target = new(OtherFaction);
            RankTestCaster caster = new() { Position = CellMapSpace.OffsetAlong(Vector2.right, 16f) };

            Assert.That(SpellCaster.ValidateTriggered(caster, spell, target), Is.EqualTo(CastResult.OutOfRange));

            caster.Rank = 3;
            Assert.That(SpellCaster.ValidateTriggered(caster, spell, target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void MinimumRange_DoesNotGrowWithTheRank()
        {
            // range_min 320 px sind rund 7.1 Zellen.
            SpellTemplate spell = HostileSpell("\"range\": 640, \"range_min\": 320, \"rank_range_pct\": 10");
            TalentTestUnit target = new(OtherFaction);
            RankTestCaster caster = new() { Rank = 10, Position = CellMapSpace.OffsetAlong(Vector2.right, 8f) };

            Assert.That(SpellCaster.ValidateTriggered(caster, spell, target), Is.EqualTo(CastResult.Success));

            caster.Position = CellMapSpace.OffsetAlong(Vector2.right, 6f);
            Assert.That(SpellCaster.ValidateTriggered(caster, spell, target), Is.EqualTo(CastResult.TooClose));
        }

        [Test]
        public void SkillshotRange_IsTheRangeOfTheCasterAndEndsTheFlightThere()
        {
            SpellTemplate spell = Parse("\"range\": 640, \"rank_range_pct\": 10");
            RankTestCaster caster = new() { Rank = 4 };
            float rankedCells = SpellUtils.RangeToCells(RangePixels) * 1.3f;

            Vector3 end = ServerProjectile.SkillshotEndPoint(Vector3.zero, Vector3.right, spell, caster);

            Assert.That(ServerProjectile.SkillshotRangeCells(spell, caster), Is.EqualTo(rankedCells).Within(Tolerance));
            Assert.That(CellMapSpace.CellDistance(end), Is.EqualTo(rankedCells).Within(Tolerance));
            Assert.That(ServerProjectile.SkillshotRangeCells(new SpellTemplate(), caster), Is.GreaterThan(0f), "fallback range");
        }

        [Test]
        public void NpcSearchRange_IsTheRangeOfTheCasterOrTheFallback()
        {
            SpellTemplate spell = Parse("\"range\": 640, \"rank_range_pct\": 10");

            Assert.That(NpcSpellTargeting.RangeCells(spell, new RankTestCaster { Rank = 2 }),
                Is.EqualTo(SpellUtils.RangeToCells(RangePixels) * 1.1f).Within(Tolerance));
            Assert.That(NpcSpellTargeting.RangeCells(new SpellTemplate(), null), Is.EqualTo(NpcSpellTargeting.FallbackRangeCells));
        }

        // ---- radius ----

        [Test]
        public void Radius_AtRankOne_IsTheRadiusOfTheSlot()
        {
            SpellTemplate spell = AreaSpell("\"rank_radius_pct\": 25");

            Assert.That(SpellUtils.RadiusCells(spell, spell.GetEffect(1), 1), Is.EqualTo(4f));
            Assert.That(SpellUtils.RadiusCells(spell, spell.GetEffect(1), new RankTestCaster()), Is.EqualTo(4f));
            Assert.That(SpellUtils.RadiusCells(null, spell.GetEffect(1), 5), Is.EqualTo(4f));
        }

        [Test]
        public void Radius_GrowsByTheOwnStepAsAFractionOfACell()
        {
            SpellTemplate spell = AreaSpell("\"rank_radius_pct\": 10");

            Assert.That(SpellUtils.RadiusCells(spell, spell.GetEffect(1), 2), Is.EqualTo(4.4f).Within(Tolerance));
            Assert.That(SpellUtils.RadiusCells(spell, spell.GetEffect(1), new RankTestCaster { Rank = 6 }), Is.EqualTo(6f).Within(Tolerance));
            Assert.That(SpellTargetResolver.DestinationAreaRadiusCells(spell, new RankTestCaster { Rank = 6 }), Is.EqualTo(6f).Within(Tolerance));
        }

        [Test]
        public void Radius_FollowsTheDefaultStepOnlyForASpellWithRanks()
        {
            ProgressionRules.Current = ProgressionRules.FromJson("{ \"rank_scaling\": { \"radius_pct\": 50 } }", null);
            SpellTemplate ranked = AreaSpell("\"can_level_up\": 1");
            SpellTemplate withoutRanks = AreaSpell("\"can_level_up\": 0");

            Assert.That(SpellUtils.RadiusCells(ranked, ranked.GetEffect(1), 3), Is.EqualTo(8f).Within(Tolerance));
            Assert.That(SpellUtils.RadiusCells(withoutRanks, withoutRanks.GetEffect(1), 3), Is.EqualTo(4f));
        }

        [Test]
        public void Radius_OfASingleTargetSlot_StaysZero()
        {
            SpellTemplate spell = HostileSpell("\"rank_radius_pct\": 100");

            Assert.That(SpellUtils.RadiusCells(spell, spell.GetEffect(1), 9), Is.EqualTo(0f));
            Assert.That(SpellTargetResolver.DestinationAreaRadiusCells(spell, new RankTestCaster { Rank = 9 }), Is.EqualTo(0f));
        }

        // ---- target cap ----

        [Test]
        public void MaxTargets_AtRankOne_IsTheCapOfTheData()
        {
            SpellTemplate spell = AreaSpell("\"maxTargets\": 3, \"rank_max_targets\": 0.5");

            Assert.That(SpellUtils.MaxTargets(spell, 1), Is.EqualTo(3));
            Assert.That(SpellUtils.MaxTargets(spell, new RankTestCaster()), Is.EqualTo(3));
        }

        [Test]
        public void MaxTargets_GrowByWholeTargetsOfTheOwnStep()
        {
            SpellTemplate spell = AreaSpell("\"maxTargets\": 3, \"rank_max_targets\": 0.5");

            Assert.That(SpellUtils.MaxTargets(spell, 2), Is.EqualTo(3));
            Assert.That(SpellUtils.MaxTargets(spell, 5), Is.EqualTo(5));
            Assert.That(SpellUtils.MaxTargets(spell, new RankTestCaster { Rank = 9 }), Is.EqualTo(7));
        }

        [Test]
        public void MaxTargets_FollowTheDefaultStepOnlyForASpellWithRanks()
        {
            ProgressionRules.Current = ProgressionRules.FromJson("{ \"rank_scaling\": { \"max_targets\": 1 } }", null);
            SpellTemplate ranked = AreaSpell("\"maxTargets\": 2, \"can_level_up\": 1");
            SpellTemplate withoutRanks = AreaSpell("\"maxTargets\": 2");

            Assert.That(SpellUtils.MaxTargets(ranked, 4), Is.EqualTo(5));
            Assert.That(SpellUtils.MaxTargets(withoutRanks, 4), Is.EqualTo(2));
        }

        [Test]
        public void UnlimitedTargets_StayUnlimitedAtEveryRank()
        {
            SpellTemplate spell = AreaSpell("\"maxTargets\": 0, \"rank_max_targets\": 2");

            Assert.That(SpellUtils.MaxTargets(spell, 1), Is.EqualTo(0));
            Assert.That(SpellUtils.MaxTargets(spell, 10), Is.EqualTo(0));
            Assert.That(SpellUtils.MaxTargets(null, 10), Is.EqualTo(0));
        }

        // ---- helpers ----

        /// <summary>Spell with the entry <see cref="TestEntry"/> and <paramref name="fields"/> as its JSON fields.</summary>
        private static SpellTemplate Parse(string fields)
        {
            string json = $"{{ \"{TestEntry}\": {{ \"entry\": {TestEntry}, {fields} }} }}";
            return SpellDataOverlay.ParseMerged<SpellTemplate>(json, null)[TestEntry.ToString()];
        }

        /// <summary>Fire damage on one hostile unit.</summary>
        private static SpellTemplate HostileSpell(string fields)
        {
            return Parse("\"effect1\": 1, \"effect1_targetType\": 14, \"effect1_data1\": 4, \"effect1_data2\": 20, " + fields);
        }

        /// <summary>Fire damage on the hostile units within 4 cells of the target point.</summary>
        private static SpellTemplate AreaSpell(string fields)
        {
            return Parse("\"effect1\": 1, \"effect1_targetType\": 19, \"effect1_data1\": 4, \"effect1_data2\": 20,"
                + " \"effect1_radius\": 4, " + fields);
        }
    }
}
