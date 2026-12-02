using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Checks the server-side combat rules: combat state, auras on death and evade, typed dispel,
    /// kill notification, equipment requirements and resurrection.
    /// </summary>
    public sealed class CombatRulesTests
    {
        private const int DispelMaskCurse = 1 << ((int)DispelType.Curse - 1);
        private const int DispelMaskDiseaseOrPoison =
            (1 << ((int)DispelType.Disease - 1)) | (1 << ((int)DispelType.Poison - 1));

        // ---- Combat state ----------------------------------------------------

        [Test]
        public void AUnitThatNeverFoughtIsNotInCombat()
        {
            CombatStateTimer timer = default;

            Assert.That(timer.IsActive(0f), Is.False);
            Assert.That(timer.IsActive(100f), Is.False);
        }

        [Test]
        public void CombatLastsSixSecondsAfterTheLastAction()
        {
            CombatStateTimer timer = default;

            timer.Touch(10f);

            Assert.That(CombatStateTimer.CombatDurationSeconds, Is.EqualTo(6f));
            Assert.That(timer.IsActive(10f), Is.True);
            Assert.That(timer.IsActive(15.9f), Is.True);
            Assert.That(timer.IsActive(16f), Is.False);
        }

        [Test]
        public void ALaterActionExtendsCombat()
        {
            CombatStateTimer timer = default;

            timer.Touch(0f);
            timer.Touch(5f);

            Assert.That(timer.IsActive(10.9f), Is.True);
            Assert.That(timer.IsActive(11f), Is.False);
        }

        [Test]
        public void ResetEndsCombatAtOnce()
        {
            CombatStateTimer timer = default;
            timer.Touch(3f);

            timer.Reset();

            Assert.That(timer.IsActive(3f), Is.False);
        }

        [Test]
        public void ASpellThatForbidsCombatFailsWhileTheCasterIsInCombat()
        {
            SpellTemplate spell = SelfBuff(entry: 1, attributes: SpellAttributes.NotInCombat);
            FakeUnit caster = new();

            Assert.That(SpellCaster.Validate(caster, spell, caster), Is.EqualTo(CastResult.Success));

            caster.IsInCombat = true;

            Assert.That(SpellCaster.Validate(caster, spell, caster), Is.EqualTo(CastResult.OutOfCombat));
        }

        [Test]
        public void ASpellForTargetsOutOfCombatFailsOnATargetInCombat()
        {
            SpellTemplate spell = new()
            {
                Attributes = SpellAttributes.TargetNotInCombat,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
            FakeUnit caster = new() { FactionId = 1, IsInCombat = true };
            FakeUnit target = new() { FactionId = 2 };

            Assert.That(SpellCaster.Validate(caster, spell, target), Is.EqualTo(CastResult.Success));

            target.IsInCombat = true;

            Assert.That(SpellCaster.Validate(caster, spell, target), Is.EqualTo(CastResult.TargetInCombat));
        }

        [Test]
        public void TheCombatFailuresHaveTheirOwnToastTexts()
        {
            Assert.That(CastResultStrings.Get(CastResult.OutOfCombat), Is.EqualTo("You are in combat."));
            Assert.That(CastResultStrings.Get(CastResult.TargetInCombat), Is.EqualTo("Target is in combat."));
            Assert.That(CastResultStrings.Get(CastResult.NoShield), Is.EqualTo("No shield equipped."));
        }

        // ---- Auras on death and evade -----------------------------------------

        [Test]
        public void DeathKeepsOnlyPersistentPassiveAndReincarnationAuras()
        {
            FakeUnit owner = new();
            AuraManager auras = AurasOf(owner);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 1), 1);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 2, attributes: SpellAttributes.PersistsThroughDeath), 1);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 3, attributes: SpellAttributes.Passive), 1);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 4, auraType: AuraType.RepopOntopOfSelf), 1);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 5, auraType: AuraType.PeriodicDamage), 1);

            auras.ClearAll();

            Assert.That(auras.Count, Is.EqualTo(3));
            Assert.That(auras.HasAura(1), Is.False);
            Assert.That(auras.HasAura(2), Is.True);
            Assert.That(auras.HasAura(3), Is.True);
            Assert.That(auras.HasAura(4), Is.True);
            Assert.That(auras.HasAura(5), Is.False);
        }

        [Test]
        public void AnEvadeResetRemovesEveryAura()
        {
            FakeUnit owner = new();
            AuraManager auras = AurasOf(owner);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 1), 1);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 2, attributes: SpellAttributes.PersistsThroughDeath), 1);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 4, auraType: AuraType.RepopOntopOfSelf), 1);

            auras.ClearAll(includePersistent: true);

            Assert.That(auras.Count, Is.Zero);
        }

        [Test]
        public void ClearingAurasReportsTheChangeOnceForReplication()
        {
            FakeUnit owner = new();
            AuraManager auras = AurasOf(owner);
            auras.ApplyAuraFromSpell(owner, SelfBuff(entry: 1), 1);
            int changes = 0;
            auras.OnChanged += () => changes++;

            auras.ClearAll();
            auras.ClearAll();

            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void ALethalDamageTickStopsTheRemainingTicksOfThatUpdate()
        {
            FakeUnit owner = new() { Health = 5 };
            owner.DamageKills = true;
            AuraManager auras = AurasOf(owner);
            SpellTemplate dot = SelfBuff(entry: 7, auraType: AuraType.PeriodicDamage);
            dot.Effect1Data2 = 10;
            dot.Interval = 1000;
            auras.ApplyAuraFromSpell(owner, dot, 1);

            auras.Update(5000);

            Assert.That(owner.DamageEvents, Is.EqualTo(1));
        }

        // ---- Typed dispel -----------------------------------------------------

        [Test]
        public void DispelRemovesOnlyAurasOfTheNamedTypes()
        {
            FakeUnit target = new();
            AuraManager auras = AurasOf(target);
            auras.ApplyAuraFromSpell(null, Debuff(entry: 1, DispelType.Magic), 1);
            auras.ApplyAuraFromSpell(null, Debuff(entry: 2, DispelType.Curse), 1);
            auras.ApplyAuraFromSpell(null, Debuff(entry: 3, DispelType.Poison), 1);
            auras.ApplyAuraFromSpell(null, Debuff(entry: 4, DispelType.None), 1);

            CastDispel(target, DispelMaskDiseaseOrPoison, count: 5);

            Assert.That(auras.HasAura(3), Is.False);
            Assert.That(auras.Count, Is.EqualTo(3));

            CastDispel(target, DispelMaskCurse, count: 5);

            Assert.That(auras.HasAura(2), Is.False);
            Assert.That(auras.HasAura(1), Is.True);
            Assert.That(auras.HasAura(4), Is.True);
        }

        [Test]
        public void DispelRemovesAtMostTheCountOfTheEffect()
        {
            FakeUnit target = new();
            AuraManager auras = AurasOf(target);
            auras.ApplyAuraFromSpell(null, Debuff(entry: 1, DispelType.Poison), 1);
            auras.ApplyAuraFromSpell(null, Debuff(entry: 2, DispelType.Disease), 1);

            CastDispel(target, DispelMaskDiseaseOrPoison, count: 1);

            Assert.That(auras.Count, Is.EqualTo(1));
        }

        [Test]
        public void DispelOnAnAllyLeavesItsBuffsAlone()
        {
            FakeUnit target = new();
            AuraManager auras = AurasOf(target);
            SpellTemplate buff = SelfBuff(entry: 1);
            buff.Dispel = DispelType.Poison;
            auras.ApplyAuraFromSpell(null, buff, 1);

            CastDispel(target, DispelMaskDiseaseOrPoison, count: 5);

            Assert.That(auras.HasAura(1), Is.True);
        }

        // ---- Kill notification ------------------------------------------------

        [Test]
        public void AKillReachesSubscribersWithKillerAndParticipants()
        {
            FakeUnit killer = new() { IsPlayer = true };
            List<ICombatUnit> participants = new() { killer };
            NpcKill received = default;
            int calls = 0;
            void OnKilled(NpcKill kill)
            {
                received = kill;
                calls++;
            }

            NpcKillNotifier.Killed += OnKilled;
            try
            {
                Assert.That(NpcKillNotifier.HasSubscribers, Is.True);
                NpcKillNotifier.Raise(new NpcKill(null, killer, participants));
            }
            finally
            {
                NpcKillNotifier.Killed -= OnKilled;
            }
            NpcKillNotifier.Raise(new NpcKill(null, null, participants));

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(received.Killer, Is.SameAs(killer));
            Assert.That(received.Participants, Is.SameAs(participants));
        }

        [Test]
        public void ParticipantsListEachPlayerOnceAndNoNpcs()
        {
            FakeUnit player = new() { IsPlayer = true };
            FakeUnit otherPlayer = new() { IsPlayer = true };
            FakeUnit npc = new();
            List<ICombatUnit> participants = new();

            NpcKillNotifier.AddPlayerParticipant(participants, player);
            NpcKillNotifier.AddPlayerParticipant(participants, npc);
            NpcKillNotifier.AddPlayerParticipant(participants, otherPlayer);
            NpcKillNotifier.AddPlayerParticipant(participants, player);
            NpcKillNotifier.AddPlayerParticipant(participants, null);

            Assert.That(participants, Is.EqualTo(new ICombatUnit[] { player, otherPlayer }));
        }

        // ---- Equipment requirements -------------------------------------------

        [TestCase(10L)]
        [TestCase(12L)]
        public void AnNpcAlwaysMeetsWeaponRequirements(long requiredEquipment)
        {
            SpellTemplate spell = AttackSpell(requiredEquipment);
            FakeUnit npc = new() { FactionId = 1, Stats = new FakeStats() };
            FakeUnit target = new() { FactionId = 2 };

            Assert.That(SpellCaster.Validate(npc, spell, target), Is.EqualTo(CastResult.Success));
        }

        [TestCase(10L, CastResult.NoMeleeWeapon)]
        [TestCase(12L, CastResult.NoRangedWeapon)]
        public void APlayerNeedsTheMatchingWeapon(long requiredEquipment, CastResult failure)
        {
            SpellTemplate spell = AttackSpell(requiredEquipment);
            FakeStats stats = new();
            FakeUnit player = new() { FactionId = 1, IsPlayer = true, Stats = stats };
            FakeUnit target = new() { FactionId = 2 };

            Assert.That(SpellCaster.Validate(player, spell, target), Is.EqualTo(failure));

            stats.BaseWeaponDamage = 5;
            stats.BaseRangedWeaponDamage = 5;

            Assert.That(SpellCaster.Validate(player, spell, target), Is.EqualTo(CastResult.Success));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AShieldSpellNeedsAShield(bool isPlayer)
        {
            SpellTemplate spell = SelfBuff(entry: 19);
            spell.RequiredEquipment = 11L;
            FakeStats stats = new();
            FakeUnit caster = new() { IsPlayer = isPlayer, Stats = stats };

            Assert.That(SpellCaster.Validate(caster, spell, caster), Is.EqualTo(CastResult.NoShield));

            stats.HasShield = true;

            Assert.That(SpellCaster.Validate(caster, spell, caster), Is.EqualTo(CastResult.Success));
        }

        // ---- Resurrect --------------------------------------------------------

        [Test]
        public void ResurrectAcceptsOnlyADeadPlayer()
        {
            SpellTemplate spell = ResurrectSpell(healthPct: 40, manaPct: 20);
            FakeUnit caster = new() { IsPlayer = true };
            FakeUnit deadPlayer = new() { IsPlayer = true, Health = 0 };
            FakeUnit livingPlayer = new() { IsPlayer = true };
            FakeUnit deadNpc = new() { Health = 0 };

            Assert.That(SpellCaster.Validate(caster, spell, deadPlayer), Is.EqualTo(CastResult.Success));
            Assert.That(SpellCaster.Validate(caster, spell, livingPlayer), Is.EqualTo(CastResult.InvalidTarget));
            Assert.That(SpellCaster.Validate(caster, spell, deadNpc), Is.EqualTo(CastResult.InvalidTarget));
            Assert.That(SpellCaster.Validate(caster, spell, caster), Is.EqualTo(CastResult.InvalidTarget));
        }

        [Test]
        public void ResurrectRevivesTheDeadTargetWithTheHealthAndManaOfTheEffect()
        {
            SpellTemplate spell = ResurrectSpell(healthPct: 40, manaPct: 20);
            FakeUnit caster = new() { IsPlayer = true };
            FakeUnit deadPlayer = new() { IsPlayer = true, Health = 0, MaxHealth = 200, MaxMana = 50 };

            SpellExecutionResult result = SpellExecutor.Execute(caster, spell, deadPlayer);

            Assert.That(result.Result, Is.EqualTo(CastResult.Success));
            Assert.That(deadPlayer.Health, Is.EqualTo(80));
            Assert.That(deadPlayer.Mana, Is.EqualTo(10));
        }

        [Test]
        public void AnOrdinarySpellStillSkipsADeadTarget()
        {
            SpellTemplate spell = new()
            {
                Effect1 = SpellEffect.HealPct,
                Effect1TargetType = SpellTargetType.UnitFriendly,
                Effect1Data1 = 50,
            };
            FakeUnit caster = new();
            FakeUnit dead = new() { Health = 0 };

            SpellExecutor.ApplyAllEffectsAtImpact(caster, spell, dead, CastDestination.None);

            Assert.That(dead.Health, Is.Zero);
        }

        // ---- Helpers ----------------------------------------------------------

        private static AuraManager AurasOf(FakeUnit owner)
        {
            AuraManager auras = new();
            auras.SetOwner(owner);
            owner.Auras = auras;
            return auras;
        }

        private static SpellTemplate SelfBuff(
            int entry,
            SpellAttributes attributes = SpellAttributes.None,
            AuraType auraType = AuraType.ModifyStat)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Attributes = attributes,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)auraType,
                Effect1Positive = 1,
            };
        }

        private static SpellTemplate Debuff(int entry, DispelType dispel)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Dispel = dispel,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.ModifyStat,
            };
        }

        private static SpellTemplate AttackSpell(long requiredEquipment)
        {
            return new SpellTemplate
            {
                RequiredEquipment = requiredEquipment,
                Effect1 = SpellEffect.RangedAtk,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
        }

        private static SpellTemplate ResurrectSpell(int healthPct, int manaPct)
        {
            return new SpellTemplate
            {
                Effect1 = SpellEffect.Resurrect,
                Effect1TargetType = SpellTargetType.UnitFriendly,
                Effect1Data1 = healthPct,
                Effect1Data2 = manaPct,
            };
        }

        /// <summary>Casts a friendly dispel with the given type mask and count on <paramref name="target"/>.</summary>
        private static void CastDispel(FakeUnit target, int dispelMask, int count)
        {
            SpellTemplate dispel = new()
            {
                Effect1 = SpellEffect.Dispel,
                Effect1TargetType = SpellTargetType.UnitFriendly,
                Effect1Data1 = dispelMask,
                Effect1Data2 = count,
            };
            FakeUnit caster = new() { FactionId = target.FactionId };

            SpellExecutor.ApplyAllEffectsAtImpact(caster, dispel, target, CastDestination.None);
        }

        /// <summary>Weapon and shield state of a unit; everything else keeps the interface defaults.</summary>
        private sealed class FakeStats : IUnitStats
        {
            public int CurrentHp => 100;
            public int MaxHp => 100;
            public int Strength => 0;
            public int Armor => 0;
            public int Level => 1;
            public float HitRadius => 0.2f;
            public int BaseWeaponDamage { get; set; }
            public int BaseRangedWeaponDamage { get; set; }
            public bool HasShield { get; set; }
        }

        /// <summary>Combat unit whose state the test sets directly; damage and revive are recorded.</summary>
        private sealed class FakeUnit : ICombatUnit
        {
            public ulong Guid => 0UL;
            public int Health { get; set; } = 100;
            public int MaxHealth { get; set; } = 100;
            public int Mana { get; set; }
            public int MaxMana { get; set; } = 100;
            public int Level => 1;
            public Vector3 Position { get; set; }
            public Vector3 Forward => Vector3.down;
            public bool IsStunned => false;
            public bool IsSilenced => false;
            public bool IsRooted => false;
            public bool IsDead => Health <= 0;
            public bool IsInCombat { get; set; }
            public bool IsPlayer { get; set; }
            public int FactionId { get; set; }
            public AuraManager Auras { get; set; }
            public CooldownManager Cooldowns => null;
            public IUnitStats Stats { get; set; }
            public bool IsImpulseActive => false;

            /// <summary>When set, the first damage event kills the unit.</summary>
            public bool DamageKills { get; set; }

            /// <summary>Number of damage events received.</summary>
            public int DamageEvents { get; private set; }

            public void TakeDamage(int amount, ICombatUnit attacker) => RecordDamage();
            public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker) => RecordDamage();
            public void Heal(int amount, ICombatUnit source) => Health = Mathf.Min(MaxHealth, Health + amount);

            public bool ServerRevive(int health, int mana)
            {
                if (!IsDead) { return false; }
                Health = health;
                Mana = mana;
                return true;
            }

            public void SetMana(int amount) => Mana = amount;
            public void ServerTeleportTo(Vector3 position) => Position = position;
            public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
            public void RegisterImpulseCompletion(Action onComplete) { }
            public void ServerInterruptCast() { }
            public void AddIncomingThreat(ICombatUnit source, int amount) { }

            private void RecordDamage()
            {
                DamageEvents++;
                if (DamageKills) { Health = 0; }
            }
        }
    }
}
