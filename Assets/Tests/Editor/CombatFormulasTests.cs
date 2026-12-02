using NUnit.Framework;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Sichert die Kampf-Formeln gegen das C++-Vorbild ab: Chancen als reine
    /// Funktionen, Wuerfel-Pfade mit festem Seed.
    /// </summary>
    public sealed class CombatFormulasTests
    {
        private const int RollCount = 4000;

        private Random.State m_SavedRandomState;

        [SetUp]
        public void SeedRandom()
        {
            m_SavedRandomState = Random.state;
            Random.InitState(20261130);
        }

        [TearDown]
        public void RestoreRandom()
        {
            Random.state = m_SavedRandomState;
        }

        [Test]
        public void HitChance_OnlyPenalisesAttackersBelowTheTarget()
        {
            StubStats attacker = new() { Level = 10 };

            Assert.AreEqual(95, CombatFormulas.GetHitChance(attacker, new StubStats { Level = 10 }));
            Assert.AreEqual(95, CombatFormulas.GetHitChance(attacker, new StubStats { Level = 4 }));
            Assert.AreEqual(80, CombatFormulas.GetHitChance(attacker, new StubStats { Level = 13 }));
            Assert.AreEqual(45, CombatFormulas.GetHitChance(attacker, new StubStats { Level = 60 }),
                "Der Level-Rueckstand ist auf MaxLevelDiff begrenzt.");
        }

        [Test]
        public void HitChance_AddsSkillBonusUpToTheCap()
        {
            StubStats attacker = new() { Level = 10 };
            StubStats victim = new() { Level = 11 };

            Assert.AreEqual(93, CombatFormulas.GetHitChance(attacker, victim, hitBonus: 3));
            Assert.AreEqual(100, CombatFormulas.GetHitChance(attacker, victim, hitBonus: 50));
        }

        [Test]
        public void CritChance_AddsRatingAndLosesTwoPerLevelOfDeficit()
        {
            StubStats attacker = new() { Level = 10 };

            Assert.AreEqual(15, CombatFormulas.GetCritChance(attacker, new StubStats { Level = 10 }, critRating: 10));
            Assert.AreEqual(15, CombatFormulas.GetCritChance(attacker, new StubStats { Level = 1 }, critRating: 10));
            Assert.AreEqual(9, CombatFormulas.GetCritChance(attacker, new StubStats { Level = 13 }, critRating: 10));
            Assert.AreEqual(0, CombatFormulas.GetCritChance(attacker, new StubStats { Level = 20 }, critRating: 0));
        }

        [Test]
        public void DodgeChance_SumsBaseAgilityRatingAndBonus()
        {
            StubStats victim = new() { Agility = 40, DodgeChance = 3, DodgeChanceBonus = 4 };

            Assert.AreEqual(14, CombatFormulas.GetDodgeChance(victim));
            Assert.AreEqual(75, CombatFormulas.GetDodgeChance(new StubStats { DodgeChance = 500 }));
        }

        [Test]
        public void ParryChance_NeedsAWeapon()
        {
            StubStats victim = new() { ParryRating = 2, ParryChanceBonus = 3, Courage = 60 };

            Assert.AreEqual(12, CombatFormulas.GetParryChance(victim, hasWeapon: true));
            Assert.AreEqual(0, CombatFormulas.GetParryChance(victim, hasWeapon: false));
        }

        [Test]
        public void BlockChance_NeedsAShieldAndHasNoBase()
        {
            StubStats victim = new() { BlockRating = 4, BlockChanceBonus = 1, ShieldSkill = 10, Fortitude = 30 };

            Assert.AreEqual(8, CombatFormulas.GetBlockChance(victim, hasShield: true));
            Assert.AreEqual(0, CombatFormulas.GetBlockChance(victim, hasShield: false));
        }

        [Test]
        public void ResistChance_ComesFromResistanceAndLevelDeficit()
        {
            StubStats caster = new() { Level = 10 };

            Assert.AreEqual(0, CombatFormulas.GetResistChance(caster, new StubStats { Level = 10 }, resistValue: 0));
            Assert.AreEqual(10, CombatFormulas.GetResistChance(caster, new StubStats { Level = 10 }, resistValue: 100));
            Assert.AreEqual(16, CombatFormulas.GetResistChance(caster, new StubStats { Level = 12 }, resistValue: 100));
            Assert.AreEqual(75, CombatFormulas.GetResistChance(caster, new StubStats { Level = 10 }, resistValue: 5000));
        }

        [Test]
        public void ResistReduction_HalvesDamageAtOneHundredResistance()
        {
            Assert.AreEqual(200, CombatFormulas.ApplyResistReduction(200, resist: 0));
            Assert.AreEqual(100, CombatFormulas.ApplyResistReduction(200, resist: 100));
            Assert.AreEqual(50, CombatFormulas.ApplyResistReduction(200, resist: 900), "Cap bei 75 % Reduktion.");
        }

        [Test]
        public void ArmorReduction_ScalesWithTheAttackerLevel()
        {
            Assert.AreEqual(100, CombatFormulas.ApplyArmorReduction(200, armor: 340, attackerLevel: 20));
            Assert.AreEqual(147, CombatFormulas.ApplyArmorReduction(200, armor: 340, attackerLevel: 60),
                "Ruestung verliert gegen hoehere Angreifer an Wert.");
            Assert.AreEqual(50, CombatFormulas.ApplyArmorReduction(200, armor: 100000, attackerLevel: 1), "Cap bei 75 % Reduktion.");
        }

        [Test]
        public void PhysicalRoll_DodgesAtTheCappedChance()
        {
            StubStats attacker = new() { MeleeHitBonus = 5 };
            StubStats victim = new() { DodgeChance = 500, HasWeapon = false };

            int dodges = 0;
            for (int i = 0; i < RollCount; i++)
            {
                if (CombatFormulas.RollPhysicalHit(attacker, victim) == HitResult.Dodge)
                {
                    dodges++;
                }
            }

            Assert.AreEqual(0.75f, dodges / (float)RollCount, 0.04f);
        }

        [Test]
        public void PhysicalRoll_UsesRangedCritAndHitBonusForRangedAttacks()
        {
            StubStats attacker = new() { RangedHitBonus = 5, RangedCritChance = 95 };
            StubStats victim = Unavoidable();

            for (int i = 0; i < RollCount; i++)
            {
                Assert.AreEqual(HitResult.Crit, CombatFormulas.RollPhysicalHit(attacker, victim, ranged: true));
            }
        }

        [Test]
        public void PhysicalAbility_CanBeParriedForNoDamage()
        {
            StubStats attacker = new() { MeleeHitBonus = 5 };
            StubStats victim = new() { DodgeChance = -5, ParryRating = 500 };

            int parries = 0;
            for (int i = 0; i < RollCount; i++)
            {
                DamageInfo info = CombatFormulas.CalculateSpellDamage(
                    attacker, victim, effectValue: 1000, isMagical: false, resistValue: 0);
                if (info.HitResult == HitResult.Parry)
                {
                    parries++;
                    Assert.AreEqual(0, info.FinalDamage);
                }
            }

            Assert.AreEqual(0.75f, parries / (float)RollCount, 0.04f);
        }

        [Test]
        public void Block_KeepsSeventyPercentOfTheDamage()
        {
            StubStats attacker = new() { MeleeHitBonus = 5 };
            StubStats victim = new() { DodgeChance = -5, HasWeapon = false, HasShield = true, BlockRating = 500 };

            int blocks = 0;
            for (int i = 0; i < RollCount; i++)
            {
                DamageInfo info = CombatFormulas.CalculateSpellDamage(
                    attacker, victim, effectValue: 1000, isMagical: false, resistValue: 0);
                if (info.HitResult == HitResult.Block)
                {
                    blocks++;
                    Assert.That(info.FinalDamage, Is.InRange(630, 770));
                }
            }

            Assert.Greater(blocks, RollCount / 2);
        }

        [Test]
        public void MagicalSpell_IgnoresPhysicalAvoidance()
        {
            StubStats caster = new();
            StubStats victim = new() { DodgeChance = 500, ParryRating = 500, HasShield = true, BlockRating = 500 };

            for (int i = 0; i < RollCount; i++)
            {
                DamageInfo info = CombatFormulas.CalculateSpellDamage(
                    caster, victim, effectValue: 1000, isMagical: true, resistValue: 0);
                bool avoided = info.HitResult is HitResult.Dodge or HitResult.Parry or HitResult.Block;
                Assert.IsFalse(avoided, $"Magischer Treffer wurde physisch vermieden: {info.HitResult}");
            }
        }

        [Test]
        public void MagicalSpell_IsPartiallyResistedNotNegated()
        {
            StubStats caster = new();
            StubStats victim = new();

            int resists = 0;
            int hits = 0;
            for (int i = 0; i < RollCount; i++)
            {
                // 750 Resistenz: 75 % Resist-Chance und 75 % Reduktion (beides Cap).
                DamageInfo info = CombatFormulas.CalculateSpellDamage(
                    caster, victim, effectValue: 1000, isMagical: true, resistValue: 750);
                if (info.HitResult == HitResult.Resist)
                {
                    resists++;
                    Assert.That(info.FinalDamage, Is.InRange(112, 138));
                }
                else if (info.HitResult == HitResult.Hit)
                {
                    hits++;
                    Assert.That(info.FinalDamage, Is.InRange(225, 275));
                }
            }

            // 95 % Trefferchance, davon 75 % Resist.
            Assert.AreEqual(0.95f * 0.75f, resists / (float)RollCount, 0.04f);
            Assert.Greater(hits, 0);
        }

        [Test]
        public void AttackFlags_RemoveMissAndAvoidance()
        {
            StubStats attacker = new() { Level = 1 };
            StubStats victim = new()
            {
                Level = 5, DodgeChance = 500, ParryRating = 500, HasShield = true, BlockRating = 500,
            };
            const AttackFlags flags = AttackFlags.CantMiss | AttackFlags.CantDodge | AttackFlags.CantParry
                                      | AttackFlags.CantBlock | AttackFlags.CantCrit;

            for (int i = 0; i < RollCount; i++)
            {
                HitResult result = CombatFormulas.RollPhysicalHit(attacker, victim, ranged: true, flags);
                bool landed = result is HitResult.Hit or HitResult.GlancingBlow;
                Assert.IsTrue(landed, $"Unerwartetes Ergebnis: {result}");
            }
        }

        [Test]
        public void AttackFlags_IgnoreArmorAndResistances()
        {
            StubStats attacker = new() { MeleeHitBonus = 5 };
            StubStats armored = Unavoidable();
            armored.Armor = 100000;
            const AttackFlags noRolls = AttackFlags.CantMiss | AttackFlags.CantCrit;

            DamageInfo physical = CombatFormulas.CalculateSpellDamage(
                attacker, armored, effectValue: 1000, isMagical: false, resistValue: 0,
                flags: noRolls | AttackFlags.IgnoreArmor);
            DamageInfo magical = CombatFormulas.CalculateSpellDamage(
                attacker, new StubStats(), effectValue: 1000, isMagical: true, resistValue: 5000,
                flags: noRolls | AttackFlags.IgnoreResistances);

            Assert.That(physical.FinalDamage, Is.InRange(900, 1100));
            Assert.AreEqual(HitResult.Hit, magical.HitResult);
            Assert.That(magical.FinalDamage, Is.InRange(900, 1100));
        }

        [Test]
        public void PhysicalDamage_IsMitigatedByArmorAgainstTheAttackersLevel()
        {
            StubStats armored = Unavoidable();
            armored.Level = 1;
            armored.Armor = 340;
            const AttackFlags noRolls = AttackFlags.CantMiss | AttackFlags.CantCrit;

            DamageInfo equalConstant = CombatFormulas.CalculateSpellDamage(
                new StubStats { Level = 20 }, armored, effectValue: 1000, isMagical: false, resistValue: 0,
                flags: noRolls, variance: 0f);
            DamageInfo higherAttacker = CombatFormulas.CalculateSpellDamage(
                new StubStats { Level = 60 }, armored, effectValue: 1000, isMagical: false, resistValue: 0,
                flags: noRolls, variance: 0f);

            Assert.AreEqual(500, equalConstant.FinalDamage);
            Assert.AreEqual(734, higherAttacker.FinalDamage);
        }

        /// <summary>Ziel ohne Dodge, Parry und Block.</summary>
        private static StubStats Unavoidable() => new() { DodgeChance = -5, HasWeapon = false };

        private sealed class StubStats : IUnitStats
        {
            public int CurrentHp => 100;
            public int MaxHp => 100;
            public int Strength { get; set; }
            public int Agility { get; set; }
            public int Armor { get; set; }
            public int Level { get; set; } = 10;
            public float HitRadius => 0.2f;
            public int Willpower { get; set; }
            public int Courage { get; set; }
            public int Fortitude { get; set; }
            public int MeleeCritChance { get; set; }
            public int RangedCritChance { get; set; }
            public int SpellCritChance { get; set; }
            public int MeleeHitBonus { get; set; }
            public int RangedHitBonus { get; set; }
            public int DodgeChance { get; set; }
            public int DodgeChanceBonus { get; set; }
            public int ParryRating { get; set; }
            public int ParryChanceBonus { get; set; }
            public int BlockRating { get; set; }
            public int BlockChanceBonus { get; set; }
            public int ShieldSkill { get; set; }
            public bool HasWeapon { get; set; } = true;
            public bool HasShield { get; set; }
        }
    }
}
