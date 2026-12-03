using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Spellbook;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Tests
{
    /// <summary>Next-rank preview of the spellbook tooltip: which lines it lists and when it stays empty.</summary>
    public sealed class SpellRankPreviewTests
    {
        private const int TestEntry = 9420;
        private const int HighestRank = 10;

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

        [Test]
        public void ThePreviewListsEveryValueTheNextRankChanges()
        {
            SpellTemplate spell = Parse(
                "\"rank_duration_pct\": 25, \"rank_range_pct\": 10, \"rank_radius_pct\": 25, \"rank_max_targets\": 1");
            spell.CanLevelUp = 1;
            spell.ManaFormula = "100";
            spell.Cooldown = 10000;
            spell.CastTime = 2000;
            spell.Duration = 8000;
            spell.Range = 640f;
            spell.MaxTargets = 3;
            spell.Effect1 = SpellEffect.SchoolDamage;
            spell.Effect1TargetType = SpellTargetType.UnitAreaDstHostile;
            spell.Effect1Data1 = (long)SpellSchool.Fire;
            spell.Effect1Data2 = 50;
            spell.Effect1Radius = 4;
            spell.Effect1ScaleFormula = "value+(splvl*5)";
            spell.Effect2 = SpellEffect.Heal;
            spell.Effect2TargetType = SpellTargetType.UnitCaster;
            spell.Effect2Data1 = 10;
            spell.Effect2ScaleFormula = "value+(splvl*3)";

            string preview = SpellRankPreview.NextRankLines(spell, new RankTestCaster { Rank = 2 }, 2, HighestRank);

            Assert.That(preview, Is.EqualTo(
                "Next rank:\n"
                + "Damage: 65 (now 60)\n"
                + "Healing: 19 (now 16)\n"
                + "Mana: 110 (now 105)\n"
                + "Cooldown: 9.6 sec (now 9.8 sec)\n"
                + "Cast time: 1.92 sec (now 1.96 sec)\n"
                + "Duration: 12 sec (now 10 sec)\n"
                + "Range: 17m (now 15.6m)\n"
                + "Radius: 6m (now 5m)\n"
                + "Targets: 5 (now 4)"));
        }

        [Test]
        public void ThePreviewShowsOnlyTheLinesThatChange()
        {
            SpellTemplate spell = new()
            {
                Entry = TestEntry,
                CanLevelUp = 1,
                Cooldown = 10000,
                Range = 640f,
                Effect1 = SpellEffect.Heal,
                Effect1Data1 = 10,
            };

            string preview = SpellRankPreview.NextRankLines(spell, new RankTestCaster(), 1, HighestRank);

            Assert.That(preview, Is.EqualTo("Next rank:\nCooldown: 9.8 sec (now 10 sec)"));
        }

        [Test]
        public void ThePreviewIsEmptyWhenTheNextRankChangesNothing()
        {
            SpellTemplate spell = new()
            {
                Entry = TestEntry,
                CanLevelUp = 1,
                Effect1 = SpellEffect.Heal,
                Effect1Data1 = 10,
            };

            Assert.That(SpellRankPreview.NextRankLines(spell, new RankTestCaster(), 1, HighestRank), Is.Empty);
        }

        [Test]
        public void ThePreviewIsEmptyAtTheHighestRankWithoutRanksAndForAnUnknownAbility()
        {
            SpellTemplate ranked = RankedDamage();
            SpellTemplate withoutRanks = RankedDamage();
            withoutRanks.CanLevelUp = 0;
            RankTestCaster caster = new();

            Assert.That(SpellRankPreview.NextRankLines(ranked, caster, HighestRank - 1, HighestRank), Is.Not.Empty);
            Assert.That(SpellRankPreview.NextRankLines(ranked, caster, HighestRank, HighestRank), Is.Empty);
            Assert.That(SpellRankPreview.NextRankLines(ranked, caster, 3, 3), Is.Empty, "own max_rank of the ability");
            Assert.That(SpellRankPreview.NextRankLines(ranked, caster, 0, HighestRank), Is.Empty);
            Assert.That(SpellRankPreview.NextRankLines(withoutRanks, caster, 1, HighestRank), Is.Empty);
            Assert.That(SpellRankPreview.NextRankLines(null, caster, 1, HighestRank), Is.Empty);
        }

        [Test]
        public void ThePreviewReadsTheStatsOfTheCaster()
        {
            SpellTemplate spell = RankedDamage();
            spell.Effect1ScaleFormula = "value+(INT*splvl)";
            spell.Cooldown = 0;

            string preview = SpellRankPreview.NextRankLines(spell, new RankTestCaster { Intelligence = 10 }, 1, HighestRank);

            Assert.That(preview, Is.EqualTo("Next rank:\nDamage: 70 (now 60)"));
        }

        [Test]
        public void ThePreviewOfATalentShowsChanceCooldownAndTheTriggeredSpell()
        {
            SpellTemplate strike = TalentTestSpells.Strike();
            strike.Effect1ScaleFormula = "value+(splvl*5)";
            SpellTemplate talent = TalentTestSpells.ProcAura(
                TestEntry, ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry, chance: 4, cooldownMs: 3000,
                chanceFormula: "value+(splvl*2)", passive: true,
                extraFields: "\"can_level_up\": 1, \"rank_proc_cooldown_pct\": -10, \"duration\": 30000, \"cooldown\": 5000");

            string preview = SpellRankPreview.NextRankLines(
                talent, new RankTestCaster(), 1, HighestRank, entry => entry == TalentTestSpells.StrikeEntry ? strike : null);

            Assert.That(preview, Is.EqualTo(
                "Next rank:\n"
                + "Proc chance: 8 (now 6)\n"
                + "Proc cooldown: 2.7 sec (now 3 sec)\n"
                + "Triggered damage: 30 (now 25)"));
        }

        [Test]
        public void AnEffectWithoutAKnownMeaningIsNamedByItsSlot()
        {
            SpellTemplate passive = TalentTestSpells.PassiveStrength(TestEntry);
            passive.CanLevelUp = 1;

            string preview = SpellRankPreview.NextRankLines(passive, new RankTestCaster(), 1, HighestRank, _ => null);

            Assert.That(preview, Is.EqualTo("Next rank:\nEffect 1: 6 (now 3)"));
        }

        // ---- helpers ----

        /// <summary>Ranked fire damage: 50 + 10 per rank, cooldown 10 s.</summary>
        private static SpellTemplate RankedDamage()
        {
            return new SpellTemplate
            {
                Entry = TestEntry,
                CanLevelUp = 1,
                Cooldown = 10000,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)SpellSchool.Fire,
                Effect1Data2 = 50,
                Effect1ScaleFormula = "value+(splvl*10)",
            };
        }

        /// <summary>Spell with the entry <see cref="TestEntry"/> and <paramref name="fields"/> as its JSON fields.</summary>
        private static SpellTemplate Parse(string fields)
        {
            string json = $"{{ \"{TestEntry}\": {{ \"entry\": {TestEntry}, {fields} }} }}";
            return SpellDataOverlay.ParseMerged<SpellTemplate>(json, null)[TestEntry.ToString()];
        }
    }
}
