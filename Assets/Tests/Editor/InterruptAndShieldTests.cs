using NUnit.Framework;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Checks which events remove an aura or stop a running cast, and how a shield is detected.
    /// </summary>
    public sealed class InterruptAndShieldTests
    {
        // prevention_type values as they occur in the spell data.
        private const int PreventionPacify = 2;
        private const int PreventionMagic = 8208;

        // ---- Aura interrupt flags ----------------------------------------------

        [TestCase(32, AuraInterruptCause.DirectDamageTaken, true)]
        [TestCase(32, AuraInterruptCause.PeriodicDamageTaken, true)]
        [TestCase(64, AuraInterruptCause.DirectDamageTaken, true)]
        [TestCase(64, AuraInterruptCause.PeriodicDamageTaken, false)]
        [TestCase(4, AuraInterruptCause.CastStart, true)]
        [TestCase(4, AuraInterruptCause.Movement, false)]
        [TestCase(8, AuraInterruptCause.Movement, true)]
        [TestCase(8, AuraInterruptCause.CastStart, false)]
        [TestCase(16, AuraInterruptCause.DirectDamageTaken, false)]
        [TestCase(0, AuraInterruptCause.DirectDamageTaken, false)]
        [TestCase(32, AuraInterruptCause.DamageDealt, false)]
        public void AnAuraBreaksOnTheCausesNamedByItsFlags(int auraInterruptFlags, AuraInterruptCause cause, bool removed)
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(
                null, MechanicsTestSpells.MechanicDebuff(entry: 75, Mechanic.Fear, auraInterruptFlags), 1);

            unit.Auras.RemoveInterruptedBy(cause);

            Assert.That(unit.Auras.HasAura(75), Is.EqualTo(!removed));
        }

        [Test]
        public void ADamageTickBreaksOnlyTheAurasThatReactToAnyDamage()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(
                null, MechanicsTestSpells.MechanicDebuff(entry: 37, Mechanic.Polymorph, auraInterruptFlags: 32), 1);
            unit.Auras.ApplyAuraFromSpell(
                null, MechanicsTestSpells.MechanicDebuff(entry: 75, Mechanic.Fear, auraInterruptFlags: 64), 1);
            int changes = 0;
            unit.Auras.OnChanged += () => changes++;

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.PeriodicDamageTaken);

            Assert.That(unit.Auras.HasAura(37), Is.False);
            Assert.That(unit.Auras.HasAura(75), Is.True);
            Assert.That(unit.Auras.IsFeared, Is.True);
            Assert.That(unit.Auras.IsStunned, Is.False);
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void ATickOfAPeriodicAuraIsMarkedAsPeriodicDamage()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            SpellTemplate dot = new()
            {
                Entry = 9,
                Interval = 1000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.PeriodicDamage,
                Effect1Data2 = 10,
            };
            unit.Auras.ApplyAuraFromSpell(null, dot, 1);

            unit.Auras.Update(1000);

            Assert.That(unit.DamageEvents, Is.EqualTo(1));
            Assert.That(unit.LastDamage.IsPeriodic, Is.True);
        }

        // ---- Cast interrupts ---------------------------------------------------

        [TestCase(Mechanic.Stun, CastResult.CasterStunned)]
        [TestCase(Mechanic.Sleep, CastResult.CasterSleeping)]
        [TestCase(Mechanic.Incapacitated, CastResult.CasterIncapacitated)]
        [TestCase(Mechanic.Fear, CastResult.CasterFeared)]
        [TestCase(Mechanic.Polymorph, CastResult.CasterPolymorphed)]
        public void ARunningCastStopsWhenTheCasterLosesControl(Mechanic mechanic, CastResult reason)
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(preventionType: 0);

            Assert.That(CastInterruptRules.InterruptedByMechanics(spell, 0), Is.EqualTo(CastResult.Success));
            Assert.That(CastInterruptRules.InterruptedByMechanics(spell, MechanicMasks.Of(mechanic)), Is.EqualTo(reason));
        }

        [Test]
        public void ARunningCastStopsOnSilenceOrPacifyOnlyIfTheSpellIsSubjectToIt()
        {
            SpellTemplate magic = MechanicsTestSpells.SelfSpell(PreventionMagic);
            SpellTemplate shot = MechanicsTestSpells.SelfSpell(PreventionPacify);

            Assert.That(
                CastInterruptRules.InterruptedByMechanics(magic, MechanicMasks.Silence), Is.EqualTo(CastResult.CasterSilenced));
            Assert.That(CastInterruptRules.InterruptedByMechanics(magic, MechanicMasks.Pacify), Is.EqualTo(CastResult.Success));
            Assert.That(
                CastInterruptRules.InterruptedByMechanics(shot, MechanicMasks.Pacify), Is.EqualTo(CastResult.CasterPacified));
            Assert.That(CastInterruptRules.InterruptedByMechanics(shot, MechanicMasks.Silence), Is.EqualTo(CastResult.Success));
        }

        [TestCase(32, false, true)]
        [TestCase(32, true, true)]
        [TestCase(40, true, true)]
        [TestCase(64, false, true)]
        [TestCase(64, true, false)]
        [TestCase(0, false, false)]
        [TestCase(8, false, false)]
        [TestCase(12, false, false)]
        [TestCase(24, false, false)]
        public void DamageStopsARunningCastAsItsFlagsSay(int castInterruptFlags, bool periodicDamage, bool interrupted)
        {
            SpellTemplate spell = new() { CastTime = 2000, CastInterruptFlags = castInterruptFlags };

            Assert.That(CastInterruptRules.InterruptedByDamage(spell, periodicDamage), Is.EqualTo(interrupted));
        }

        // ---- Shield detection --------------------------------------------------

        [TestCase(OffhandType.Buckler, true)]
        [TestCase(OffhandType.Shield, true)]
        [TestCase(OffhandType.Torch, false)]
        [TestCase(OffhandType.Orb, false)]
        public void APlayerHasAShieldOnlyWithABlockingOffhand(OffhandType type, bool expected)
        {
            OffhandDefinition offhand = new() { Id = "x", Type = type };

            Assert.That(ShieldRules.HasShield(usesEquipment: true, offhand, shieldSkill: 0), Is.EqualTo(expected));
        }

        [Test]
        public void APlayerWithoutOffhandHasNoShieldWhateverItsShieldSkill()
        {
            Assert.That(ShieldRules.HasShield(usesEquipment: true, offhand: null, shieldSkill: 50), Is.False);
        }

        [Test]
        public void AnNpcHasAShieldWhenItsShieldSkillIsPositive()
        {
            Assert.That(ShieldRules.HasShield(usesEquipment: false, offhand: null, shieldSkill: 1), Is.True);
            Assert.That(ShieldRules.HasShield(usesEquipment: false, offhand: null, shieldSkill: 0), Is.False);
        }

        [Test]
        public void ABucklerGivesItsWearerABlockChance()
        {
            OffhandDefinition buckler = new() { Id = "buckler", Type = OffhandType.Buckler, BlockChance = 5 };
            OffhandDefinition torch = new() { Id = "torch", Type = OffhandType.Torch, BlockChance = 5 };
            BlockStats withBuckler = new() { BlockRating = ShieldRules.EquipmentBlockRating(buckler) };

            Assert.That(ShieldRules.EquipmentBlockRating(torch), Is.Zero);
            Assert.That(ShieldRules.EquipmentBlockRating(null), Is.Zero);
            Assert.That(
                CombatFormulas.GetBlockChance(withBuckler, ShieldRules.HasShield(true, buckler, 0)),
                Is.EqualTo(5));
            Assert.That(CombatFormulas.GetBlockChance(withBuckler, ShieldRules.HasShield(true, null, 0)), Is.Zero);
        }

        /// <summary>Stats of a unit whose only relevant value is its block rating.</summary>
        private sealed class BlockStats : IUnitStats
        {
            public int CurrentHp => 100;
            public int MaxHp => 100;
            public int Strength => 0;
            public int Armor => 0;
            public int Level => 1;
            public float HitRadius => 0.2f;
            public int BlockRating { get; set; }
        }
    }
}
