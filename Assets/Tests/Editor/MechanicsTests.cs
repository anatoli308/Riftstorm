using System;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Checks crowd-control mechanics: which mechanic prevents which spell, sleep, stealth
    /// and mechanic immunity.
    /// </summary>
    public sealed class MechanicsTests
    {
        // prevention_type values as they occur in the spell data.
        private const int PreventionPacify = 2;
        private const int PreventionRoot = 8;
        private const int PreventionSilence = 16;
        private const int PreventionMagic = 8208;
        private const int PreventionUnknownBits = 1 | 8192;

        // ---- Prevention type ---------------------------------------------------

        [TestCase(PreventionSilence, CastResult.CasterSilenced)]
        [TestCase(PreventionMagic, CastResult.CasterSilenced)]
        [TestCase(PreventionPacify, CastResult.Success)]
        [TestCase(PreventionRoot, CastResult.Success)]
        [TestCase(0, CastResult.Success)]
        public void SilenceStopsOnlySpellsThatCarryTheSilenceBit(int preventionType, CastResult expected)
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(preventionType);

            Assert.That(SpellMechanicRules.CheckCaster(spell, MechanicMasks.Silence), Is.EqualTo(expected));
        }

        [TestCase(PreventionPacify, CastResult.CasterPacified)]
        [TestCase(PreventionMagic, CastResult.Success)]
        [TestCase(0, CastResult.Success)]
        public void PacifyStopsOnlySpellsThatCarryThePacifyBit(int preventionType, CastResult expected)
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(preventionType);

            Assert.That(SpellMechanicRules.CheckCaster(spell, MechanicMasks.Pacify), Is.EqualTo(expected));
        }

        [TestCase(PreventionRoot, CastResult.CasterRooted)]
        [TestCase(PreventionMagic, CastResult.Success)]
        [TestCase(PreventionPacify, CastResult.Success)]
        public void RootStopsOnlySpellsThatCarryTheRootBit(int preventionType, CastResult expected)
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(preventionType);

            Assert.That(SpellMechanicRules.CheckCaster(spell, MechanicMasks.Root), Is.EqualTo(expected));
        }

        [TestCase(SpellEffect.MeleeAtk)]
        [TestCase(SpellEffect.RangedAtk)]
        public void AutoAttacksAreStoppedByPacifyEvenWithoutTheBit(SpellEffect attackEffect)
        {
            SpellTemplate attack = new() { Effect1 = attackEffect, Effect1TargetType = SpellTargetType.UnitHostile };

            Assert.That(SpellMechanicRules.CheckCaster(attack, MechanicMasks.Pacify), Is.EqualTo(CastResult.CasterPacified));
            Assert.That(SpellMechanicRules.CheckCaster(attack, MechanicMasks.Silence), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void UnknownPreventionBitsStopNothing()
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(PreventionUnknownBits);
            int mask = MechanicMasks.Silence | MechanicMasks.Pacify | MechanicMasks.Root;

            Assert.That(SpellMechanicRules.CheckCaster(spell, mask), Is.EqualTo(CastResult.Success));
        }

        [TestCase(Mechanic.Stun, CastResult.CasterStunned)]
        [TestCase(Mechanic.Sleep, CastResult.CasterSleeping)]
        [TestCase(Mechanic.Incapacitated, CastResult.CasterIncapacitated)]
        [TestCase(Mechanic.Polymorph, CastResult.CasterPolymorphed)]
        [TestCase(Mechanic.Fear, CastResult.CasterFeared)]
        public void LossOfControlStopsEverySpell(Mechanic mechanic, CastResult expected)
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(preventionType: 0);

            Assert.That(SpellMechanicRules.CheckCaster(spell, MechanicMasks.Of(mechanic)), Is.EqualTo(expected));
        }

        [TestCase(Mechanic.Stun, SpellAttributes.IgnoreStun)]
        [TestCase(Mechanic.Sleep, SpellAttributes.IgnoreSleep)]
        [TestCase(Mechanic.Incapacitated, SpellAttributes.IgnoreIncapacitated)]
        [TestCase(Mechanic.Polymorph, SpellAttributes.IgnorePolymorph)]
        [TestCase(Mechanic.Fear, SpellAttributes.IgnoreFear)]
        public void AnIgnoreAttributeLetsTheSpellThroughItsMechanicOnly(Mechanic mechanic, SpellAttributes ignore)
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(preventionType: 0);
            spell.Attributes = ignore;
            int everyLossOfControl = MechanicMasks.Incapacitating | MechanicMasks.Fear;

            Assert.That(SpellMechanicRules.CheckCaster(spell, MechanicMasks.Of(mechanic)), Is.EqualTo(CastResult.Success));
            Assert.That(SpellMechanicRules.CheckCaster(spell, everyLossOfControl), Is.Not.EqualTo(CastResult.Success));
        }

        [Test]
        public void SnareAndStealthStopNoSpell()
        {
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(PreventionMagic | PreventionPacify | PreventionRoot);
            int mask = MechanicMasks.Of(Mechanic.Snare) | MechanicMasks.Stealth;

            Assert.That(SpellMechanicRules.CheckCaster(spell, mask), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void TheCasterValidationReportsTheMechanicOfAnActiveAura()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();
            SpellTemplate magic = MechanicsTestSpells.SelfSpell(PreventionMagic);
            SpellTemplate swing = MechanicsTestSpells.SelfSpell(PreventionPacify);

            caster.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 14, Mechanic.Pacify), 1);

            Assert.That(SpellCaster.Validate(caster, magic, caster), Is.EqualTo(CastResult.Success));
            Assert.That(SpellCaster.Validate(caster, swing, caster), Is.EqualTo(CastResult.CasterPacified));

            caster.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 303, Mechanic.Silence), 1);

            Assert.That(SpellCaster.Validate(caster, magic, caster), Is.EqualTo(CastResult.CasterSilenced));
        }

        [Test]
        public void AUnitThatOnlyReportsItsBasicStatesIsCheckedThroughThem()
        {
            BasicStateUnit silenced = new() { Silenced = true };
            BasicStateUnit stunned = new() { Stunned = true };
            SpellTemplate magic = MechanicsTestSpells.SelfSpell(PreventionMagic);
            SpellTemplate swing = MechanicsTestSpells.SelfSpell(PreventionPacify);

            Assert.That(SpellCaster.Validate(silenced, magic, silenced), Is.EqualTo(CastResult.CasterSilenced));
            Assert.That(SpellCaster.Validate(silenced, swing, silenced), Is.EqualTo(CastResult.Success));
            Assert.That(SpellCaster.Validate(stunned, swing, stunned), Is.EqualTo(CastResult.CasterStunned));
        }

        [Test]
        public void TheMechanicFailuresHaveTheirOwnToastTexts()
        {
            Assert.That(CastResultStrings.Get(CastResult.CasterPacified), Is.EqualTo("You are pacified."));
            Assert.That(CastResultStrings.Get(CastResult.CasterRooted), Is.EqualTo("You are rooted."));
            Assert.That(CastResultStrings.Get(CastResult.CasterSleeping), Is.EqualTo("You are asleep."));
            Assert.That(CastResultStrings.Get(CastResult.CasterIncapacitated), Is.EqualTo("You are incapacitated."));
            Assert.That(CastResultStrings.Get(CastResult.CasterFeared), Is.EqualTo("You are fleeing in fear."));
            Assert.That(CastResultStrings.Get(CastResult.CasterPolymorphed), Is.EqualTo("You are polymorphed."));
            Assert.That(CastResultStrings.Get(CastResult.Interrupted), Is.EqualTo("Interrupted."));
        }

        // ---- Sleep -------------------------------------------------------------

        [Test]
        public void ASleepingUnitCanNeitherActNorMoveNorCast()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            SpellTemplate anySpell = MechanicsTestSpells.SelfSpell(preventionType: 0);

            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 51, Mechanic.Sleep), 1);

            Assert.That(unit.Auras.IsStunned, Is.True);
            Assert.That(unit.Auras.IsImmobilized, Is.True);
            Assert.That(SpellCaster.Validate(unit, anySpell, unit), Is.EqualTo(CastResult.CasterSleeping));
        }

        [TestCase(AuraInterruptCause.DirectDamageTaken)]
        [TestCase(AuraInterruptCause.PeriodicDamageTaken)]
        public void AnyDamageWakesASleepingUnitEvenWithoutInterruptFlagsInTheData(AuraInterruptCause damage)
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(
                null, MechanicsTestSpells.MechanicDebuff(entry: 51, Mechanic.Sleep, auraInterruptFlags: 0), 1);

            unit.Auras.RemoveInterruptedBy(damage);

            Assert.That(unit.Auras.Count, Is.Zero);
            Assert.That(unit.Auras.IsStunned, Is.False);
        }

        [Test]
        public void SleepSurvivesMovementCastStartAndDamageDealt()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 51, Mechanic.Sleep), 1);

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.Movement);
            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.CastStart);
            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.DamageDealt);

            Assert.That(unit.Auras.HasAura(51), Is.True);
        }

        // ---- Stealth -----------------------------------------------------------

        [Test]
        public void AStealthAuraMarksTheUnitAsStealthedWithoutDisablingIt()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();

            Assert.That(unit.Auras.IsStealthed, Is.False);

            unit.Auras.ApplyAuraFromSpell(unit, MechanicsTestSpells.Stealth(auraInterruptFlags: 48), 1);

            Assert.That(unit.Auras.IsStealthed, Is.True);
            Assert.That(unit.Auras.IsStunned, Is.False);
        }

        [Test]
        public void StealthEndsWhenTheUnitDealsDamage()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(unit, MechanicsTestSpells.Stealth(auraInterruptFlags: 0), 1);

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.DamageDealt);

            Assert.That(unit.Auras.IsStealthed, Is.False);
        }

        [Test]
        public void StealthEndsWhenTheUnitStartsAnotherCastButNotItsOwn()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(unit, MechanicsTestSpells.Stealth(auraInterruptFlags: 0), 1);

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.CastStart, exceptSpellEntry: MechanicsTestSpells.StealthEntry);

            Assert.That(unit.Auras.IsStealthed, Is.True);

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.CastStart, exceptSpellEntry: 81);

            Assert.That(unit.Auras.IsStealthed, Is.False);
        }

        [TestCase(48, false)]
        [TestCase(32, false)]
        [TestCase(0, true)]
        public void DamageTakenEndsStealthOnlyIfTheSpellSaysSo(int auraInterruptFlags, bool stillStealthed)
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(unit, MechanicsTestSpells.Stealth(auraInterruptFlags), 1);

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.DirectDamageTaken);

            Assert.That(unit.Auras.IsStealthed, Is.EqualTo(stillStealthed));
        }

        [Test]
        public void StealthSurvivesMovement()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(unit, MechanicsTestSpells.Stealth(auraInterruptFlags: 48), 1);

            unit.Auras.RemoveInterruptedBy(AuraInterruptCause.Movement);

            Assert.That(unit.Auras.IsStealthed, Is.True);
        }

        [Test]
        public void DroppingThreatReportsWhetherTheUnitWasListed()
        {
            ThreatManager threat = new();
            threat.AddThreat(7UL, 10);

            Assert.That(threat.RemoveThreat(7UL), Is.True);
            Assert.That(threat.RemoveThreat(7UL), Is.False);
            Assert.That(threat.HasThreat, Is.False);
        }

        // ---- Mechanic immunity -------------------------------------------------

        [TestCase(Mechanic.Pacify)]
        [TestCase(Mechanic.Sleep)]
        [TestCase(Mechanic.Stealth)]
        [TestCase(Mechanic.Stun)]
        public void AnImmunityAuraSwallowsTheMechanicItNames(Mechanic mechanic)
        {
            MechanicsTestUnit caster = new() { FactionId = 1 };
            MechanicsTestUnit target = MechanicsTestUnit.WithAuras();
            target.FactionId = 2;
            SpellTemplate immunity = new()
            {
                Entry = 1,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.MechanicImmunity,
                Effect1Data2 = MechanicMasks.Of(mechanic),
                Effect1Positive = 1,
            };
            target.Auras.ApplyAuraFromSpell(target, immunity, 1);

            SpellExecutor.ApplyAllEffectsAtImpact(
                caster, MechanicsTestSpells.MechanicDebuff(entry: 2, mechanic), target, CastDestination.None);
            SpellExecutor.ApplyAllEffectsAtImpact(
                caster, MechanicsTestSpells.MechanicDebuff(entry: 3, Mechanic.Root), target, CastDestination.None);

            Assert.That(target.Auras.HasAura(2), Is.False);
            Assert.That(target.Auras.HasAura(3), Is.True);
        }

        [Test]
        public void AnImmunityMaskIsNotReadAsAMechanicIndex()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            SpellTemplate fearImmunity = new()
            {
                Entry = 64,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.MechanicImmunity,
                Effect1Data2 = MechanicMasks.Fear,
                Effect1Positive = 1,
            };

            unit.Auras.ApplyAuraFromSpell(unit, fearImmunity, 1);

            Assert.That(MechanicMasks.Fear, Is.EqualTo((int)Mechanic.Root));
            Assert.That(unit.Auras.HasMechanicImmunity(Mechanic.Fear), Is.True);
            Assert.That(unit.Auras.HasMechanicImmunity(Mechanic.Root), Is.False);
        }

        [TestCase(Mechanic.Pacify)]
        [TestCase(Mechanic.Sleep)]
        [TestCase(Mechanic.Stealth)]
        public void AUnitsOwnImmunityMaskRejectsTheMechanic(Mechanic mechanic)
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.MechanicImmuneMask = MechanicMasks.Of(mechanic);

            bool applied = unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 2, mechanic), 1);
            bool otherApplied = unit.Auras.ApplyAuraFromSpell(
                null, MechanicsTestSpells.MechanicDebuff(entry: 3, Mechanic.Root), 1);

            Assert.That(applied, Is.False);
            Assert.That(otherApplied, Is.True);
            Assert.That(unit.Auras.HasMechanic(mechanic), Is.False);
        }

        [Test]
        public void TheImmunityMaskDoesNotRejectAUnitsOwnStealth()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.MechanicImmuneMask = MechanicMasks.Stealth;

            unit.Auras.ApplyAuraFromSpell(unit, MechanicsTestSpells.Stealth(auraInterruptFlags: 48), 1);

            Assert.That(unit.Auras.IsStealthed, Is.True);
        }

        /// <summary>Unit without auras that reports only stunned, silenced and rooted, as the interface requires.</summary>
        private sealed class BasicStateUnit : ICombatUnit
        {
            public bool Stunned { get; set; }
            public bool Silenced { get; set; }

            public ulong Guid => 0UL;
            public int Health => 100;
            public int MaxHealth => 100;
            public int Mana => 0;
            public int MaxMana => 100;
            public int Level => 1;
            public Vector3 Position => Vector3.zero;
            public Vector3 Forward => Vector3.down;
            public bool IsStunned => Stunned;
            public bool IsSilenced => Silenced;
            public bool IsRooted => false;
            public bool IsDead => false;
            public bool IsPlayer => false;
            public int FactionId => 0;
            public AuraManager Auras => null;
            public CooldownManager Cooldowns => null;
            public IUnitStats Stats => null;
            public bool IsImpulseActive => false;

            public void TakeDamage(int amount, ICombatUnit attacker) { }
            public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker) { }
            public void Heal(int amount, ICombatUnit source) { }
            public bool ServerRevive(int health, int mana) => false;
            public void SetMana(int amount) { }
            public void ServerTeleportTo(Vector3 position) { }
            public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
            public void RegisterImpulseCompletion(Action onComplete) { }
            public void ServerInterruptCast() { }
            public void AddIncomingThreat(ICombatUnit source, int amount) { }
        }
    }
}
