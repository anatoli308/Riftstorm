using NUnit.Framework;
using Riftstorm.Game.Spells;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Checks that one cast applies every aura effect slot of a spell as a single aura, and that
    /// a mechanic immunity removes the effects it covers.
    /// </summary>
    public sealed class AuraEffectSlotTests
    {
        private const int DivineProtectionEntry = 8;
        private const int VanishEntry = 52;
        private const int AllSchoolsMask = 127;
        private const int LossOfControlMask = 13823;
        // Confused, Fear, Root, Sleep, Snare, Stun, Incapacitated, Polymorph.
        private const int WingsOfFreedomMask = 1517;

        // ---- Every effect slot is applied -------------------------------------

        [Test]
        public void OneCastAppliesEveryAuraEffectOfTheSpell()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();

            Cast(caster, DivineProtection(), caster);

            AuraManager auras = caster.Auras;
            Assert.That(auras.HasSchoolImmunity(SpellSchool.Fire), Is.True, "slot 1: school immunity");
            Assert.That(auras.GetAuraModifierTotal(AuraType.ModifyDamageDealtPct), Is.EqualTo(-75), "slot 2: damage dealt");
            Assert.That(auras.HasMechanicImmunity(Mechanic.Stun), Is.True, "slot 3: mechanic immunity");
        }

        [Test]
        public void ASpellWithSeveralAuraEffectsIsOneAura()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();

            Cast(caster, DivineProtection(), caster);

            Assert.That(caster.Auras.Count, Is.EqualTo(1));
            Assert.That(caster.Auras.GetAura(DivineProtectionEntry).Effects.Count, Is.EqualTo(3));
            Assert.That(caster.Auras.GetAura(DivineProtectionEntry).EffectSlotMask, Is.EqualTo(0b111));
        }

        [Test]
        public void RecastingRefreshesTheAuraWithoutDuplicatingItsEffects()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();
            SpellTemplate spell = DivineProtection();
            Cast(caster, spell, caster);
            caster.Auras.Update(3000);

            Cast(caster, spell, caster);

            Aura aura = caster.Auras.GetAura(DivineProtectionEntry);
            Assert.That(caster.Auras.Count, Is.EqualTo(1));
            Assert.That(aura.Effects.Count, Is.EqualTo(3));
            Assert.That(aura.ElapsedMs, Is.EqualTo(0));
            Assert.That(aura.Stacks, Is.EqualTo(1));
            Assert.That(caster.Auras.GetAuraModifierTotal(AuraType.ModifyDamageDealtPct), Is.EqualTo(-75));
        }

        [Test]
        public void AStackingSpellGainsOneStackPerCastNotPerEffect()
        {
            MechanicsTestUnit caster = new() { FactionId = 1 };
            MechanicsTestUnit target = MechanicsTestUnit.WithAuras();
            target.FactionId = 2;
            SpellTemplate spell = StackingDebuff();

            Cast(caster, spell, target);
            Cast(caster, spell, target);

            Aura aura = target.Auras.GetAura(spell.Entry);
            Assert.That(aura.Stacks, Is.EqualTo(2));
            Assert.That(target.Auras.GetAuraModifierTotal(AuraType.ModifyDamageDealtPct), Is.EqualTo(-10));
            Assert.That(target.Auras.GetAuraModifierTotal(AuraType.ModifyHealingRecvPct), Is.EqualTo(-20));
        }

        [Test]
        public void RemovingTheAuraRemovesAllItsEffects()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();
            Cast(caster, DivineProtection(), caster);

            caster.Auras.RemoveAura(DivineProtectionEntry);

            Assert.That(caster.Auras.Count, Is.EqualTo(0));
            Assert.That(caster.Auras.HasSchoolImmunity(SpellSchool.Fire), Is.False);
            Assert.That(caster.Auras.GetAuraModifierTotal(AuraType.ModifyDamageDealtPct), Is.EqualTo(0));
            Assert.That(caster.Auras.HasMechanicImmunity(Mechanic.Stun), Is.False);
        }

        [Test]
        public void ExpiryRemovesAllEffectsTogether()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();
            Cast(caster, DivineProtection(), caster);

            caster.Auras.Update(4000);

            Assert.That(caster.Auras.Count, Is.EqualTo(0));
            Assert.That(caster.Auras.HasMechanicImmunity(Mechanic.Stun), Is.False);
        }

        [Test]
        public void AnAuraCarriesOnlyTheSlotsAimedAtItsHolder()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();
            caster.FactionId = 1;
            MechanicsTestUnit target = MechanicsTestUnit.WithAuras();
            target.FactionId = 2;
            SpellTemplate spell = new()
            {
                Entry = 700,
                Duration = 5000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.InflictMechanic,
                Effect1Data2 = (long)Mechanic.Root,
                Effect2 = SpellEffect.ApplyAura,
                Effect2TargetType = SpellTargetType.UnitCaster,
                Effect2Data1 = (long)AuraType.ModifyDamageDealtPct,
                Effect2Data3 = 20,
                Effect2Positive = 1,
            };

            Cast(caster, spell, target);

            Assert.That(target.Auras.GetAura(700).EffectSlotMask, Is.EqualTo(0b01));
            Assert.That(target.Auras.GetAuraModifierTotal(AuraType.ModifyDamageDealtPct), Is.EqualTo(0));
            Assert.That(caster.Auras.GetAura(700).EffectSlotMask, Is.EqualTo(0b10));
            Assert.That(caster.Auras.IsRooted, Is.False);
            Assert.That(caster.Auras.GetAura(700).IsPositive, Is.True);
            Assert.That(target.Auras.GetAura(700).IsPositive, Is.False);
        }

        [Test]
        public void TheAuraBreaksAsAWholeWhenOneEffectIsInterrupted()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();
            Cast(caster, Vanish(), caster);

            caster.Auras.RemoveInterruptedBy(AuraInterruptCause.DamageDealt);

            Assert.That(caster.Auras.Count, Is.EqualTo(0));
            Assert.That(caster.Auras.MoveSpeedMultiplier, Is.EqualTo(1f));
        }

        // ---- Immunity removes active effects --------------------------------------

        [Test]
        public void ACleansingImmunityRemovesTheActiveMechanicsItCovers()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 2, Mechanic.Stun), 1);
            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 3, Mechanic.Root), 1);
            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 4, Mechanic.Silence), 1);
            unit.Auras.ApplyAuraFromSpell(null, Dot(entry: 5), 1);

            Cast(unit, MechanicImmunity(WingsOfFreedomMask, cleanses: true), unit);

            Assert.That(unit.Auras.HasAura(2), Is.False, "stun is covered");
            Assert.That(unit.Auras.HasAura(3), Is.False, "root is covered");
            Assert.That(unit.Auras.HasAura(4), Is.True, "silence is not in the mask");
            Assert.That(unit.Auras.HasAura(5), Is.True, "a damage aura inflicts no mechanic");
            Assert.That(unit.Auras.IsStunned, Is.False);
            Assert.That(unit.Auras.IsRooted, Is.False);
        }

        [Test]
        public void AnImmunityThatOnlyGrantsKeepsActiveAuras()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 2, Mechanic.Stun), 1);

            Cast(unit, MechanicImmunity(MechanicMasks.Stun, cleanses: false), unit);

            Assert.That(unit.Auras.IsStunned, Is.True);
            Assert.That(unit.Auras.HasMechanicImmunity(Mechanic.Stun), Is.True);
        }

        [Test]
        public void ACleansingImmunityInALaterEffectSlotCleansesToo()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.Auras.ApplyAuraFromSpell(null, MechanicsTestSpells.MechanicDebuff(entry: 2, Mechanic.Stun), 1);

            Cast(unit, DivineProtection(), unit);

            Assert.That(unit.Auras.IsStunned, Is.False);
            Assert.That(unit.Auras.Count, Is.EqualTo(1));
        }

        [Test]
        public void ACleansedDebuffLosesAllItsEffects()
        {
            MechanicsTestUnit caster = new() { FactionId = 1 };
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            unit.FactionId = 2;
            Cast(caster, FearWithSlow(), unit);
            Assert.That(unit.Auras.MoveSpeedMultiplier, Is.EqualTo(0.7f).Within(0.0001f));

            Cast(unit, MechanicImmunity(WingsOfFreedomMask, cleanses: true), unit);

            Assert.That(unit.Auras.IsFeared, Is.False);
            Assert.That(unit.Auras.MoveSpeedMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void ACleansingImmunityKeepsTheHoldersOwnBuffs()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            Cast(unit, Vanish(), unit);

            Cast(unit, DivineProtection(), unit);

            Assert.That(LossOfControlMask & MechanicMasks.Stealth, Is.Not.Zero);
            Assert.That(unit.Auras.IsStealthed, Is.True);
        }

        [Test]
        public void RefreshingAnImmunityCleansesNothingNew()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            SpellTemplate immunity = MechanicImmunity(MechanicMasks.Stun, cleanses: true);
            Cast(unit, immunity, unit);
            int changes = 0;
            unit.Auras.OnChanged += () => changes++;

            Cast(unit, immunity, unit);

            Assert.That(changes, Is.EqualTo(0), "nothing elapsed, nothing to refresh");
            Assert.That(unit.Auras.Count, Is.EqualTo(1));
        }

        // ---- Values that live in data2 -------------------------------------------

        [Test]
        public void VanishStealthsAndSlowsItsCaster()
        {
            MechanicsTestUnit caster = MechanicsTestUnit.WithAuras();

            Cast(caster, Vanish(), caster);

            Assert.That(caster.Auras.IsStealthed, Is.True);
            Assert.That(caster.Auras.MoveSpeedMultiplier, Is.EqualTo(0.7f).Within(0.0001f));
        }

        [TestCase(AuraType.ModifyMoveSpeedPct)]
        [TestCase(AuraType.ModifyMeleeSpeedPct)]
        [TestCase(AuraType.ModifyRangedSpeedPct)]
        [TestCase(AuraType.ModifyHealingRecvPct)]
        public void PercentAurasWithoutAMiscFieldReadTheirValueFromData2(AuraType auraType)
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            SpellTemplate spell = new()
            {
                Entry = 701,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)auraType,
                Effect1Data2 = -30,
            };

            unit.Auras.ApplyAuraFromSpell(unit, spell, 1);

            Assert.That(unit.Auras.GetAuraModifierTotal(auraType), Is.EqualTo(-30));
        }

        [Test]
        public void AModifierWithAMiscFieldStillReadsItsValueFromData3()
        {
            MechanicsTestUnit unit = MechanicsTestUnit.WithAuras();
            SpellTemplate spell = new()
            {
                Entry = 702,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyDamageDealtPct,
                Effect1Data2 = 31,
                Effect1Data3 = 5,
            };

            unit.Auras.ApplyAuraFromSpell(unit, spell, 1);

            Assert.That(unit.Auras.GetAuraModifierTotal(AuraType.ModifyDamageDealtPct), Is.EqualTo(5));
        }

        // ---- Spell shapes from spells/_templates.json ----------------------------

        /// <summary>Divine Protection (8): school immunity, -75 % damage dealt, mechanic immunity.</summary>
        private static SpellTemplate DivineProtection()
        {
            return new SpellTemplate
            {
                Entry = DivineProtectionEntry,
                Duration = 4000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.SchoolImmunity,
                Effect1Data2 = AllSchoolsMask,
                Effect1Data3 = 1,
                Effect1Positive = 1,
                Effect2 = SpellEffect.ApplyAura,
                Effect2TargetType = SpellTargetType.UnitCaster,
                Effect2Data1 = (long)AuraType.ModifyDamageDealtPct,
                Effect2Data2 = 31,
                Effect2Data3 = -75,
                Effect3 = SpellEffect.ApplyAura,
                Effect3TargetType = SpellTargetType.UnitCaster,
                Effect3Data1 = (long)AuraType.MechanicImmunity,
                Effect3Data2 = LossOfControlMask,
                Effect3Data3 = 1,
                Effect3Positive = 1,
            };
        }

        /// <summary>Vanish (52): stealth, model change, -30 % movement speed.</summary>
        private static SpellTemplate Vanish()
        {
            return new SpellTemplate
            {
                Entry = VanishEntry,
                Duration = 20000,
                AuraInterruptFlags = 48,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.InflictMechanic,
                Effect1Data2 = (long)Mechanic.Stealth,
                Effect1Positive = 1,
                Effect2 = SpellEffect.ApplyAura,
                Effect2TargetType = SpellTargetType.UnitCaster,
                Effect2Data1 = (long)AuraType.Model,
                Effect2Data2 = 47,
                Effect2Positive = 1,
                Effect3 = SpellEffect.ApplyAura,
                Effect3TargetType = SpellTargetType.UnitCaster,
                Effect3Data1 = (long)AuraType.ModifyMoveSpeedPct,
                Effect3Data2 = -30,
                Effect3Positive = 1,
            };
        }

        /// <summary>Satanic Madness (75): fear plus -30 % movement speed on a hostile target.</summary>
        private static SpellTemplate FearWithSlow()
        {
            return new SpellTemplate
            {
                Entry = 75,
                Duration = 3000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.InflictMechanic,
                Effect1Data2 = (long)Mechanic.Fear,
                Effect2 = SpellEffect.ApplyAura,
                Effect2TargetType = SpellTargetType.UnitHostile,
                Effect2Data1 = (long)AuraType.ModifyMoveSpeedPct,
                Effect2Data2 = -30,
            };
        }

        /// <summary>Self-cast mechanic immunity; <paramref name="cleanses"/> sets data3 as Wings of Freedom (1) does.</summary>
        private static SpellTemplate MechanicImmunity(int mechanicMask, bool cleanses)
        {
            return new SpellTemplate
            {
                Entry = 1,
                Duration = 5000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.MechanicImmunity,
                Effect1Data2 = mechanicMask,
                Effect1Data3 = cleanses ? 1 : 0,
                Effect1Positive = 1,
            };
        }

        private static SpellTemplate Dot(int entry)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Duration = 10000,
                Interval = 2000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.PeriodicDamage,
                Effect1Data2 = 3,
            };
        }

        private static SpellTemplate StackingDebuff()
        {
            return new SpellTemplate
            {
                Entry = 703,
                Duration = 10000,
                StackAmount = 5,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.ModifyDamageDealtPct,
                Effect1Data3 = -5,
                Effect2 = SpellEffect.ApplyAura,
                Effect2TargetType = SpellTargetType.UnitHostile,
                Effect2Data1 = (long)AuraType.ModifyHealingRecvPct,
                Effect2Data2 = -10,
            };
        }

        /// <summary>Applies the effects of <paramref name="spell"/> the way a finished cast does.</summary>
        private static void Cast(MechanicsTestUnit caster, SpellTemplate spell, MechanicsTestUnit target)
        {
            SpellExecutor.ApplyAllEffectsAtImpact(caster, spell, target, CastDestination.None);
        }
    }
}
