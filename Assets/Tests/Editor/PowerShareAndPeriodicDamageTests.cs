using NUnit.Framework;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Tests
{
    /// <summary>
    /// The automatic power bonus counts no stat twice, and a tick of a periodic damage aura is
    /// mitigated like a direct hit.
    /// </summary>
    public sealed class PowerShareAndPeriodicDamageTests
    {
        private const int FireSchool = 3;
        private const int PhysicalSchool = 1;

        private CombatTuning m_PreviousTuning;

        [SetUp]
        public void UseDefaultTuning()
        {
            m_PreviousTuning = CombatTuning.Current;
            CombatTuning.Current = CombatTuning.Default;
        }

        [TearDown]
        public void RestoreTuning()
        {
            CombatTuning.Current = m_PreviousTuning;
        }

        // ---- which share a formula gets ----

        [TestCase(null, PowerShare.Full)]
        [TestCase("", PowerShare.Full)]
        [TestCase("value+(splvl*3)", PowerShare.Full)]
        [TestCase("splvl+(clvl*4)", PowerShare.Full)]
        [TestCase("splvl+(((INT+(CUR/2))*110)/(105-(splvl*5)))", PowerShare.BonusOnly)]
        [TestCase("splvl+clvl+(((STR+FRT)*(4+splvl))/20)", PowerShare.BonusOnly)]
        [TestCase("splvl+clvl+((SP*(2+splvl))/20)", PowerShare.None)]
        [TestCase("splvl+(clvl*2)+(((SP+AP)*(4+splvl))/40)", PowerShare.None)]
        [TestCase("splvl+clvl+((HEALP*(2+splvl))/20)", PowerShare.None)]
        public void FormulaTokens_DecideTheShareOfThePowerBonus(string formula, PowerShare expected)
        {
            Assert.That(SpellFormulaTokens.PowerShareOf(formula), Is.EqualTo(expected));
        }

        [Test]
        public void RankAliasAndUnknownWords_AreNotStatTokens()
        {
            Assert.That(SpellFormulaTokens.PowerShareOf("value+sp"), Is.EqualTo(PowerShare.Full));
            Assert.That(SpellFormulaTokens.PowerShareOf("value+SPX+INTX"), Is.EqualTo(PowerShare.Full));
        }

        [Test]
        public void SpellAttributes_ForbidTheBonusOfTheirKind()
        {
            SpellTemplate damage = new() { Attributes = SpellAttributes.NoSpellBonus, Effect1 = SpellEffect.SchoolDamage };
            SpellTemplate heal = new() { Attributes = SpellAttributes.NoHealBonus, Effect1 = SpellEffect.Heal };
            SpellTemplate healWithDamageFlag = new() { Attributes = SpellAttributes.NoSpellBonus, Effect1 = SpellEffect.Heal };

            Assert.That(SpellEffectValueRules.PowerShareOf(damage, damage.GetEffect(1)), Is.EqualTo(PowerShare.None));
            Assert.That(SpellEffectValueRules.PowerShareOf(heal, heal.GetEffect(1)), Is.EqualTo(PowerShare.None));
            Assert.That(SpellEffectValueRules.PowerShareOf(healWithDamageFlag, healWithDamageFlag.GetEffect(1)),
                Is.EqualTo(PowerShare.Full));
        }

        // ---- what a share is worth ----

        [Test]
        public void BonusOnly_LeavesOutThePowerThatComesFromThePrimaryStat()
        {
            Stats caster = new() { Intelligence = 100, SpellPowerBonus = 60 };

            Assert.That(PowerRules.MagicDamageBonus(caster), Is.EqualTo(8), "(100 + 60) / 20");
            Assert.That(PowerRules.MagicDamageBonus(caster, PowerShare.BonusOnly), Is.EqualTo(3), "60 / 20");
            Assert.That(PowerRules.MagicDamageBonus(caster, PowerShare.None), Is.EqualTo(0));
            Assert.That(CombatFormulas.GetSpellDamageBase(caster, 100, isMagical: true, PowerShare.BonusOnly), Is.EqualTo(103));
        }

        [Test]
        public void EveryPowerKind_HonoursTheShare()
        {
            Stats unit = new()
            {
                Strength = 50, Agility = 70, Intelligence = 30, Willpower = 30,
                AttackPowerBonus = 40, RangedPowerBonus = 28, HealingPowerBonus = 90,
            };

            Assert.That(PowerRules.PhysicalDamageBonus(unit, PowerShare.BonusOnly), Is.EqualTo(4));
            Assert.That(PowerRules.RangedDamageBonus(unit, PowerShare.BonusOnly), Is.EqualTo(2));
            Assert.That(PowerRules.HealingBonus(unit, PowerShare.BonusOnly), Is.EqualTo(3));
            Assert.That(CombatFormulas.GetSpellHealBase(unit, 100, PowerShare.None), Is.EqualTo(100));
            Assert.That(PowerRules.Shared(10, 25, PowerShare.BonusOnly), Is.EqualTo(0), "a debuffed power is not negative");
        }

        // ---- periodic damage ----

        [Test]
        public void MagicTick_IsReducedByTheResistanceOfTheVictim()
        {
            Stats caster = new();
            Stats victim = new();

            Assert.That(CombatFormulas.CalculatePeriodicDamage(caster, victim, 100, true, 0, FireSchool), Is.EqualTo(100));
            Assert.That(CombatFormulas.CalculatePeriodicDamage(caster, victim, 100, true, 100, FireSchool), Is.EqualTo(50),
                "100 resistance halves magic damage");
        }

        [Test]
        public void PhysicalTick_IsReducedByArmorAgainstTheLevelOfTheCaster()
        {
            Stats caster = new() { Level = 10 };
            Stats victim = new() { Armor = 190 };

            int expected = CombatFormulas.ApplyArmorReduction(100, 190, 10);

            Assert.That(expected, Is.EqualTo(50), "190 / (190 + 40 + 15 x 10)");
            Assert.That(CombatFormulas.CalculatePeriodicDamage(caster, victim, 100, false, 0, PhysicalSchool), Is.EqualTo(expected));
            Assert.That(CombatFormulas.CalculatePeriodicDamage(caster, victim, 100, true, 0, FireSchool), Is.EqualTo(100),
                "armor does not reduce magic damage");
        }

        [Test]
        public void Tick_FollowsTheDamageAurasOfBothSides()
        {
            Stats caster = new() { DamageDealtPct = 20 };
            Stats victim = new() { DamageReceivedPct = -50 };

            Assert.That(CombatFormulas.CalculatePeriodicDamage(caster, victim, 100, true, 0, FireSchool), Is.EqualTo(60));
            Assert.That(CombatFormulas.CalculatePeriodicDamage(null, victim, 100, true, 0, FireSchool), Is.EqualTo(50),
                "a caster that is gone adds nothing");
        }

        [Test]
        public void Tick_NeverFallsBelowTheMinimumDamage()
        {
            Stats victim = new() { DamageReceivedPct = -100 };

            Assert.That(CombatFormulas.CalculatePeriodicDamage(new Stats(), victim, 5, true, 0, FireSchool),
                Is.EqualTo(CombatTuning.Current.MinDamage));
            Assert.That(CombatFormulas.CalculatePeriodicDamage(new Stats(), victim, 0, true, 0, FireSchool), Is.EqualTo(0));
        }

        /// <summary>Unit with settable primary stats, power from other sources, armor and damage auras.</summary>
        private sealed class Stats : IUnitStats
        {
            public int CurrentHp => 100;
            public int MaxHp => 100;
            public int Strength { get; set; }
            public int Agility { get; set; }
            public int Intelligence { get; set; }
            public int Willpower { get; set; }
            public int Armor { get; set; }
            public int Level { get; set; } = 10;
            public float HitRadius => 0.2f;
            public int AttackPowerBonus { get; set; }
            public int RangedPowerBonus { get; set; }
            public int SpellPowerBonus { get; set; }
            public int HealingPowerBonus { get; set; }
            public int DamageDealtPct { get; set; }
            public int DamageReceivedPct { get; set; }
            public int AttackPower => DerivedStatRules.AttackPower(Strength) + AttackPowerBonus;
            public int RangedPower => DerivedStatRules.RangedPower(Agility) + RangedPowerBonus;
            public int SpellPower => DerivedStatRules.SpellPower(Intelligence) + SpellPowerBonus;
            public int HealingPower => DerivedStatRules.HealingPower(Intelligence, Willpower) + HealingPowerBonus;
            public int DamageDealtPctMod => DamageDealtPct;
            public int DamageReceivedPctMod => DamageReceivedPct;
        }
    }
}
