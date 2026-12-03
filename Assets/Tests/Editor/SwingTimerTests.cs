using System;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Checks the auto-attack cadence: swing interval computation, independence of swing timer
    /// and global cooldown, the data-driven movement rule for casts and the owner prediction.
    /// </summary>
    public sealed class SwingTimerTests
    {
        private const int MovementBit = 8;
        private const int DamageBit = 32;
        private const int TimerToleranceMs = 200;

        // ---- Swing interval (pure) ------------------------------------------------

        [Test]
        public void TheWeaponIntervalIsUsedUnchangedWithoutStatsAndAuras()
        {
            Assert.That(SwingTimerRules.ComputeIntervalMs(550, 0, 0, 0), Is.EqualTo(550));
        }

        [Test]
        public void TheBaseIntervalComesFromTheWeaponsAttackCooldown()
        {
            WeaponDefinition greatsword = new() { AttackCooldown = 1.4f };

            Assert.That(SwingTimerRules.BaseIntervalMs(greatsword), Is.EqualTo(1400));
        }

        [Test]
        public void WithoutAWeaponTheIntervalIsTwoSeconds()
        {
            WeaponDefinition broken = new() { AttackCooldown = 0f };

            Assert.That(SwingTimerRules.FallbackIntervalMs, Is.EqualTo(2000));
            Assert.That(SwingTimerRules.BaseIntervalMs(null), Is.EqualTo(2000));
            Assert.That(SwingTimerRules.BaseIntervalMs(broken), Is.EqualTo(2000));
        }

        [Test]
        public void TheCooldownStatIsAddedInMilliseconds()
        {
            Assert.That(SwingTimerRules.ComputeIntervalMs(1000, -200, 0, 0), Is.EqualTo(800));
            Assert.That(SwingTimerRules.ComputeIntervalMs(1000, 300, 0, 0), Is.EqualTo(1300));
        }

        [Test]
        public void ACooldownPercentAuraScalesTheInterval()
        {
            // Arrow Flurry: ModifyStatPct -50 on RangedCooldown.
            Assert.That(SwingTimerRules.ComputeIntervalMs(1200, 0, -50, 0), Is.EqualTo(600));
        }

        [Test]
        public void AnAttackSpeedAuraDividesTheInterval()
        {
            // Wisdom of Lazarus: -30 % melee speed.
            Assert.That(SwingTimerRules.ComputeIntervalMs(1000, 0, 0, -30), Is.EqualTo(1429));
            Assert.That(SwingTimerRules.ComputeIntervalMs(1600, 0, 0, 100), Is.EqualTo(800));
        }

        [Test]
        public void StatPercentAndSpeedCombine()
        {
            // (2000 + 400) * 0.75 / 1.25
            Assert.That(SwingTimerRules.ComputeIntervalMs(2000, 400, -25, 25), Is.EqualTo(1440));
        }

        [Test]
        public void TheIntervalNeverDropsBelowHalfASecond()
        {
            Assert.That(SwingTimerRules.MinIntervalMs, Is.EqualTo(500));
            Assert.That(SwingTimerRules.ComputeIntervalMs(550, 0, -90, 0), Is.EqualTo(500));
            Assert.That(SwingTimerRules.ComputeIntervalMs(600, -5000, 0, 0), Is.EqualTo(500));
            Assert.That(SwingTimerRules.ComputeIntervalMs(600, 0, 0, 400), Is.EqualTo(500));
        }

        [Test]
        public void ASpeedLossOfTheWholeSpeedIsBounded()
        {
            Assert.That(SwingTimerRules.ComputeIntervalMs(1000, 0, 0, -100), Is.EqualTo(10000));
            Assert.That(SwingTimerRules.ComputeIntervalMs(1000, 0, 0, -500), Is.EqualTo(10000));
        }

        [Test]
        public void AnUnequippedWeaponShowsItsOwnIntervalWithTheLowerBound()
        {
            WeaponDefinition mace = new() { AttackCooldown = 1.0f };
            WeaponDefinition tooFast = new() { AttackCooldown = 0.3f };

            Assert.That(SwingTimerRules.WeaponIntervalSeconds(mace), Is.EqualTo(1.0f).Within(0.0001f));
            Assert.That(SwingTimerRules.WeaponIntervalSeconds(tooFast), Is.EqualTo(0.5f).Within(0.0001f));
        }

        // ---- Swing timer and global cooldown ---------------------------------------

        [Test]
        public void TheSwingTimerAndTheGlobalCooldownRunSeparately()
        {
            CooldownManager cooldowns = new();

            cooldowns.StartSwingTimer(1000);

            Assert.That(cooldowns.IsOnSwingTimer(), Is.True);
            Assert.That(cooldowns.IsOnGcd(), Is.False);
            Assert.That(cooldowns.SwingTimerDurationMs, Is.EqualTo(1000));
            Assert.That(cooldowns.GetRemainingSwingTimer(), Is.InRange(1000 - TimerToleranceMs, 1000));

            cooldowns.ClearAll();
            cooldowns.StartGcd();

            Assert.That(cooldowns.IsOnSwingTimer(), Is.False);
            Assert.That(cooldowns.IsOnGcd(), Is.True);
        }

        [Test]
        public void ASwingTimerWithoutDurationFreesTheNextAttack()
        {
            CooldownManager cooldowns = new();
            cooldowns.StartSwingTimer(1000);

            cooldowns.StartSwingTimer(0);

            Assert.That(cooldowns.IsOnSwingTimer(), Is.False);
            Assert.That(cooldowns.GetRemainingSwingTimer(), Is.EqualTo(0));
        }

        [Test]
        public void AnAutoAttackStartsTheSwingTimerAndNotTheGlobalCooldown()
        {
            PlayerUnit player = new() { MeleeIntervalMs = 700 };
            PlayerUnit target = new() { FactionId = 2 };

            SpellExecutionResult result = SpellExecutor.Execute(player, MeleeSwing(), target);

            Assert.That(result.Result, Is.EqualTo(CastResult.Success));
            Assert.That(player.Cooldowns.IsOnGcd(), Is.False);
            Assert.That(player.Cooldowns.GetRemainingSwingTimer(), Is.InRange(700 - TimerToleranceMs, 700));
            Assert.That(target.DamageEvents, Is.EqualTo(1));
        }

        [Test]
        public void AnAbilityStartsTheGlobalCooldownAndNotTheSwingTimer()
        {
            PlayerUnit player = new();

            SpellExecutionResult result = SpellExecutor.Execute(player, SelfAbility(), player);

            Assert.That(result.Result, Is.EqualTo(CastResult.Success));
            Assert.That(player.Cooldowns.IsOnGcd(), Is.True);
            Assert.That(player.Cooldowns.IsOnSwingTimer(), Is.False);
        }

        [Test]
        public void AnAutoAttackIsNotBlockedByTheGlobalCooldown()
        {
            PlayerUnit player = new();
            PlayerUnit target = new() { FactionId = 2 };
            player.Cooldowns.StartGcd();

            Assert.That(SpellCaster.Validate(player, MeleeSwing(), target), Is.EqualTo(CastResult.Success));
            Assert.That(SpellCaster.Validate(player, SelfAbility(), player), Is.EqualTo(CastResult.OnGlobalCooldown));
        }

        [Test]
        public void AnAbilityIsNotBlockedByTheSwingTimer()
        {
            PlayerUnit player = new();
            PlayerUnit target = new() { FactionId = 2 };
            player.Cooldowns.StartSwingTimer(1000);

            Assert.That(SpellCaster.Validate(player, SelfAbility(), player), Is.EqualTo(CastResult.Success));
            Assert.That(SpellCaster.Validate(player, MeleeSwing(), target), Is.EqualTo(CastResult.OnCooldown));
        }

        [Test]
        public void MeleeAndRangedAutoAttacksShareTheSwingTimer()
        {
            PlayerUnit player = new() { MeleeIntervalMs = 700 };
            PlayerUnit target = new() { FactionId = 2 };

            SpellExecutor.Execute(player, MeleeSwing(), target);

            Assert.That(SpellCaster.Validate(player, RangedAttack(), target), Is.EqualTo(CastResult.OnCooldown));
        }

        [Test]
        public void TheIntervalFollowsTheKindOfAutoAttack()
        {
            PlayerUnit player = new() { MeleeIntervalMs = 700, RangedIntervalMs = 1200 };

            Assert.That(AutoAttackCadence.IsRanged(MeleeSwing()), Is.False);
            Assert.That(AutoAttackCadence.IsRanged(RangedAttack()), Is.True);
            Assert.That(AutoAttackCadence.IntervalMs(player, MeleeSwing()), Is.EqualTo(700));
            Assert.That(AutoAttackCadence.IntervalMs(player, RangedAttack()), Is.EqualTo(1200));
        }

        [Test]
        public void TheCastTimeCountsTowardsTheInterval()
        {
            PlayerUnit player = new() { MeleeIntervalMs = 700, RangedIntervalMs = 900 };
            PlayerUnit slowDraw = new() { RangedIntervalMs = 200 };

            Assert.That(AutoAttackCadence.SwingTimerMs(player, MeleeSwing()), Is.EqualTo(700));
            Assert.That(AutoAttackCadence.SwingTimerMs(player, RangedAttack()), Is.EqualTo(600));
            Assert.That(AutoAttackCadence.SwingTimerMs(slowDraw, RangedAttack()), Is.EqualTo(0));
        }

        // ---- Movement during a cast -------------------------------------------------

        [Test]
        public void MovementCancelsOnlyCastsThatCarryTheMovementBit()
        {
            SpellTemplate fireball = new() { CastTime = 2000, CastInterruptFlags = MovementBit | DamageBit };

            Assert.That(CastInterruptRules.InterruptedByMovement(fireball), Is.True);
            Assert.That(CastInterruptRules.HoldsCasterInPlace(fireball), Is.False);
            Assert.That(CastInterruptRules.InterruptedByMovement(RangedAttack()), Is.False);
        }

        [Test]
        public void ACastWithoutTheMovementBitHoldsItsCaster()
        {
            Assert.That(CastInterruptRules.HoldsCasterInPlace(RangedAttack()), Is.True);
        }

        [Test]
        public void AnInstantSpellNeverHoldsItsCaster()
        {
            Assert.That(CastInterruptRules.HoldsCasterInPlace(MeleeSwing()), Is.False);
        }

        [Test]
        public void ASpellCastableWhileMovingIsNotCancelledByMovement()
        {
            SpellTemplate spell = new()
            {
                CastTime = 1500,
                CastInterruptFlags = MovementBit,
                Attributes = SpellAttributes.CanMoveWhileCasting,
            };

            Assert.That(CastInterruptRules.InterruptedByMovement(spell), Is.False);
        }

        [Test]
        public void ASpellCastableWhileMovingDoesNotHoldItsCaster()
        {
            SpellTemplate withBit = new()
            {
                CastTime = 1500,
                CastInterruptFlags = MovementBit,
                Attributes = SpellAttributes.CanMoveWhileCasting,
            };
            SpellTemplate withoutBit = new() { CastTime = 1500, Attributes = SpellAttributes.CanMoveWhileCasting };

            Assert.That(CastInterruptRules.HoldsCasterInPlace(withBit), Is.False);
            Assert.That(CastInterruptRules.HoldsCasterInPlace(withoutBit), Is.False);
        }

        // ---- Owner prediction --------------------------------------------------------

        [Test]
        public void ARequestedHoldingCastStopsMovementUntilTheServerAnswersOrTheWindowEnds()
        {
            OwnerCastPrediction prediction = default;

            prediction.NotifyCastRequested(holdsCasterInPlace: true, now: 10f);

            Assert.That(prediction.HoldsMovement(10.1f), Is.True);
            Assert.That(prediction.HoldsMovement(10f + OwnerCastPrediction.UnconfirmedWindowSeconds), Is.False);
        }

        [Test]
        public void ARequestedCastThatMovementCancelsNeverStopsMovement()
        {
            OwnerCastPrediction prediction = default;

            prediction.NotifyCastRequested(holdsCasterInPlace: false, now: 10f);
            prediction.NotifyCastStarted(holdsCasterInPlace: false, castSeconds: 2f, now: 10.1f);

            Assert.That(prediction.HoldsMovement(10.05f), Is.False);
            Assert.That(prediction.HoldsMovement(10.5f), Is.False);
        }

        [Test]
        public void AStartedHoldingCastStopsMovementForItsCastTime()
        {
            OwnerCastPrediction prediction = default;
            prediction.NotifyCastRequested(holdsCasterInPlace: true, now: 10f);

            prediction.NotifyCastStarted(holdsCasterInPlace: true, castSeconds: 0.3f, now: 10.1f);

            Assert.That(prediction.HoldsMovement(10.39f), Is.True);
            Assert.That(prediction.HoldsMovement(10.41f), Is.False);
        }

        [Test]
        public void TheEndOrTheRejectionOfACastFreesMovement()
        {
            OwnerCastPrediction ended = default;
            ended.NotifyCastStarted(holdsCasterInPlace: true, castSeconds: 2f, now: 10f);
            ended.NotifyCastEnded();

            OwnerCastPrediction rejected = default;
            rejected.NotifyCastRequested(holdsCasterInPlace: true, now: 10f);
            rejected.NotifyCastFailed();

            Assert.That(ended.HoldsMovement(10.1f), Is.False);
            Assert.That(rejected.HoldsMovement(10.1f), Is.False);
        }

        [Test]
        public void AnAutoAttackIsRequestedOncePerAnswerOrWindow()
        {
            OwnerCastPrediction prediction = default;
            Assert.That(prediction.BlocksAutoAttackRequest(10f), Is.False);

            prediction.NotifyAutoAttackRequested(10f);

            Assert.That(prediction.BlocksAutoAttackRequest(10.4f), Is.True);
            Assert.That(prediction.BlocksAutoAttackRequest(10f + OwnerCastPrediction.UnconfirmedWindowSeconds), Is.False);
        }

        [Test]
        public void ARunningCastBlocksAutoAttackRequestsUntilItEnds()
        {
            OwnerCastPrediction prediction = default;
            prediction.NotifyAutoAttackRequested(10f);

            prediction.NotifyCastStarted(holdsCasterInPlace: false, castSeconds: 2f, now: 10.1f);
            Assert.That(prediction.BlocksAutoAttackRequest(11.5f), Is.True);

            prediction.NotifyCastEnded();
            Assert.That(prediction.BlocksAutoAttackRequest(11.5f), Is.False);
        }

        [Test]
        public void AnInstantCastDoesNotExtendTheRequestWindow()
        {
            OwnerCastPrediction prediction = default;
            prediction.NotifyAutoAttackRequested(10f);

            prediction.NotifyCastStarted(holdsCasterInPlace: false, castSeconds: 0f, now: 10.1f);

            Assert.That(prediction.BlocksAutoAttackRequest(10.4f), Is.True);
            Assert.That(prediction.BlocksAutoAttackRequest(10.6f), Is.False);
        }

        // ---- Spell shapes from spells/_templates.json -------------------------------

        /// <summary>Melee Swing (81): instant melee auto-attack.</summary>
        private static SpellTemplate MeleeSwing()
        {
            return new SpellTemplate
            {
                Entry = 81,
                Effect1 = SpellEffect.MeleeAtk,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
        }

        /// <summary>Ranged Attack (82) without projectile and weapon requirement: 300 ms cast, no interrupt flags.</summary>
        private static SpellTemplate RangedAttack()
        {
            return new SpellTemplate
            {
                Entry = 82,
                CastTime = 300,
                CastInterruptFlags = 0,
                Effect1 = SpellEffect.RangedAtk,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
        }

        private static SpellTemplate SelfAbility()
        {
            return new SpellTemplate
            {
                Entry = 900,
                Duration = 5000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyStat,
                Effect1Positive = 1,
            };
        }

        /// <summary>Player with cooldowns whose attack intervals the test sets; damage is counted.</summary>
        private sealed class PlayerUnit : ICombatUnit, IUnitStats
        {
            public PlayerUnit()
            {
                AuraManager auras = new();
                auras.SetOwner(this);
                Auras = auras;
            }

            /// <summary>Interval reported for melee auto-attacks.</summary>
            public int MeleeIntervalMs { get; set; } = SwingTimerRules.FallbackIntervalMs;

            /// <summary>Interval reported for ranged auto-attacks.</summary>
            public int RangedIntervalMs { get; set; } = SwingTimerRules.FallbackIntervalMs;

            /// <summary>Number of damage events received.</summary>
            public int DamageEvents { get; private set; }

            public int MeleeAttackIntervalMs => MeleeIntervalMs;
            public int RangedAttackIntervalMs => RangedIntervalMs;
            public int CurrentHp => Health;
            public int MaxHp => MaxHealth;
            public int Strength => 0;
            public int Armor => 0;
            public float HitRadius => 0.2f;
            public int BaseWeaponDamage => 10;

            public ulong Guid => 0UL;
            public int Health { get; set; } = 100;
            public int MaxHealth => 100;
            public int Mana { get; set; }
            public int MaxMana => 100;
            public int Level => 1;
            public Vector3 Position => Vector3.zero;
            public Vector3 Forward => Vector3.down;
            private const int PlayerFactionId = 1;
            public bool IsStunned => false;
            public bool IsSilenced => false;
            public bool IsRooted => false;
            public bool IsDead => Health <= 0;
            // A unit of another faction is the NPC enemy of these tests; players attack each other only by PvP flag.
            public bool IsPlayer => FactionId == PlayerFactionId;
            public int FactionId { get; set; } = PlayerFactionId;
            public AuraManager Auras { get; }
            public CooldownManager Cooldowns { get; } = new();
            public IUnitStats Stats => this;
            public bool IsImpulseActive => false;

            public void TakeDamage(int amount, ICombatUnit attacker) => DamageEvents++;
            public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker) => DamageEvents++;
            public void Heal(int amount, ICombatUnit source) { }
            public bool ServerRevive(int health, int mana) => false;
            public void SetMana(int amount) => Mana = amount;
            public void ServerTeleportTo(Vector3 position) { }
            public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
            public void RegisterImpulseCompletion(Action onComplete) { }
            public void ServerInterruptCast() { }
            public void AddIncomingThreat(ICombatUnit source, int amount) { }
        }
    }
}
