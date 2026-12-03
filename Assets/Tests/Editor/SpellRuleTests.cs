using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;
using UnityEngine.TestTools;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Server-side spell rules: nested target lists, effect values per effect type, spell rank,
    /// triggered repeats, cast requirements, absorb pools, heal and damage modifiers, replicated
    /// aura values and the list of executable effects.
    /// </summary>
    public sealed class SpellRuleTests
    {
        private const int KidneyShotEntry = 58;
        private const int MultiShotEntry = 49;
        private const int MultiShotArrowEntry = 102;
        private const int ExplosiveArrowEntry = 47;
        private const int FlameArrowEntry = 57;
        private const int GreaterHealEntry = 66;
        private const int PenanceEntry = 72;
        private const int MightyBlowEntry = 13;
        private const int DivineProtectionEntry = 8;
        private const int TouchOfSalvationEntry = 12;
        private const int MagicalAmplificationEntry = 21;
        private const int AllSchoolsMask = 31;

        // ---- Target lists per nesting depth -----------------------------------

        [Test]
        public void ANestedExecutionGetsItsOwnTargetListAndLeavesTheOuterOneAlone()
        {
            RuleTestUnit unit = new();
            Assert.That(SpellTargetBuffers.TryRent(1, out List<ICombatUnit> outer), Is.True);
            outer.Add(unit);
            outer.Add(unit);

            Assert.That(SpellTargetBuffers.TryRent(2, out List<ICombatUnit> inner), Is.True);
            inner.Add(unit);
            SpellTargetBuffers.Release();

            Assert.That(inner, Is.Not.SameAs(outer));
            Assert.That(outer.Count, Is.EqualTo(2));
            SpellTargetBuffers.Release();
            Assert.That(SpellTargetBuffers.Depth, Is.EqualTo(0));
        }

        [Test]
        public void NestingDeeperThanTheLimitIsRefusedWithAnError()
        {
            for (int depth = 0; depth < SpellTargetBuffers.MaxDepth; depth++)
            {
                Assert.That(SpellTargetBuffers.TryRent(1, out _), Is.True);
            }

            LogAssert.Expect(LogType.Error, new Regex("Verschachtelungstiefe"));
            bool rented = SpellTargetBuffers.TryRent(1, out List<ICombatUnit> refused);

            for (int depth = 0; depth < SpellTargetBuffers.MaxDepth; depth++)
            {
                SpellTargetBuffers.Release();
            }
            Assert.That(rented, Is.False);
            Assert.That(refused, Is.Null);
            Assert.That(SpellTargetBuffers.Depth, Is.EqualTo(0));
        }

        [Test]
        public void ATriggerEffectRunsItsSpellAndTheOuterSpellGoesOn()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new();
            SpellTemplate wrapper = new()
            {
                Entry = 950,
                Effect1 = SpellEffect.TriggerSpell,
                Effect1TargetType = SpellTargetType.UnitFriendly,
                Effect1Data1 = MagicalAmplificationEntry,
                Effect2 = SpellEffect.ApplyAura,
                Effect2TargetType = SpellTargetType.UnitFriendly,
                Effect2Data1 = (long)AuraType.ModifyStat,
                Effect2Positive = 1,
            };

            SpellExecutor.ApplyAllEffectsAtImpact(caster, wrapper, target, CastDestination.None);

            Assert.That(target.Auras.HasAura(MagicalAmplificationEntry), Is.True, "triggered spell");
            Assert.That(target.Auras.HasAura(wrapper.Entry), Is.True, "slot after the trigger");
            Assert.That(SpellTargetBuffers.Depth, Is.EqualTo(0));
        }

        // ---- Effect value per effect type -----------------------------------------

        [Test]
        public void SchoolDamageWithoutFormulaIsItsData2AtEveryLevel()
        {
            SpellTemplate spell = Damage(school: 4, baseValue: 1500, variancePercent: 10, formula: null);

            Assert.That(SpellUtils.CalculateEffectValue(spell.GetEffect(1), new RuleTestUnit { Level = 30 }), Is.EqualTo(1500));
        }

        [Test]
        public void WeaponDamageWithoutFormulaIsThePercentInData2()
        {
            SpellTemplate arrow = Shipped(MultiShotArrowEntry);

            Assert.That(SpellUtils.CalculateEffectValue(arrow.GetEffect(1), new RuleTestUnit { Level = 10 }), Is.EqualTo(50));
        }

        [Test]
        public void HealTakesItsValueFromData1AndItsVarianceFromData2()
        {
            SpellTemplate heal = new()
            {
                Entry = 951,
                Effect1 = SpellEffect.Heal,
                Effect1TargetType = SpellTargetType.UnitFriendly,
                Effect1Data1 = 200000,
                Effect1Data2 = 5,
                Effect1ScaleFormula = "value",
            };

            Assert.That(SpellUtils.CalculateEffectValue(heal.GetEffect(1), new RuleTestUnit()), Is.EqualTo(200000));
            Assert.That(SpellEffectValueRules.VariancePercent(heal.GetEffect(1)), Is.EqualTo(5));
        }

        [Test]
        public void ManaBurnScalesItsData1()
        {
            SpellTemplate penance = Shipped(PenanceEntry);

            Assert.That(SpellUtils.CalculateEffectValue(penance.GetEffect(1), new RuleTestUnit { Level = 5 }), Is.EqualTo(50));
        }

        [Test]
        public void ThreatEffectUsesItsFormula()
        {
            RuleTestUnit caster = new() { Strength = 20, Courage = 10 };
            RuleTestUnit target = new() { FactionId = 2 };
            SpellTemplate mightyBlow = Shipped(MightyBlowEntry);

            SpellEffectHandlers.Find(SpellEffect.Threat)(
                new SpellEffectContext(caster, mightyBlow, target, mightyBlow.GetEffect(2), CastDestination.None),
                ref m_Totals);

            // 1 + ((20 + 10) * 100) / (105 - 6)
            Assert.That(target.ThreatReceived, Is.EqualTo(31));
        }

        [Test]
        public void TooltipRangeOfSchoolDamageIsTheServerRoll()
        {
            RuleTestUnit caster = new() { Intelligence = 40 };
            SpellTemplate spell = Damage(school: 3, baseValue: 100, variancePercent: 8, formula: null);

            SpellEffectValueRules.DisplayRange(spell, spell.GetEffect(1), caster, out int min, out int max);

            // Grundschaden 100 + INT/20 = 102, Streuung 8 %.
            Assert.That(min, Is.EqualTo(94));
            Assert.That(max, Is.EqualTo(110));
        }

        [Test]
        public void TooltipRangeOfAPeriodicAuraIsTickAndTotal()
        {
            SpellTemplate dot = new()
            {
                Entry = 952,
                Duration = 3000,
                Interval = 1000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.PeriodicDamage,
                Effect1Data2 = 5,
            };

            SpellEffectValueRules.DisplayRange(dot, dot.GetEffect(1), new RuleTestUnit(), out int tick, out int total);

            Assert.That(tick, Is.EqualTo(5));
            Assert.That(total, Is.EqualTo(15));
        }

        // ---- Spell rank ----------------------------------------------------------------

        [Test]
        public void AFreshSpellIsRankOne()
        {
            SpellTemplate kidneyShot = Shipped(KidneyShotEntry);

            // Tooltip: "Deals 200% ranged weapon damage"; Formel 195 + splvl * 5.
            Assert.That(SpellUtils.CalculateEffectValue(kidneyShot.GetEffect(1), new RuleTestUnit()), Is.EqualTo(200));
            Assert.That(SpellUtils.CalculateEffectValue(kidneyShot.GetEffect(1), null), Is.EqualTo(200));
        }

        [Test]
        public void TheCastersRankScalesValueAndDuration()
        {
            RuleTestUnit caster = new() { Rank = 3 };

            Assert.That(SpellUtils.CalculateEffectValue(Shipped(KidneyShotEntry).GetEffect(1), caster), Is.EqualTo(210));
            Assert.That(SpellUtils.CalculateDuration(Shipped(DivineProtectionEntry), caster), Is.EqualTo(7000));
        }

        [Test]
        public void DurationFormulaGetsTheTemplateDurationAsValue()
        {
            // duration 4000, Formel value + splvl * 1000.
            Assert.That(SpellUtils.CalculateDuration(Shipped(DivineProtectionEntry), new RuleTestUnit()), Is.EqualTo(5000));
        }

        [Test]
        public void RankIsLimitedToTheSupportedCeiling()
        {
            Assert.That(SpellRankRules.Clamp(0), Is.EqualTo(SpellRankRules.DefaultRank));
            Assert.That(SpellRankRules.Clamp(25), Is.EqualTo(25));
            Assert.That(SpellRankRules.Clamp(SpellRankRules.MaxRank + 25), Is.EqualTo(SpellRankRules.MaxRank));
        }

        // ---- Mana cost -----------------------------------------------------------------

        [Test]
        public void AFormulaWithAnUnclosedParenthesisAtItsEndIsEvaluated()
        {
            SpellFormulaContext level10 = new(clvl: 10);

            Assert.That(SpellFormulaEvaluator.Evaluate("2+((clvl*75)/10", level10), Is.EqualTo(77));
            Assert.That(SpellFormulaEvaluator.Evaluate("2+)", level10), Is.EqualTo(0));
            Assert.That(SpellUtils.CalculateManaCost(Shipped(GreaterHealEntry), new RuleTestUnit { Level = 10 }), Is.EqualTo(77));
        }

        [Test]
        public void ManaPctIsAPercentageOfMaxMana()
        {
            RuleTestUnit caster = new() { Level = 10, MaxMana = 200 };

            // 4 + (10 * 60) / 20 = 34, plus 10 % von 200.
            Assert.That(SpellUtils.CalculateManaCost(Shipped(TouchOfSalvationEntry), caster), Is.EqualTo(54));
        }

        [Test]
        public void AFreeBasicAttackCostsNoMana()
        {
            SpellTemplate bolt = new() { Entry = 953, ManaFormula = "clvl*2" };
            RuleTestUnit npc = new() { Level = 10 };

            Assert.That(SpellUtils.CalculateManaCost(bolt, npc), Is.EqualTo(20));
            npc.FreeBasicAttackEntry = bolt.Entry;
            Assert.That(SpellUtils.CalculateManaCost(bolt, npc), Is.EqualTo(0));
        }

        // ---- Multi-Shot ------------------------------------------------------------------

        [Test]
        public void MultiShotTriggersThreeArrows()
        {
            SpellTemplateEffect trigger = Shipped(MultiShotEntry).GetEffect(1);

            Assert.That(trigger.Effect, Is.EqualTo(SpellEffect.TriggerSpell));
            Assert.That(trigger.Data1, Is.EqualTo(MultiShotArrowEntry));
            Assert.That(SpellExecutor.TriggerRepeatCount(trigger), Is.EqualTo(3));
        }

        [Test]
        public void ATriggerWithoutCountFiresOnce()
        {
            SpellTemplate wrapper = new() { Entry = 954, Effect1 = SpellEffect.TriggerSpell, Effect1Data1 = 20 };

            Assert.That(SpellExecutor.TriggerRepeatCount(wrapper.GetEffect(1)), Is.EqualTo(1));
        }

        // ---- Cast requirements -------------------------------------------------------------

        [Test]
        public void ARequiredTargetAuraIsASpellEntryOnTheTarget()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = 2 };
            SpellTemplate spell = HostileSpell(955);
            spell.RequiredTargetAura = FlameArrowEntry;

            Assert.That(SpellCaster.Validate(caster, spell, target), Is.EqualTo(CastResult.TargetAuraRequired));

            target.Auras.ApplyAuraFromSpell(caster, Debuff(FlameArrowEntry), 1);
            Assert.That(SpellCaster.Validate(caster, spell, target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void ARequiredCasterMechanicCountsOnlyWhenTheCastBegins()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = 2 };
            SpellTemplate sabotage = HostileSpell(956);
            sabotage.RequiredCasterMechanic = MechanicMasks.Stealth;

            Assert.That(SpellCaster.Validate(caster, sabotage, target), Is.EqualTo(CastResult.CasterStateRequired));
            // Der Cast-Beginn beendet Stealth; die Aufloesung darf daran nicht scheitern.
            Assert.That(SpellCaster.ValidateRelease(caster, sabotage, target), Is.EqualTo(CastResult.Success));

            caster.Auras.ApplyAuraFromSpell(caster, MechanicsTestSpells.Stealth(0), 1);
            Assert.That(SpellCaster.Validate(caster, sabotage, target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void ARequiredTargetMechanicIsAMask()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = 2 };
            SpellTemplate kidneyShot = HostileSpell(957);
            kidneyShot.RequiredTargetMechanic = MechanicMasks.Incapacitated;

            Assert.That(SpellCaster.Validate(caster, kidneyShot, target), Is.EqualTo(CastResult.TargetStateRequired));

            target.Auras.ApplyAuraFromSpell(caster, MechanicsTestSpells.MechanicDebuff(958, Mechanic.Incapacitated), 1);
            Assert.That(SpellCaster.Validate(caster, kidneyShot, target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void TheFailureMessageNamesTheRequirement()
        {
            Assert.That(
                CastResultStrings.Get(CastResult.TargetAuraRequired, Shipped(ExplosiveArrowEntry)),
                Is.EqualTo("Target requires Flame Arrow."));
            Assert.That(
                CastResultStrings.Get(CastResult.TargetStateRequired, Shipped(KidneyShotEntry)),
                Is.EqualTo("Target must be incapacitated."));
            Assert.That(CastResultStrings.Get(CastResult.OutOfRange, Shipped(KidneyShotEntry)), Is.EqualTo("Out of range."));
        }

        [Test]
        public void ShippedRequirementsPointAtSpellsAndKnownMechanics()
        {
            int withRequirement = 0;
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                if (spell.RequiredCasterAura > 0)
                {
                    withRequirement++;
                    Assert.That(SpellCatalogLoader.GetTemplateOrNull(spell.RequiredCasterAura), Is.Not.Null, spell.Name);
                }
                if (spell.RequiredTargetAura > 0)
                {
                    withRequirement++;
                    Assert.That(SpellCatalogLoader.GetTemplateOrNull(spell.RequiredTargetAura), Is.Not.Null, spell.Name);
                }
                if (spell.RequiredCasterMechanic != 0)
                {
                    withRequirement++;
                    Assert.That(spell.RequiredCasterMechanic, Is.EqualTo(MechanicMasks.Stealth), spell.Name);
                }
                if (spell.RequiredTargetMechanic != 0)
                {
                    withRequirement++;
                    Assert.That(spell.RequiredTargetMechanic, Is.EqualTo(MechanicMasks.Incapacitated), spell.Name);
                }
            }
            Assert.That(withRequirement, Is.EqualTo(4));
        }

        // ---- Absorb shield -------------------------------------------------------------------

        [Test]
        public void AShieldAbsorbsFromOneRemainingPoolUntilItIsEmpty()
        {
            RuleTestUnit holder = new();
            holder.Auras.ApplyAuraFromSpell(holder, Shield(amount: 100, schoolMask: AllSchoolsMask, maxStacks: 1), 1);

            Assert.That(holder.Auras.ConsumeAbsorbShield(30), Is.EqualTo(30));
            Assert.That(holder.Auras.Count, Is.EqualTo(1));
            Assert.That(holder.Auras.ConsumeAbsorbShield(100), Is.EqualTo(70));
            Assert.That(holder.Auras.Count, Is.EqualTo(0));
        }

        [Test]
        public void AStackedShieldKeepsItsStackedCapacity()
        {
            RuleTestUnit holder = new();
            SpellTemplate shield = Shield(amount: 100, schoolMask: AllSchoolsMask, maxStacks: 3);
            holder.Auras.ApplyAuraFromSpell(holder, shield, 1);
            holder.Auras.ApplyAuraFromSpell(holder, shield, 1);

            Assert.That(holder.Auras.ConsumeAbsorbShield(150), Is.EqualTo(150));
            Assert.That(holder.Auras.Count, Is.EqualTo(1), "50 of 200 left");
            Assert.That(holder.Auras.ConsumeAbsorbShield(60), Is.EqualTo(50));
            Assert.That(holder.Auras.Count, Is.EqualTo(0));
        }

        [Test]
        public void ReapplyingAShieldRefillsIt()
        {
            RuleTestUnit holder = new();
            SpellTemplate shield = Shield(amount: 100, schoolMask: AllSchoolsMask, maxStacks: 1);
            holder.Auras.ApplyAuraFromSpell(holder, shield, 1);
            holder.Auras.ConsumeAbsorbShield(80);

            holder.Auras.ApplyAuraFromSpell(holder, shield, 1);

            Assert.That(holder.Auras.ConsumeAbsorbShield(100), Is.EqualTo(100));
        }

        [Test]
        public void AShieldOnlyAbsorbsTheSchoolsOfItsMask()
        {
            RuleTestUnit holder = new();
            long physicalOnly = SpellSchools.MaskOf(SpellSchool.Physical);
            holder.Auras.ApplyAuraFromSpell(holder, Shield(amount: 100, schoolMask: physicalOnly, maxStacks: 1), 1);

            Assert.That(holder.Auras.ConsumeAbsorbShield(40, SpellSchool.Fire), Is.EqualTo(0));
            Assert.That(holder.Auras.ConsumeAbsorbShield(40, SpellSchool.Physical), Is.EqualTo(40));
        }

        // ---- Schools ---------------------------------------------------------------------------

        [Test]
        public void SchoolMasksFollowTheData()
        {
            Assert.That(SpellSchools.MaskOf(SpellSchool.Physical), Is.EqualTo(1));
            Assert.That(SpellSchools.MaskOf(SpellSchool.Fire), Is.EqualTo(4));
            Assert.That(SpellSchools.MaskOf(SpellSchool.Holy), Is.EqualTo(16));
            Assert.That(SpellSchools.MaskOf(SpellSchool.None), Is.EqualTo(1), "unset counts as physical");
            // Netherverse 15: "Immune to all but the light".
            Assert.That(SpellSchools.MaskCovers(15, SpellSchool.Shadow), Is.True);
            Assert.That(SpellSchools.MaskCovers(15, SpellSchool.Holy), Is.False);
            Assert.That(SpellSchools.MaskCovers(0, SpellSchool.Holy), Is.True);
        }

        [Test]
        public void ShippedSchoolsMatchTheirTooltips()
        {
            Assert.That(Shipped(29).MagicRollSchool, Is.EqualTo(SpellSchool.Fire), "Fireball");
            Assert.That(Shipped(30).MagicRollSchool, Is.EqualTo(SpellSchool.Frost), "Ice Blast");
            Assert.That(Shipped(233).MagicRollSchool, Is.EqualTo(SpellSchool.Shadow), "Shadow Bolt");
            Assert.That(Shipped(9).MagicRollSchool, Is.EqualTo(SpellSchool.Holy), "Holy Wrath");
            Assert.That(Shipped(81).MagicRollSchool, Is.EqualTo(SpellSchool.Physical), "Melee Swing");
        }

        [Test]
        public void WeaponDamageTakesItsSchoolFromData1()
        {
            SpellTemplate divineStrike = Shipped(6);
            SpellTemplate flameArrow = Shipped(FlameArrowEntry);

            Assert.That(SpellSchools.OfDamageEffect(divineStrike, divineStrike.GetEffect(1)), Is.EqualTo(SpellSchool.Holy));
            Assert.That(SpellSchools.OfDamageEffect(flameArrow, flameArrow.GetEffect(1)), Is.EqualTo(SpellSchool.Fire));
            Assert.That(SpellEffectValueRules.UsesRangedWeapon(flameArrow, flameArrow.GetEffect(1)), Is.True);
            Assert.That(SpellEffectValueRules.UsesRangedWeapon(divineStrike, divineStrike.GetEffect(1)), Is.False);
        }

        [Test]
        public void WeaponDamageOfAMagicSchoolIsMitigatedByResistance()
        {
            RuleTestUnit attacker = new() { BaseWeaponDamage = 100 };
            RuleTestUnit armored = new() { Armor = 100000 };
            RuleTestUnit resistant = new() { ResistHoly = 100 };
            AttackFlags sure = AttackFlags.CantMiss | AttackFlags.CantDodge | AttackFlags.CantParry
                | AttackFlags.CantBlock | AttackFlags.CantCrit;

            DamageInfo vsArmor = CombatFormulas.CalculateSpellDamage(
                attacker, armored, 100, isMagical: true, resistValue: 0, weaponPercent: true, flags: sure, variance: 0f);
            DamageInfo vsResist = CombatFormulas.CalculateSpellDamage(
                attacker, resistant, 100, isMagical: true, resistValue: 100, weaponPercent: true, flags: sure, variance: 0f);

            Assert.That(vsArmor.FinalDamage, Is.EqualTo(100), "armor does not reduce holy weapon damage");
            Assert.That(vsResist.FinalDamage, Is.EqualTo(50), "100 resistance halves it");
        }

        // ---- Damage and heal modifiers -------------------------------------------------------------

        [Test]
        public void DamageDealtModifierOnlyCountsForItsSchools()
        {
            RuleTestUnit unit = new();
            unit.Auras.ApplyAuraFromSpell(unit, DamageDealtBuff(959, SpellSchools.MaskOf(SpellSchool.Fire), 9), 1);
            unit.Auras.ApplyAuraFromSpell(unit, DamageDealtBuff(960, 0, 2), 1);

            Assert.That(unit.Auras.GetDamageDealtPctMod(SpellSchool.Fire), Is.EqualTo(11));
            Assert.That(unit.Auras.GetDamageDealtPctMod(SpellSchool.Frost), Is.EqualTo(2));
            Assert.That(unit.GetDamageDealtPctMod((int)SpellSchool.Fire), Is.EqualTo(11));
        }

        [Test]
        public void PercentHealIsChangedByTheHealingReceivedOfTheTarget()
        {
            RuleTestUnit target = new() { MaxHealth = 1000, Health = 500 };
            target.Auras.ApplyAuraFromSpell(target, HealingReceivedDebuff(961, -50), 1);
            SpellTemplate prayer = new()
            {
                Entry = 965,
                Effect1 = SpellEffect.HealPct,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = 40,
            };

            SpellExecutor.ApplyAllEffectsAtImpact(target, prayer, target, CastDestination.None);

            Assert.That(target.Healed, Is.EqualTo(200));
        }

        [Test]
        public void APeriodicHealTickIsChangedByHealingReceived()
        {
            RuleTestUnit target = new() { MaxHealth = 1000, Health = 500 };
            target.Auras.ApplyAuraFromSpell(target, HealOverTime(962, perTick: 10), 1);
            target.Auras.ApplyAuraFromSpell(target, HealingReceivedDebuff(961, -50), 1);

            target.Auras.Update(1000);

            Assert.That(target.Healed, Is.EqualTo(5));
        }

        [Test]
        public void APeriodicAuraTicksOnItsLastMillisecond()
        {
            RuleTestUnit target = new() { MaxHealth = 1000, Health = 500 };
            target.Auras.ApplyAuraFromSpell(target, HealOverTime(962, perTick: 10), 1);

            for (int frame = 0; frame < 8; frame++)
            {
                target.Auras.Update(400);
            }

            Assert.That(target.Healed, Is.EqualTo(30), "three ticks in 3000 ms");
            Assert.That(target.Auras.Count, Is.EqualTo(0));
        }

        // ---- Replicated aura values ------------------------------------------------------------------

        [Test]
        public void ASnapshotReturnsTheServerValueOfEachActiveSlot()
        {
            int[] values = { 99, 7, 9 };
            UnitStats.AuraSnapshot snapshot = new(
                spellEntry: 1, stacks: 1, isPositive: true, remainingMs: 0, maxDurationMs: 0, receivedAt: 0f,
                casterGuid: 0UL, effectSlotMask: 0b101, effectValues: values, effectValueStart: 1);

            Assert.That(snapshot.EffectCount, Is.EqualTo(2));
            Assert.That(snapshot.TryGetEffectValue(1, out int first), Is.True);
            Assert.That(first, Is.EqualTo(7));
            Assert.That(snapshot.TryGetEffectValue(3, out int third), Is.True);
            Assert.That(third, Is.EqualTo(9));
            Assert.That(snapshot.TryGetEffectValue(2, out _), Is.False);
        }

        // ---- Executable effects ------------------------------------------------------------------------

        [Test]
        public void EveryListedEffectHasAHandlerAndNoOtherEffectHasOne()
        {
            foreach (SpellEffect effect in Enum.GetValues(typeof(SpellEffect)))
            {
                Assert.That(
                    SpellEffectHandlers.Find(effect) != null,
                    Is.EqualTo(SpellEffectSupport.IsSupported(effect)),
                    effect.ToString());
            }
            Assert.That(SpellEffectSupport.IsSupported(SpellEffect.None), Is.False);
        }

        [Test]
        public void ASpellWithoutExecutableEffectIsRejectedBeforeCosts()
        {
            RuleTestUnit caster = new() { Mana = 0 };
            SpellTemplate illusionGate = new()
            {
                Entry = 963,
                ManaFormula = "50",
                Effect1 = SpellEffect.SummonObject,
                Effect1TargetType = SpellTargetType.UnitCaster,
            };

            Assert.That(SpellEffectSupport.HasSupportedEffect(illusionGate), Is.False);
            Assert.That(SpellEffectSupport.HasSupportedEffect(new SpellTemplate { Entry = 964 }), Is.False);
            Assert.That(SpellCaster.Validate(caster, illusionGate, caster), Is.EqualTo(CastResult.NotAvailableYet));
            Assert.That(SpellExecutor.Execute(caster, illusionGate, caster).Result, Is.EqualTo(CastResult.NotAvailableYet));
        }

        [Test]
        public void TheSpellbookHidesExactlyTheAbilitiesWithoutExecutableEffect()
        {
            List<int> hidden = new();
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                if (spell.IsPlayerAbility && !SpellEffectSupport.HasSupportedEffect(spell))
                {
                    hidden.Add(spell.Entry);
                }
            }

            // Illusion Gate, Crit Dummy, Loot Sparkle, Loot, Quest Ready, Quest Done, Shatter Gems.
            Assert.That(hidden, Is.EquivalentTo(new[] { 34, 83, 84, 85, 86, 87, 326 }));
        }

        // ---- Helpers --------------------------------------------------------------------------------------

        private SpellEffectTotals m_Totals;

        private static SpellTemplate Shipped(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);
            Assert.That(spell, Is.Not.Null, $"spell {entry} in spells/_templates.json");
            return spell;
        }

        private static SpellTemplate Damage(int school, int baseValue, int variancePercent, string formula)
        {
            return new SpellTemplate
            {
                Entry = 970,
                MagicRollSchool = (SpellSchool)school,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = school,
                Effect1Data2 = baseValue,
                Effect1Data3 = variancePercent,
                Effect1ScaleFormula = formula,
            };
        }

        private static SpellTemplate HostileSpell(int entry)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)SpellSchool.Fire,
                Effect1Data2 = 10,
            };
        }

        private static SpellTemplate Debuff(int entry)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Duration = 4000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.ModifyDamageReceivedPct,
                Effect1Data2 = SpellSchools.MaskOf(SpellSchool.Fire),
                Effect1Data3 = 19,
            };
        }

        private static SpellTemplate Shield(int amount, long schoolMask, int maxStacks)
        {
            return new SpellTemplate
            {
                Entry = 971,
                Duration = 25000,
                StackAmount = maxStacks,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.AbsorbDamage,
                Effect1Data2 = amount,
                Effect1Data3 = schoolMask,
                Effect1Positive = 1,
            };
        }

        private static SpellTemplate DamageDealtBuff(int entry, long schoolMask, int percent)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyDamageDealtPct,
                Effect1Data2 = schoolMask,
                Effect1Data3 = percent,
                Effect1Positive = 1,
            };
        }

        private static SpellTemplate HealingReceivedDebuff(int entry, int percent)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyHealingRecvPct,
                Effect1Data2 = percent,
            };
        }

        private static SpellTemplate HealOverTime(int entry, int perTick)
        {
            return new SpellTemplate
            {
                Entry = entry,
                Duration = 3000,
                Interval = 1000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.PeriodicHeal,
                Effect1Data2 = perTick,
                Effect1Positive = 1,
            };
        }

        /// <summary>Combat unit with settable stats that records heals and threat and reads its modifiers from its auras.</summary>
        internal sealed class RuleTestUnit : ICombatUnit, IUnitStats
        {
            public RuleTestUnit()
            {
                AuraManager auras = new();
                auras.SetOwner(this);
                Auras = auras;
            }

            /// <summary>Spell rank reported for every spell.</summary>
            public int Rank { get; set; } = SpellRankRules.DefaultRank;

            /// <summary>Entry of the spell that is this unit's free basic attack.</summary>
            public int FreeBasicAttackEntry { get; set; }

            /// <summary>Sum of all heals received.</summary>
            public int Healed { get; private set; }

            /// <summary>Sum of all threat added to this unit.</summary>
            public int ThreatReceived { get; private set; }

            public int Level { get; set; } = 1;
            public int Strength { get; set; }
            public int Intelligence { get; set; }
            public int Willpower { get; set; }
            public int Courage { get; set; }
            public int Armor { get; set; }
            public int ResistFrost { get; set; }
            public int ResistFire { get; set; }
            public int ResistShadow { get; set; }
            public int ResistHoly { get; set; }
            public int BaseWeaponDamage { get; set; } = 10;
            public int CurrentHp => Health;
            public int MaxHp => MaxHealth;
            public float HitRadius => 0.2f;
            public bool HasWeapon => false;
            public int HealingReceivedPctMod => Auras.GetAuraModifierTotal(AuraType.ModifyHealingRecvPct);
            public int GetDamageDealtPctMod(int schoolIndex) => Auras.GetDamageDealtPctMod(SpellSchools.FromIndex(schoolIndex));

            public ulong Guid => 0UL;
            public int Health { get; set; } = 100;
            public int MaxHealth { get; set; } = 100;
            public int Mana { get; set; } = 100;
            public int MaxMana { get; set; } = 100;
            public Vector3 Position => Vector3.zero;
            public Vector3 Forward => Vector3.down;
            public bool IsStunned => Auras.IsStunned;
            public bool IsSilenced => Auras.IsSilenced;
            public bool IsRooted => Auras.IsRooted;
            public bool IsDead => Health <= 0;
            public int MechanicMask => Auras.MechanicMask;
            public bool IsPlayer => false;
            public int FactionId { get; set; } = 1;
            public AuraManager Auras { get; }
            public CooldownManager Cooldowns => null;
            public IUnitStats Stats => this;
            public bool IsImpulseActive => false;

            public int GetSpellRank(int spellEntry) => Rank;
            public bool IsFreeBasicAttack(int spellEntry) => spellEntry == FreeBasicAttackEntry;
            public void TakeDamage(int amount, ICombatUnit attacker) { }
            public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker) { }
            public void Heal(int amount, ICombatUnit source) => Healed += amount;
            public bool ServerRevive(int health, int mana) => false;
            public void SetMana(int amount) => Mana = amount;
            public void ServerTeleportTo(Vector3 position) { }
            public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
            public void RegisterImpulseCompletion(Action onComplete) { }
            public void ServerInterruptCast() { }
            public void AddIncomingThreat(ICombatUnit source, int amount) => ThreatReceived += amount;
        }
    }
}
