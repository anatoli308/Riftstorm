using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Rules of the NPC combat AI: spell schedule, spell targets, wander and respawn.</summary>
    public sealed class NpcAiTests
    {
        private const float k_IntervalMs = 1500f;
        private const float k_IntervalSeconds = 1.5f;
        private const float k_FrameSeconds = 0.05f;

        // ---------------------------------------------------------------
        // Spell schedule
        // ---------------------------------------------------------------

        [Test]
        public void ScheduleRollsTheChanceOncePerInterval()
        {
            int rolls = 0;
            NpcSpellSchedule schedule = Schedule(() => { rolls++; return 99f; }, new NpcSpellSlotData(232, 30f, k_IntervalMs, 0f));

            for (float now = 0f; now < k_IntervalSeconds - 0.01f; now += k_FrameSeconds) { schedule.NextSlotToCast(now); }
            Assert.That(rolls, Is.EqualTo(0), "no roll before the first interval is over");

            for (float now = k_IntervalSeconds; now < 2f * k_IntervalSeconds - 0.01f; now += k_FrameSeconds) { schedule.NextSlotToCast(now); }
            Assert.That(rolls, Is.EqualTo(1), "one roll per interval, however many frames it has");

            schedule.NextSlotToCast(2f * k_IntervalSeconds);
            Assert.That(rolls, Is.EqualTo(2));
        }

        [Test]
        public void ScheduleReturnsTheSlotWhoseRollSucceeds()
        {
            NpcSpellSchedule schedule = Schedule(() => 29.9f, new NpcSpellSlotData(232, 30f, k_IntervalMs, 0f));

            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds), Is.EqualTo(0));
        }

        [Test]
        public void ScheduleRollAtTheChanceValueFails()
        {
            NpcSpellSchedule schedule = Schedule(() => 30f, new NpcSpellSlotData(232, 30f, k_IntervalMs, 0f));

            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds), Is.EqualTo(-1));
        }

        [Test]
        public void ScheduleSlotThatWasChosenDoesNotFireAgainUntilTheNextInterval()
        {
            NpcSpellSchedule schedule = Schedule(() => 0f, new NpcSpellSlotData(232, 30f, k_IntervalMs, 0f));

            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds), Is.EqualTo(0));
            // The cast failed: no cooldown was started. The slot must still wait for its interval.
            for (float now = k_IntervalSeconds + k_FrameSeconds; now < 2f * k_IntervalSeconds - 0.01f; now += k_FrameSeconds)
            {
                Assert.That(schedule.NextSlotToCast(now), Is.EqualTo(-1), $"at {now}");
            }
            Assert.That(schedule.NextSlotToCast(2f * k_IntervalSeconds), Is.EqualTo(0));
        }

        [Test]
        public void ScheduleLocksASlotForItsCooldownAfterACast()
        {
            int rolls = 0;
            NpcSpellSchedule schedule = Schedule(() => { rolls++; return 0f; }, new NpcSpellSlotData(232, 30f, k_IntervalMs, 10000f));

            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds), Is.EqualTo(0));
            schedule.StartCooldown(0, k_IntervalSeconds, spellCooldownSeconds: 0f);

            Assert.That(schedule.NextSlotToCast(2f * k_IntervalSeconds), Is.EqualTo(-1));
            Assert.That(rolls, Is.EqualTo(1), "a slot on cooldown does not roll");
            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds + 10f), Is.EqualTo(0));
        }

        [Test]
        public void ScheduleUsesTheSpellCooldownWhenTheSlotNamesNone()
        {
            NpcSpellSchedule schedule = Schedule(() => 0f, new NpcSpellSlotData(232, 30f, k_IntervalMs, 0f));

            schedule.NextSlotToCast(k_IntervalSeconds);
            schedule.StartCooldown(0, k_IntervalSeconds, spellCooldownSeconds: 6f);

            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds + 3f), Is.EqualTo(-1));
            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds + 6f), Is.EqualTo(0));
        }

        [Test]
        public void ScheduleRestartWaitsOneIntervalAndClearsCooldowns()
        {
            NpcSpellSchedule schedule = Schedule(() => 0f, new NpcSpellSlotData(232, 100f, k_IntervalMs, 60000f));
            schedule.NextSlotToCast(k_IntervalSeconds);
            schedule.StartCooldown(0, k_IntervalSeconds, 0f);

            schedule.Restart(20f);

            Assert.That(schedule.NextSlotToCast(20f + k_IntervalSeconds - 0.1f), Is.EqualTo(-1));
            Assert.That(schedule.NextSlotToCast(20f + k_IntervalSeconds), Is.EqualTo(0));
        }

        [Test]
        public void ScheduleSlotsWithoutSpellOrChanceOrDisabledNeverFire()
        {
            NpcSpellSchedule schedule = Schedule(() => 0f,
                new NpcSpellSlotData(0, 100f, k_IntervalMs, 0f),
                new NpcSpellSlotData(232, 0f, k_IntervalMs, 0f),
                new NpcSpellSlotData(233, 100f, k_IntervalMs, 0f));
            schedule.Disable(2);

            Assert.That(schedule.HasActiveSlots, Is.False);
            Assert.That(schedule.NextSlotToCast(100f), Is.EqualTo(-1));
        }

        [Test]
        public void ScheduleSecondSlotFiresWhenTheFirstRollFails()
        {
            Queue<float> rolls = new(new[] { 99f, 0f });
            NpcSpellSchedule schedule = Schedule(rolls.Dequeue,
                new NpcSpellSlotData(232, 30f, k_IntervalMs, 0f),
                new NpcSpellSlotData(233, 30f, k_IntervalMs, 0f));

            Assert.That(schedule.NextSlotToCast(k_IntervalSeconds), Is.EqualTo(1));
        }

        // ---------------------------------------------------------------
        // Spell target types
        // ---------------------------------------------------------------

        [TestCase(NpcSpellTargetType.RandomFriendly, false, true, NpcSpellTargetType.Victim)]
        [TestCase(NpcSpellTargetType.MissingMostHpFriendly, false, true, NpcSpellTargetType.Victim)]
        [TestCase(NpcSpellTargetType.Victim, true, false, NpcSpellTargetType.Default)]
        [TestCase(NpcSpellTargetType.RandomHated, true, false, NpcSpellTargetType.Default)]
        [TestCase(NpcSpellTargetType.RandomFriendly, true, false, NpcSpellTargetType.RandomFriendly)]
        [TestCase(NpcSpellTargetType.RandomHated, false, true, NpcSpellTargetType.RandomHated)]
        [TestCase(NpcSpellTargetType.Default, true, true, NpcSpellTargetType.Default)]
        public void TargetTypeFallsBackWhenTheSpellCannotServeIt(NpcSpellTargetType configured, bool canFriendly,
            bool canHostile, NpcSpellTargetType expected)
        {
            Assert.That(NpcSpellTargeting.Effective(configured, canFriendly, canHostile), Is.EqualTo(expected));
        }

        [Test]
        public void DefaultTargetIsTheVictimForHostileSpellsAndTheCasterForFriendlyOnes()
        {
            NpcTestUnit caster = new() { Health = 50 };
            NpcTestUnit victim = new();

            Assert.That(NpcSpellTargeting.PickDefault(caster, victim, friendlyOnly: false, heals: false), Is.SameAs(victim));
            Assert.That(NpcSpellTargeting.PickDefault(caster, victim, friendlyOnly: true, heals: false), Is.SameAs(caster));
            Assert.That(NpcSpellTargeting.PickDefault(caster, victim, friendlyOnly: true, heals: true), Is.SameAs(caster));
        }

        [Test]
        public void DefaultHealIsNotCastAtFullHealth()
        {
            NpcTestUnit caster = new();

            Assert.That(NpcSpellTargeting.PickDefault(caster, new NpcTestUnit(), friendlyOnly: true, heals: true), Is.Null);
        }

        [Test]
        public void RandomPickSkipsDeadAndOutOfRangeCandidates()
        {
            NpcTestUnit dead = new() { Health = 0 };
            NpcTestUnit far = new() { Position = CellMapSpace.OffsetAlong(Vector2.right, 14f) };
            NpcTestUnit near = new() { Position = CellMapSpace.OffsetAlong(Vector2.up, 13f) };
            NpcTestUnit other = new() { Position = CellMapSpace.OffsetAlong(Vector2.left, 2f) };
            List<ICombatUnit> candidates = new() { dead, far, null, near, other };

            Assert.That(NpcSpellTargeting.PickRandom(candidates, Vector3.zero, 13.5f, count => 0), Is.SameAs(near));
            Assert.That(NpcSpellTargeting.PickRandom(candidates, Vector3.zero, 13.5f, count => count - 1), Is.SameAs(other));
            Assert.That(NpcSpellTargeting.PickRandom(candidates, Vector3.zero, 1f, count => 0), Is.Null);
        }

        [Test]
        public void RandomPickAsksForAnIndexAmongTheEligibleOnly()
        {
            List<ICombatUnit> candidates = new() { new NpcTestUnit { Health = 0 }, new NpcTestUnit(), new NpcTestUnit() };
            int asked = -1;

            NpcSpellTargeting.PickRandom(candidates, Vector3.zero, 5f, count => { asked = count; return 0; });

            Assert.That(asked, Is.EqualTo(2));
        }

        [Test]
        public void MostInjuredPickTakesTheLargestMissingShareNotTheLargestAmount()
        {
            NpcTestUnit caster = new() { Health = 90 };
            NpcTestUnit bigAlly = new() { MaxHealth = 1000, Health = 800 };
            NpcTestUnit smallAlly = new() { MaxHealth = 40, Health = 10 };
            NpcTestUnit farAlly = new() { Health = 1, Position = CellMapSpace.OffsetAlong(Vector2.right, 30f) };
            List<ICombatUnit> candidates = new() { caster, bigAlly, smallAlly, farAlly };

            Assert.That(NpcSpellTargeting.PickMostInjured(candidates, Vector3.zero, 10f), Is.SameAs(smallAlly));
        }

        [Test]
        public void MostInjuredPickCanBeTheCasterAndIsNobodyAtFullHealth()
        {
            NpcTestUnit caster = new() { Health = 20 };
            List<ICombatUnit> candidates = new() { caster, new NpcTestUnit() };

            Assert.That(NpcSpellTargeting.PickMostInjured(candidates, Vector3.zero, 10f), Is.SameAs(caster));

            caster.Health = caster.MaxHealth;
            Assert.That(NpcSpellTargeting.PickMostInjured(candidates, Vector3.zero, 10f), Is.Null);
        }

        [Test]
        public void ShippedTemplatesExposeAiTypeAndSlotTargetTypes()
        {
            NpcTemplate archer = NpcCatalogLoader.GetTemplateOrNull(32);
            NpcTemplate seer = NpcCatalogLoader.GetTemplateOrNull(77);
            NpcTemplate shaman = NpcCatalogLoader.GetTemplateOrNull(281);
            NpcTemplate bowman = NpcCatalogLoader.GetTemplateOrNull(283);

            Assert.That(archer.AiType, Is.EqualTo(NpcAiType.Ranged));
            Assert.That(archer.SpellPrimary, Is.EqualTo(141));
            Assert.That(seer.AiType, Is.EqualTo(NpcAiType.Caster));
            Assert.That(seer.SpellSlots[0].TargetType, Is.EqualTo(NpcSpellTargetType.RandomFriendly));
            Assert.That(seer.SpellSlots[1].TargetType, Is.EqualTo(NpcSpellTargetType.Default));
            Assert.That(shaman.SpellSlots[2].TargetType, Is.EqualTo(NpcSpellTargetType.MissingMostHpFriendly));
            Assert.That(bowman.AiType, Is.EqualTo(NpcAiType.Melee), "a template without ai_type");
        }

        // ---------------------------------------------------------------
        // Wander and respawn
        // ---------------------------------------------------------------

        [Test]
        public void WanderDestinationsStayWithinTheWanderDistanceInCells()
        {
            Vector3 home = new(12f, -7f, 3f);
            const float wanderCells = 4f;
            System.Random random = new(20261202);
            float farthest = 0f;

            for (int i = 0; i < 500; i++)
            {
                Vector3 destination = NpcWander.PickDestination(home, wanderCells, (float)random.NextDouble(), (float)random.NextDouble());

                float cells = CellMapSpace.CellDistance(destination - home);
                farthest = Mathf.Max(farthest, cells);
                Assert.That(cells, Is.LessThanOrEqualTo(wanderCells + 1e-3f));
                Assert.That(destination.z, Is.EqualTo(home.z));
            }
            Assert.That(farthest, Is.GreaterThan(wanderCells * 0.9f), "the whole area is used");
        }

        [Test]
        public void WanderDestinationAtFullDistanceLiesOnTheCellEllipse()
        {
            Vector3 destination = NpcWander.PickDestination(Vector3.zero, 6f, 0.25f, 1f);

            Assert.That(CellMapSpace.CellDistance(destination), Is.EqualTo(6f).Within(1e-3f));
        }

        [TestCase(0f, NpcWander.MinPauseSeconds)]
        [TestCase(1f, NpcWander.MaxPauseSeconds)]
        [TestCase(0.5f, 5.5f)]
        public void WanderPauseLiesBetweenThreeAndEightSeconds(float random01, float expected)
        {
            Assert.That(NpcWander.PauseSeconds(random01), Is.EqualTo(expected).Within(1e-4f));
        }

        [Test]
        public void WanderStaggersTheFirstStepAndRestsAfterAWalk()
        {
            NpcWander wander = new(() => 0.5f);

            wander.Stagger(10f);
            Assert.That(wander.IsStepDue(13.9f), Is.False);
            Assert.That(wander.IsStepDue(14f), Is.True);

            wander.Begin(Vector3.right, now: 14f, travelSeconds: 2f);
            Assert.That(wander.IsWalking, Is.True);
            Assert.That(wander.IsStepDue(100f), Is.False, "no new step during a walk");
            Assert.That(wander.ShouldGiveUp(17.9f), Is.False);
            Assert.That(wander.ShouldGiveUp(18f), Is.True);

            wander.Rest(18f);
            Assert.That(wander.IsWalking, Is.False);
            Assert.That(wander.IsStepDue(23.4f), Is.False);
            Assert.That(wander.IsStepDue(23.5f), Is.True);
        }

        [Test]
        public void RespawnIsDueOnceTheRespawnTimeHasPassed()
        {
            NpcRespawnTimer timer = default;

            timer.Start(now: 100f, respawnSeconds: 30f);

            Assert.That(timer.IsPending, Is.True);
            Assert.That(timer.IsDue(129.9f), Is.False);
            Assert.That(timer.IsDue(130f), Is.True);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void RespawnTimeOfZeroOrLessNeverRespawns(float respawnSeconds)
        {
            NpcRespawnTimer timer = default;

            timer.Start(now: 100f, respawnSeconds);

            Assert.That(timer.IsPending, Is.False);
            Assert.That(timer.IsDue(1e9f), Is.False);
        }

        [Test]
        public void CancelledRespawnNeverComesDue()
        {
            NpcRespawnTimer timer = default;
            timer.Start(now: 100f, respawnSeconds: 5f);

            timer.Cancel();

            Assert.That(timer.IsDue(200f), Is.False);
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------

        private static NpcSpellSchedule Schedule(Func<float> rollPercent, params NpcSpellSlotData[] slots)
        {
            NpcSpellSchedule schedule = new(rollPercent);
            schedule.Configure(slots);
            return schedule;
        }
    }

    /// <summary>Combat unit with a position and health that the NPC tests set freely.</summary>
    internal sealed class NpcTestUnit : ICombatUnit
    {
        public ulong Guid => 0UL;
        public int Health { get; set; } = 100;
        public int MaxHealth { get; set; } = 100;
        public int Mana { get; set; }
        public int MaxMana => 100;
        public int Level => 1;
        public Vector3 Position { get; set; }
        public Vector3 Forward => Vector3.down;
        public bool IsStunned => false;
        public bool IsSilenced => false;
        public bool IsRooted => false;
        public bool IsDead => Health <= 0;
        public bool IsPlayer => false;
        public int FactionId { get; set; }
        public AuraManager Auras => null;
        public CooldownManager Cooldowns => null;
        public IUnitStats Stats => null;
        public bool IsImpulseActive => false;

        public void TakeDamage(int amount, ICombatUnit attacker) { }
        public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker) { }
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
