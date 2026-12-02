using System;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Checks that spell ranges and movement distances are measured in map cells.</summary>
    public sealed class CellRangeTests
    {
        [TestCase(130f, 2.87f)]
        [TestCase(610f, 13.48f)]
        public void RangeToCellsKeepsTheHorizontalReachOfThePixelRange(float pixels, float expectedCells)
        {
            float cells = SpellUtils.RangeToCells(pixels);

            Assert.That(cells, Is.EqualTo(expectedCells).Within(0.005f));
            Assert.That(CellMapSpace.EnclosingWorldRadius(cells), Is.EqualTo(pixels / 64f).Within(1e-4f));
        }

        [TestCase(1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(-3f, 2f)]
        [TestCase(0.2f, -5f)]
        public void OffsetAlongIsTheRequestedCellsLongInTheGivenDirection(float x, float y)
        {
            Vector2 direction = new(x, y);

            Vector2 offset = CellMapSpace.OffsetAlong(direction, 7.5f);

            Assert.That(CellMapSpace.CellDistance(offset), Is.EqualTo(7.5f).Within(1e-4f));
            Assert.That(direction.x * offset.y - direction.y * offset.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(Vector2.Dot(direction, offset), Is.GreaterThan(0f));
        }

        [Test]
        public void OffsetAlongAZeroDirectionIsZero()
        {
            Assert.That(CellMapSpace.OffsetAlong(Vector2.zero, 5f), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void EllipsePointsAreAllTheSameCellDistanceFromTheCentre()
        {
            const float cells = 13.5f;

            for (int i = 0; i < 16; i++)
            {
                Vector2 point = CellMapSpace.EllipsePoint(cells, i * Mathf.PI / 8f);

                Assert.That(CellMapSpace.CellDistance(point), Is.EqualTo(cells).Within(1e-3f), $"step {i}");
            }
        }

        [TestCase(1f, 0f)]
        [TestCase(0f, 1f)]
        public void SpellRangeReachesTheSameCellsHorizontallyAndVertically(float x, float y)
        {
            SpellTemplate spell = new()
            {
                Range = 610f,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
            Vector2 direction = new(x, y);
            StubUnit caster = new() { FactionId = 1 };
            StubUnit inRange = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(direction, 12f) };
            StubUnit outOfRange = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(direction, 14f) };

            Assert.That(SpellCaster.Validate(caster, spell, inRange), Is.EqualTo(CastResult.Success));
            Assert.That(SpellCaster.Validate(caster, spell, outOfRange), Is.EqualTo(CastResult.OutOfRange));
        }

        [TestCase(1f, 0f)]
        [TestCase(0f, -1f)]
        [TestCase(0.6f, 0.8f)]
        public void ForwardTeleportCoversItsTileCountInCells(float x, float y)
        {
            SpellTemplate spell = new()
            {
                Effect1 = SpellEffect.TeleportForward,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = 4,
            };
            StubUnit caster = new() { Forward = new Vector3(x, y, 0f) };

            SpellExecutor.ApplyAllEffectsAtImpact(caster, spell, caster, CastDestination.None);

            Assert.That(CellMapSpace.CellDistance(caster.Position), Is.EqualTo(4f).Within(1e-4f));
        }

        /// <summary>Living unit without stats, auras or cooldowns; a teleport moves it at once.</summary>
        private sealed class StubUnit : ICombatUnit
        {
            public ulong Guid => 0UL;
            public int Health => 100;
            public int MaxHealth => 100;
            public int Mana => 100;
            public int MaxMana => 100;
            public int Level => 1;
            public Vector3 Position { get; set; }
            public Vector3 Forward { get; set; } = Vector3.down;
            public bool IsStunned => false;
            public bool IsSilenced => false;
            public bool IsRooted => false;
            public bool IsDead => false;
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
            public void SetMana(int amount) { }
            public void ServerTeleportTo(Vector3 position) => Position = position;
            public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
            public void RegisterImpulseCompletion(Action onComplete) { }
            public void ServerInterruptCast() { }
            public void AddIncomingThreat(ICombatUnit source, int amount) { }
        }
    }
}
