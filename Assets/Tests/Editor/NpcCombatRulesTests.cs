using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Spells.Projectiles;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Rules of the NPC basic attack (melee or ranged stance), threat, evade, call for help and heal threat.</summary>
    public sealed class NpcCombatRulesTests
    {
        // ---------------------------------------------------------------
        // Basic attack: melee or ranged stance
        // ---------------------------------------------------------------

        [TestCase(NpcAiType.Caster, 233, 0, 233)]
        [TestCase(NpcAiType.Ranged, 276, 0, 276)]
        [TestCase(NpcAiType.Caster, 233, 18, 233)]
        [TestCase(NpcAiType.Caster, 0, 0, 0)]
        [TestCase(NpcAiType.Melee, 233, 0, 0)]
        [TestCase(NpcAiType.Melee, 0, 18, NpcAttackStanceRules.RangedAutoAttackSpellId)]
        [TestCase(NpcAiType.Melee, 0, 0, 0)]
        public void RangedAttackSpellFollowsAiTypePrimaryAndRangedWeapon(NpcAiType aiType, int primary, int rangedWeapon, int expected)
        {
            Assert.That(NpcAttackStanceRules.RangedAttackSpell(aiType, primary, rangedWeapon), Is.EqualTo(expected));
        }

        [Test]
        public void NpcWithoutRangedWeaponValueShootsAndThrowsWithItsMeleeWeaponValue()
        {
            NpcTemplate archer = new() { AiType = NpcAiType.Ranged, SpellPrimary = 276 };
            NpcTemplate bowman = new() { RangedWeaponValue = 18 };
            NpcTemplate brute = new();

            Assert.That(NpcAttackStanceRules.RangedWeaponValue(archer, 25), Is.EqualTo(25));
            Assert.That(NpcAttackStanceRules.RangedWeaponValue(bowman, 25), Is.EqualTo(18));
            Assert.That(NpcAttackStanceRules.RangedWeaponValue(brute, 25), Is.EqualTo(25));
        }

        [TestCase(3000f, 3f)]
        [TestCase(0f, 1.5f)]
        [TestCase(-1f, 1.5f)]
        public void RangedCadenceIsTheRangedSpeedOrTheFallback(float rangedSpeedMs, float expectedSeconds)
        {
            Assert.That(NpcAttackStanceRules.CadenceSeconds(rangedSpeedMs, 1.5f), Is.EqualTo(expectedSeconds));
        }

        [Test]
        public void MeleeNpcAlwaysFightsInMelee()
        {
            NpcAttackStanceInput input = new(hasRangedAttack: false, castable: true, distanceCells: 8f, meleeRangeCells: 3f,
                rangeCells: 13.5f, rangeMinCells: 0f, lineFree: true, wasHolding: false);

            Assert.That(NpcAttackStanceRules.Decide(input), Is.EqualTo(NpcAttackStance.Melee));
        }

        [TestCase(8f, true, true, false, NpcAttackStance.RangedHold, TestName = "StanceHoldsInsideTheStopRangeWithAFreeLine")]
        [TestCase(8f, false, true, false, NpcAttackStance.RangedApproach, TestName = "StanceKeepsApproachingWhileTheLineIsBlocked")]
        [TestCase(12.5f, true, true, false, NpcAttackStance.RangedApproach, TestName = "StanceApproachesUntilTheStopRange")]
        [TestCase(12.5f, true, true, true, NpcAttackStance.RangedHold, TestName = "StanceKeepsHoldingUpToTheFullRange")]
        [TestCase(14f, true, true, true, NpcAttackStance.RangedApproach, TestName = "StanceApproachesATargetThatLeftTheRange")]
        [TestCase(3f, true, true, true, NpcAttackStance.Melee, TestName = "StanceIsMeleeInsideMeleeRange")]
        [TestCase(8f, true, false, true, NpcAttackStance.Melee, TestName = "StanceIsMeleeWhenTheRangedAttackCannotBeCast")]
        public void RangedNpcStance(float distanceCells, bool lineFree, bool castable, bool wasHolding, NpcAttackStance expected)
        {
            NpcAttackStanceInput input = new(hasRangedAttack: true, castable, distanceCells, meleeRangeCells: 3f,
                rangeCells: 13.5f, rangeMinCells: 0f, lineFree, wasHolding);

            Assert.That(NpcAttackStanceRules.Decide(input), Is.EqualTo(expected));
        }

        [Test]
        public void StanceIsMeleeCloserThanTheMinimumRange()
        {
            NpcAttackStanceInput input = new(hasRangedAttack: true, castable: true, distanceCells: 2.5f, meleeRangeCells: 2f,
                rangeCells: 13.5f, rangeMinCells: 2.87f, lineFree: true, wasHolding: true);

            Assert.That(NpcAttackStanceRules.Decide(input), Is.EqualTo(NpcAttackStance.Melee));
        }

        [Test]
        public void RangedAttackTakesItsRangesFromTheSpellAndRemembersHolding()
        {
            NpcRangedAttack attack = new();
            attack.Configure(new SpellTemplate { Range = 610f, RangeMin = 130f }, cadenceSeconds: 2f);
            attack.SetCastable(true, now: 0f);

            Assert.That(attack.RangeCells, Is.EqualTo(13.48f).Within(0.01f));
            Assert.That(attack.RangeMinCells, Is.EqualTo(2.87f).Within(0.01f));
            Assert.That(attack.Decide(12.5f, 3f, lineFree: true), Is.EqualTo(NpcAttackStance.RangedApproach));
            Assert.That(attack.Decide(11f, 3f, lineFree: true), Is.EqualTo(NpcAttackStance.RangedHold));
            Assert.That(attack.IsHolding, Is.True);
            Assert.That(attack.Decide(12.5f, 3f, lineFree: true), Is.EqualTo(NpcAttackStance.RangedHold));
            Assert.That(attack.Decide(12.5f, 3f, lineFree: false), Is.EqualTo(NpcAttackStance.RangedApproach));
            Assert.That(attack.IsHolding, Is.False);
        }

        [Test]
        public void RangedAttackChecksCastabilityOnlyOncePerInterval()
        {
            NpcRangedAttack attack = new();
            attack.Configure(new SpellTemplate { Range = 610f }, cadenceSeconds: 2f);

            Assert.That(attack.NeedsCastableCheck(5f), Is.True);
            Assert.That(attack.Decide(8f, 3f, lineFree: true), Is.EqualTo(NpcAttackStance.Melee), "not castable until checked");

            attack.SetCastable(true, now: 5f);
            Assert.That(attack.NeedsCastableCheck(5.2f), Is.False);
            Assert.That(attack.NeedsCastableCheck(5f + NpcRangedAttack.CastableCheckIntervalSeconds), Is.True);
            Assert.That(attack.Decide(8f, 3f, lineFree: true), Is.EqualTo(NpcAttackStance.RangedHold));

            attack.Reset();
            Assert.That(attack.IsCastable, Is.False);
            Assert.That(attack.NeedsCastableCheck(5.1f), Is.True);
        }

        [Test]
        public void RangedAttackWaitsItsCadenceBetweenTwoStarts()
        {
            NpcRangedAttack attack = new();
            attack.Configure(new SpellTemplate { Range = 610f }, cadenceSeconds: 2f);

            Assert.That(attack.IsDue(10f), Is.True);
            attack.MarkStarted(10f);

            Assert.That(attack.IsDue(11.9f), Is.False);
            Assert.That(attack.IsDue(12f), Is.True);
        }

        [Test]
        public void NpcWithoutRangedSpellIsNeverDueAndStaysInMelee()
        {
            NpcRangedAttack attack = new();
            attack.Configure(null, cadenceSeconds: 2f);

            Assert.That(attack.IsDue(100f), Is.False);
            Assert.That(attack.NeedsCastableCheck(100f), Is.False);
            Assert.That(attack.Decide(8f, 3f, lineFree: true), Is.EqualTo(NpcAttackStance.Melee));
        }

        [Test]
        public void CasterGatesIgnoreTargetAndRange()
        {
            SpellTemplate bolt = new()
            {
                Range = 610f,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
            NpcTestUnit caster = new() { FactionId = 3 };
            NpcTestUnit farTarget = new() { FactionId = 1, Position = CellMapSpace.OffsetAlong(Vector2.right, 40f) };

            Assert.That(SpellCaster.Validate(caster, bolt, farTarget), Is.EqualTo(CastResult.OutOfRange));
            Assert.That(SpellCaster.ValidateCaster(caster, bolt), Is.EqualTo(CastResult.Success));

            caster.Health = 0;
            Assert.That(SpellCaster.ValidateCaster(caster, bolt), Is.EqualTo(CastResult.CasterDead));
        }

        // ---------------------------------------------------------------
        // Threat rules: evade, call for help, heal threat
        // ---------------------------------------------------------------

        [TestCase(true, false, false)]
        [TestCase(false, false, true)]
        [TestCase(true, true, true)]
        public void NpcEvadesWithoutATargetOrBeyondItsLeash(bool hasValidTarget, bool beyondLeash, bool expected)
        {
            Assert.That(NpcThreatRules.ShouldEvade(hasValidTarget, beyondLeash), Is.EqualTo(expected));
        }

        [TestCase(NpcAIState.Idle, true)]
        [TestCase(NpcAIState.Combat, true)]
        [TestCase(NpcAIState.Evading, false)]
        [TestCase(NpcAIState.Dead, false)]
        public void EvadingAndDeadNpcsAcceptNoThreat(NpcAIState state, bool expected)
        {
            Assert.That(NpcThreatRules.AcceptsThreat(state), Is.EqualTo(expected));
        }

        [TestCase(NpcAIState.Idle, true, true, true, 6f, true)]
        [TestCase(NpcAIState.Idle, true, true, true, 6.1f, false)]
        [TestCase(NpcAIState.Combat, true, true, true, 1f, false)]
        [TestCase(NpcAIState.Evading, true, true, true, 1f, false)]
        [TestCase(NpcAIState.Idle, false, true, true, 1f, false)]
        [TestCase(NpcAIState.Idle, true, false, true, 1f, false)]
        [TestCase(NpcAIState.Idle, true, true, false, 1f, false)]
        public void OnlyIdleAlliesInRangeAnswerACallForHelp(NpcAIState state, bool callerAllows, bool helperAllows,
            bool sameFaction, float distanceCells, bool expected)
        {
            Assert.That(NpcThreatRules.AnswersCallForHelp(state, callerAllows, helperAllows, sameFaction, distanceCells),
                Is.EqualTo(expected));
        }

        [TestCase(100, 50)]
        [TestCase(7, 4)]
        [TestCase(1, 1)]
        [TestCase(0, 0)]
        [TestCase(-5, 0)]
        public void HealThreatIsHalfTheEffectiveHeal(int effectiveHeal, int expected)
        {
            Assert.That(NpcThreatRules.HealThreat(effectiveHeal), Is.EqualTo(expected));
        }

        [TestCase(NpcAIState.Combat, true, false, true)]
        [TestCase(NpcAIState.Combat, false, false, false)]
        [TestCase(NpcAIState.Combat, true, true, false)]
        [TestCase(NpcAIState.Idle, true, false, false)]
        [TestCase(NpcAIState.Evading, true, false, false)]
        public void HealAddsThreatOnlyForNpcsFightingTheHealedUnit(NpcAIState state, bool healedOnTable, bool healerIsNpc,
            bool expected)
        {
            Assert.That(NpcThreatRules.HealAddsThreat(state, healedOnTable, healerIsNpc), Is.EqualTo(expected));
        }

        [Test]
        public void ThreatTableKnowsItsEntriesEvenWithZeroThreat()
        {
            ThreatManager threat = new();
            threat.AddThreat(7UL, 10);
            threat.AddThreat(7UL, -50);

            Assert.That(threat.HasEntry(7UL), Is.True);
            Assert.That(threat.GetThreat(7UL), Is.EqualTo(0));
            Assert.That(threat.HasEntry(8UL), Is.False);
            Assert.That(threat.RemoveThreat(7UL), Is.True);
            Assert.That(threat.HasEntry(7UL), Is.False);
        }

        // ---------------------------------------------------------------
        // Projectile range and candidate buffers
        // ---------------------------------------------------------------

        [TestCase(0.5f, 0f, 10f, 2f, 0.5f)]
        [TestCase(3f, 8f, 10f, 2f, 1f)]
        [TestCase(3f, 10f, 10f, 2f, 0f)]
        [TestCase(3f, 11f, 10f, 2f, 0f)]
        public void SkillshotStepEndsAtTheMaximumRange(float step, float traveledCells, float maxRangeCells,
            float cellsPerWorldUnit, float expected)
        {
            Assert.That(ProjectileRangeRules.ClampStepToRange(step, traveledCells, maxRangeCells, cellsPerWorldUnit),
                Is.EqualTo(expected).Within(1e-5f));
        }

        [TestCase(31, 32, false)]
        [TestCase(32, 32, true)]
        [TestCase(0, 0, false)]
        public void CandidateBufferIsFullWhenEveryEntryIsUsed(int hits, int capacity, bool expected)
        {
            Assert.That(CandidateBufferWarning.IsFull(hits, capacity), Is.EqualTo(expected));
        }
    }
}
