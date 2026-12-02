using NUnit.Framework;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Stat model: every primary stat and every power or utility stat changes the outcome it is
    /// meant to change, and the power stats reproduce the former attribute formulas.
    /// </summary>
    public sealed class StatModelTests
    {
        private const AttackFlags NoRolls = AttackFlags.CantMiss | AttackFlags.CantCrit | AttackFlags.CantDodge
                                            | AttackFlags.CantParry | AttackFlags.CantBlock;
        private const int AlwaysCrit = 200;

        private CombatTuning m_SavedTuning;

        [SetUp]
        public void UseDefaultTuning()
        {
            m_SavedTuning = CombatTuning.Current;
            CombatTuning.Current = CombatTuning.Default;
        }

        [TearDown]
        public void RestoreTuning()
        {
            CombatTuning.Current = m_SavedTuning;
        }

        // ---- A: primary stats ----

        [Test]
        public void Strength_GivesAttackPowerAndPhysicalDamage()
        {
            Assert.That(new Stats { Strength = 37 }.AsUnit().AttackPower, Is.EqualTo(37));
            Assert.That(PhysicalHit(new Stats { Strength = 100 }), Is.EqualTo(PhysicalHit(new Stats()) + 10));
        }

        [Test]
        public void Agility_GivesRangedPowerAndRangedWeaponDamage()
        {
            Assert.That(new Stats { Agility = 28 }.AsUnit().RangedPower, Is.EqualTo(28));
            Assert.That(RangedWeaponHit(new Stats { Agility = 140 }), Is.EqualTo(RangedWeaponHit(new Stats()) + 10));
        }

        [Test]
        public void Intelligence_GivesSpellPowerHealingPowerAndMagicDamage()
        {
            IUnitStats caster = new Stats { Intelligence = 60 };
            Assert.That(caster.SpellPower, Is.EqualTo(60));
            Assert.That(caster.HealingPower, Is.EqualTo(60));
            Assert.That(CombatFormulas.GetSpellDamageBase(caster, 100, isMagical: true), Is.EqualTo(103));
        }

        [Test]
        public void Willpower_GivesHealingPowerManaAndMeditate()
        {
            Assert.That(new Stats { Willpower = 30 }.AsUnit().HealingPower, Is.EqualTo(60));
            Assert.That(CombatFormulas.GetSpellHealBase(new Stats { Willpower = 30 }, 100), Is.EqualTo(102));
            Assert.That(DerivedStatRules.MaxMana(10), Is.EqualTo(40));
            Assert.That(DerivedStatRules.Meditate(9), Is.EqualTo(4));
        }

        [Test]
        public void Fortitude_GivesHealthAndRegeneration()
        {
            Assert.That(DerivedStatRules.MaxHealth(10), Is.EqualTo(60));
            Assert.That(DerivedStatRules.Regeneration(9), Is.EqualTo(4));
        }

        [Test]
        public void FreshCharacter_HasEightyFiveHealthAndSeventyMana()
        {
            CharacterStart start = CharacterStart.Default;
            int fortitude = start.GetStat(PrimaryStat.Fortitude);
            int willpower = start.GetStat(PrimaryStat.Willpower);

            Assert.That(start.HealthPerLevel + DerivedStatRules.MaxHealth(fortitude), Is.EqualTo(85));
            Assert.That(start.ManaPerLevel + DerivedStatRules.MaxMana(willpower), Is.EqualTo(70));
        }

        [Test]
        public void Courage_GivesMechanicResistChanceUpToTheCap()
        {
            Assert.That(DerivedStatRules.MechanicResistChance(0), Is.EqualTo(0));
            Assert.That(DerivedStatRules.MechanicResistChance(45), Is.EqualTo(4));
            Assert.That(DerivedStatRules.MechanicResistChance(300), Is.EqualTo(30));
            Assert.That(DerivedStatRules.MechanicResistChance(5000), Is.EqualTo(50));
        }

        [Test]
        public void MechanicResistRoll_ResistsBelowTheChanceOnly()
        {
            const int courage = 200;

            Assert.That(DerivedStatRules.ResistsMechanic(courage, roll: 0), Is.True);
            Assert.That(DerivedStatRules.ResistsMechanic(courage, roll: 19), Is.True);
            Assert.That(DerivedStatRules.ResistsMechanic(courage, roll: 20), Is.False);
            Assert.That(DerivedStatRules.ResistsMechanic(0, roll: 0), Is.False);
        }

        [Test]
        public void Courage_GivesResistanceToEverySchool()
        {
            Assert.That(DerivedStatRules.ResistAll(27), Is.EqualTo(5));
        }

        [Test]
        public void ChangedAttributeCoefficient_ChangesTheDerivedValue()
        {
            CombatTuning.Current = CombatTuning.FromJson(
                "{\"attributes\":{\"health_per_fortitude\":10,\"attack_power_per_strength\":3}}", _ => { });

            Assert.That(DerivedStatRules.MaxHealth(10), Is.EqualTo(100));
            Assert.That(new Stats { Strength = 5 }.AsUnit().AttackPower, Is.EqualTo(15));
        }

        // ---- B: power stats ----

        [Test]
        public void PowerStats_GiveTheSameDamageAsTheFormerAttributeTerms()
        {
            int[] values = { 0, 5, 9, 10, 14, 19, 20, 37, 100, 255 };
            foreach (int value in values)
            {
                Assert.That(PowerRules.PhysicalDamageBonus(new Stats { Strength = value }), Is.EqualTo(value / 10), "STR " + value);
                Assert.That(PowerRules.RangedDamageBonus(new Stats { Agility = value }), Is.EqualTo(value / 14), "AGI " + value);
                Assert.That(PowerRules.MagicDamageBonus(new Stats { Intelligence = value }), Is.EqualTo(value / 20), "INT " + value);
            }
        }

        [Test]
        public void HealingPower_EqualsTheFormerTermsWhereRoundingAgrees()
        {
            // Frueher WIL/15 + INT/30 (einzeln abgerundet); gleich, wenn beide Divisionen aufgehen.
            (int Willpower, int Intelligence)[] exact = { (0, 0), (15, 0), (0, 30), (30, 60), (45, 90), (150, 300) };
            foreach ((int willpower, int intelligence) in exact)
            {
                int former = willpower / 15 + intelligence / 30;
                Assert.That(PowerRules.HealingBonus(new Stats { Willpower = willpower, Intelligence = intelligence }),
                    Is.EqualTo(former), $"WIL {willpower} INT {intelligence}");
            }
        }

        [Test]
        public void HealingPower_IsAtMostOnePointAboveTheFormerTerms()
        {
            // Die Reste beider Attribute zaehlen jetzt zusammen: WIL 7 + INT 16 gab 0, gibt jetzt 1.
            Assert.That(PowerRules.HealingBonus(new Stats { Willpower = 7, Intelligence = 16 }), Is.EqualTo(1));
            for (int willpower = 0; willpower <= 60; willpower++)
            {
                for (int intelligence = 0; intelligence <= 60; intelligence++)
                {
                    int former = willpower / 15 + intelligence / 30;
                    int now = PowerRules.HealingBonus(new Stats { Willpower = willpower, Intelligence = intelligence });
                    Assert.That(now - former, Is.InRange(0, 1), $"WIL {willpower} INT {intelligence}");
                }
            }
        }

        [Test]
        public void PowerFromEquipment_RaisesDamageAndHealing()
        {
            Assert.That(PhysicalHit(new Stats { AttackPowerBonus = 50 }), Is.EqualTo(PhysicalHit(new Stats()) + 5));
            Assert.That(RangedWeaponHit(new Stats { RangedPowerBonus = 28 }), Is.EqualTo(RangedWeaponHit(new Stats()) + 2));
            Assert.That(CombatFormulas.GetSpellDamageBase(new Stats { SpellPowerBonus = 40 }, 100, isMagical: true), Is.EqualTo(102));
            Assert.That(CombatFormulas.GetSpellHealBase(new Stats { HealingPowerBonus = 90 }, 100), Is.EqualTo(103));
        }

        [Test]
        public void PeriodicTick_GetsThePowerBonusSpreadOverItsTicks()
        {
            Assert.That(PowerRules.PerTick(bonus: 10, tickCount: 4), Is.EqualTo(2));
            Assert.That(PowerRules.PerTick(bonus: 3, tickCount: 4), Is.EqualTo(0));
            Assert.That(PowerRules.PerTick(bonus: 10, tickCount: 0), Is.EqualTo(10));
        }

        // ---- C: further stats ----

        [Test]
        public void CriticalDamage_RaisesTheCritFactorOfDamageAndHeals()
        {
            Stats plain = new() { SpellCritChance = AlwaysCrit };
            Stats sharp = new() { SpellCritChance = AlwaysCrit, CriticalDamage = 50 };

            Assert.That(PowerRules.CriticalFactor(sharp), Is.EqualTo(2.5f).Within(0.0001f));
            Assert.That(MagicCrit(plain), Is.EqualTo(2000));
            Assert.That(MagicCrit(sharp), Is.EqualTo(2500));
            Assert.That(CombatFormulas.CalculateSpellHeal(plain, null, 100, variance: 0f), Is.EqualTo(200));
            Assert.That(CombatFormulas.CalculateSpellHeal(sharp, null, 100, variance: 0f), Is.EqualTo(250));
        }

        [Test]
        public void HitRating_RaisesTheHitChanceInsideTheBounds()
        {
            Stats victim = new() { Level = 13 };

            Assert.That(CombatFormulas.GetHitChance(new Stats(), victim), Is.EqualTo(80));
            Assert.That(CombatFormulas.GetHitChance(new Stats { HitRating = 5 }, victim), Is.EqualTo(85));
            Assert.That(CombatFormulas.GetHitChance(new Stats { HitRating = 500 }, victim), Is.EqualTo(100));
        }

        [Test]
        public void AttackSpeed_ShortensTheSwingInterval()
        {
            Assert.That(SwingTimerRules.ComputeIntervalMs(2000, 0, 0, speedPct: 0), Is.EqualTo(2000));
            Assert.That(SwingTimerRules.ComputeIntervalMs(2000, 0, 0, speedPct: 25), Is.EqualTo(1600));
            Assert.That(SwingTimerRules.ComputeIntervalMs(2000, 0, 0, speedPct: 100000), Is.EqualTo(SwingTimerRules.MinIntervalMs));
        }

        [Test]
        public void CastSpeed_ShortensCastTimesDownToTheFloor()
        {
            Assert.That(SpeedRules.CastTimeMs(2000, 0), Is.EqualTo(2000));
            Assert.That(SpeedRules.CastTimeMs(2000, 100), Is.EqualTo(1000));
            Assert.That(SpeedRules.CastTimeMs(2000, 5000), Is.EqualTo(250));
            Assert.That(SpeedRules.CastTimeMs(200, 100), Is.EqualTo(200), "A cast below the floor keeps its time.");
            Assert.That(SpeedRules.CastTimeMs(0, 100), Is.EqualTo(0), "An instant spell stays instant.");
            Assert.That(SpeedRules.CastTimeMs(2000, -50), Is.EqualTo(2000));
        }

        [Test]
        public void CooldownReduction_ShortensCooldownsUpToTheCap()
        {
            Assert.That(SpeedRules.CooldownMs(10000, 0), Is.EqualTo(10000));
            Assert.That(SpeedRules.CooldownMs(10000, 20), Is.EqualTo(8000));
            Assert.That(SpeedRules.CooldownMs(10000, 90), Is.EqualTo(6000));
            Assert.That(SpeedRules.CooldownMs(0, 20), Is.EqualTo(0));
        }

        [Test]
        public void LifeStealAndManaSteal_ReturnAShareOfTheDamageDealt()
        {
            Assert.That(OnHitRules.StealAmount(damageDealt: 200, stealPercent: 10), Is.EqualTo(20));
            Assert.That(OnHitRules.StealAmount(damageDealt: 200, stealPercent: 0), Is.EqualTo(0));
            Assert.That(OnHitRules.StealAmount(damageDealt: 0, stealPercent: 10), Is.EqualTo(0));
            Assert.That(OnHitRules.StealAmount(damageDealt: 200, stealPercent: 500), Is.EqualTo(200));
        }

        [Test]
        public void Thorns_ReturnsFlatDamageReducedByTheAttackersArmor()
        {
            Assert.That(OnHitRules.ThornsDamage(50, new Stats { Level = 1 }, ownerLevel: 1), Is.EqualTo(50));
            Assert.That(OnHitRules.ThornsDamage(50, new Stats { Level = 1, Armor = 55 }, ownerLevel: 1), Is.EqualTo(25));
            Assert.That(OnHitRules.ThornsDamage(50, new Stats { Level = 1, Armor = 55 }, ownerLevel: 25), Is.EqualTo(44),
                "the level of the thorns owner sets the armour constant");
            Assert.That(OnHitRules.ThornsDamage(0, new Stats(), ownerLevel: 1), Is.EqualTo(0));
        }

        [Test]
        public void MoveSpeed_RaisesTheMovementFactorUpToTheCap()
        {
            Assert.That(SpeedRules.MoveSpeedFactor(0), Is.EqualTo(1f));
            Assert.That(SpeedRules.MoveSpeedFactor(20), Is.EqualTo(1.2f).Within(0.0001f));
            Assert.That(SpeedRules.MoveSpeedFactor(80), Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(SpeedRules.MoveSpeedFactor(-30), Is.EqualTo(1f));
        }

        [Test]
        public void MagicFind_RaisesTheWeightOfHigherQualitiesOnly()
        {
            Assert.That(LootRoller.MagicFindWeight(10f, quality: 1, magicFind: 100), Is.EqualTo(10f));
            Assert.That(LootRoller.MagicFindWeight(10f, quality: 2, magicFind: 100), Is.EqualTo(10f));
            Assert.That(LootRoller.MagicFindWeight(10f, quality: 3, magicFind: 100), Is.EqualTo(12.5f).Within(0.0001f));
            Assert.That(LootRoller.MagicFindWeight(10f, quality: 6, magicFind: 100), Is.EqualTo(20f).Within(0.0001f));
            Assert.That(LootRoller.MagicFindWeight(10f, quality: 6, magicFind: 0), Is.EqualTo(10f));
        }

        [Test]
        public void MagicFind_ShiftsTheQualityPickTowardHigherQualities()
        {
            const int samples = 200;
            int plain = 0;
            int lucky = 0;
            for (int index = 0; index < samples; index++)
            {
                FixedRandom random = new((index + 0.5) / samples);
                plain += LootRoller.PickQuality(LootRank.Normal, DropRules.Default, random, magicFind: 0);
                lucky += LootRoller.PickQuality(LootRank.Normal, DropRules.Default, random, magicFind: 300);
            }

            Assert.That(lucky, Is.GreaterThan(plain));
        }

        [Test]
        public void GoldFind_MultipliesTheGoldOfADrop()
        {
            Assert.That(LootRoller.GoldWithFind(100, goldFind: 0), Is.EqualTo(100));
            Assert.That(LootRoller.GoldWithFind(100, goldFind: 50), Is.EqualTo(150));
            Assert.That(LootRoller.GoldWithFind(3, goldFind: 50), Is.EqualTo(5));
        }

        [Test]
        public void ExperienceBonus_RaisesKillExperience()
        {
            Assert.That(ExperienceRules.WithBonus(100, bonusPercent: 0), Is.EqualTo(100));
            Assert.That(ExperienceRules.WithBonus(100, bonusPercent: 10), Is.EqualTo(110));
            Assert.That(ExperienceRules.WithBonus(0, bonusPercent: 10), Is.EqualTo(0));
        }

        [Test]
        public void ResistAll_AddsToEveryMagicSchoolButNotToPhysical()
        {
            Stats victim = new() { ResistFire = 10, ResistAll = 5 };

            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Fire), Is.EqualTo(15));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Frost), Is.EqualTo(5));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Shadow), Is.EqualTo(5));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Holy), Is.EqualTo(5));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Physical), Is.EqualTo(0));
        }

        [Test]
        public void HealthAndManaPercent_RaiseTheMaximumAfterTheFlatSources()
        {
            Assert.That(DerivedStatRules.WithPercentBonus(200, 0), Is.EqualTo(200));
            Assert.That(DerivedStatRules.WithPercentBonus(200, 10), Is.EqualTo(220));
            Assert.That(DerivedStatRules.WithPercentBonus(85, 10), Is.EqualTo(94));
        }

        // ---- helpers ----

        private static int PhysicalHit(Stats attacker)
        {
            return CombatFormulas.CalculateSpellDamage(
                attacker, new Stats(), effectValue: 100, isMagical: false, resistValue: 0, flags: NoRolls, variance: 0f).FinalDamage;
        }

        private static int RangedWeaponHit(Stats attacker)
        {
            attacker.BaseRangedWeaponDamage = 100;
            return CombatFormulas.CalculateSpellDamage(
                attacker, new Stats(), effectValue: 100, isMagical: false, resistValue: 0,
                weaponPercent: true, useRangedWeapon: true, flags: NoRolls, variance: 0f).FinalDamage;
        }

        private static int MagicCrit(Stats caster)
        {
            return CombatFormulas.CalculateSpellDamage(
                caster, new Stats(), effectValue: 1000, isMagical: true, resistValue: 0,
                flags: AttackFlags.CantMiss, variance: 0f).FinalDamage;
        }

        private sealed class FixedRandom : DropRandom
        {
            private readonly double m_Unit;

            public FixedRandom(double unit)
            {
                m_Unit = unit;
            }

            public override double NextUnit() => m_Unit;
        }

        /// <summary>Unit whose power stats are the attribute contribution plus a settable bonus, like equipment.</summary>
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
            public int SpellCritChance { get; set; }
            public int BaseRangedWeaponDamage { get; set; }
            public int ResistFire { get; set; }
            public int ResistAll { get; set; }
            public int CriticalDamage { get; set; }
            public int HitRating { get; set; }
            public int AttackPowerBonus { get; set; }
            public int RangedPowerBonus { get; set; }
            public int SpellPowerBonus { get; set; }
            public int HealingPowerBonus { get; set; }
            public int AttackPower => DerivedStatRules.AttackPower(Strength) + AttackPowerBonus;
            public int RangedPower => DerivedStatRules.RangedPower(Agility) + RangedPowerBonus;
            public int SpellPower => DerivedStatRules.SpellPower(Intelligence) + SpellPowerBonus;
            public int HealingPower => DerivedStatRules.HealingPower(Intelligence, Willpower) + HealingPowerBonus;
            public int DodgeChance => -5;
            public bool HasWeapon => false;

            /// <summary>This unit through the interface, so default members are reachable.</summary>
            public IUnitStats AsUnit() => this;
        }
    }
}
