using System.Text;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Spells.Projectiles;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using UnityEngine;
using RuleTestUnit = Riftstorm.Tests.SpellRuleTests.RuleTestUnit;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Spell rules checked against the shipped rows of <c>spells/_templates.json</c>: effect values,
    /// cast requirements, school numbering and masks, plus the ground-target clamp and the wall
    /// rule of a projectile at launch.
    /// </summary>
    public sealed class SpellDataRuleTests
    {
        private const int FireballEntry = 29;
        private const int ChainsOfIceEntry = 31;
        private const int IceShardEntry = 32;
        private const int DeepFreezeEntry = 33;
        private const int ExplosiveArrowEntry = 47;
        private const int MultiShotEntry = 49;
        private const int SabotageEntry = 50;
        private const int FlameArrowEntry = 57;
        private const int KidneyShotEntry = 58;
        private const int ShootBowEntry = 276;
        private const int GreaterHealPlusOneEntry = 333;
        private const int NetherverseEntry = 401;
        private const int HostileFaction = 2;

        private static readonly SpellSchool[] s_DataSchools =
        {
            SpellSchool.Physical, SpellSchool.Frost, SpellSchool.Fire, SpellSchool.Shadow, SpellSchool.Holy,
        };

        // ---- Effect values of shipped rows ----------------------------------------------------

        [Test]
        public void FireballIsItsFormulaAndLeavesItsData2Unused()
        {
            RuleTestUnit caster = new() { Intelligence = 40, Courage = 20, Level = 10 };
            SpellTemplateEffect fireball = Shipped(FireballEntry).GetEffect(1);

            // splvl + ((INT + CUR / 2) * 110) / (105 - splvl * 5) = 1 + 5500 / 100
            Assert.That(SpellUtils.CalculateEffectValue(fireball, caster), Is.EqualTo(56));
            Assert.That(SpellEffectValueRules.BaseValue(fireball), Is.EqualTo(6));
            Assert.That(SpellEffectValueRules.VariancePercent(fireball), Is.EqualTo(8));
        }

        [Test]
        public void GreaterHealPlusOneHealsItsData1WithFivePercentVariance()
        {
            SpellTemplateEffect heal = Shipped(GreaterHealPlusOneEntry).GetEffect(1);

            Assert.That(SpellEffectValueRules.BaseField(heal), Is.EqualTo(EffectDataField.Data1));
            Assert.That(SpellUtils.CalculateEffectValue(heal, new RuleTestUnit { Level = 30 }), Is.EqualTo(200000));
            Assert.That(SpellEffectValueRules.VariancePercent(heal), Is.EqualTo(5));
        }

        [Test]
        public void MultiShotArrowsLeaveOneAfterTheOther()
        {
            Assert.That(SpellExecutor.TriggerIntervalMs(Shipped(MultiShotEntry).GetEffect(1)), Is.EqualTo(150));

            SpellTemplate tooSlow = new() { Entry = 980, Effect1 = SpellEffect.TriggerSpell, Effect1Data3 = 99999 };
            SpellTemplate negative = new() { Entry = 981, Effect1 = SpellEffect.TriggerSpell, Effect1Data3 = -5 };
            Assert.That(SpellExecutor.TriggerIntervalMs(tooSlow.GetEffect(1)), Is.EqualTo(SpellExecutor.MaxTriggerIntervalMs));
            Assert.That(SpellExecutor.TriggerIntervalMs(negative.GetEffect(1)), Is.EqualTo(0));
        }

        // ---- Cast requirements of the four shipped rows ------------------------------------------

        [Test]
        public void IceShardNeedsChainsOfIceOnTheTarget()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = HostileFaction };

            Assert.That(SpellCaster.Validate(caster, Shipped(IceShardEntry), target), Is.EqualTo(CastResult.TargetAuraRequired));

            ApplyAuras(caster, target, Shipped(ChainsOfIceEntry));
            Assert.That(SpellCaster.Validate(caster, Shipped(IceShardEntry), target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void ExplosiveArrowNeedsFlameArrowOnTheTarget()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = HostileFaction };

            Assert.That(
                SpellCaster.Validate(caster, Shipped(ExplosiveArrowEntry), target), Is.EqualTo(CastResult.TargetAuraRequired));

            ApplyAuras(caster, target, Shipped(FlameArrowEntry));
            Assert.That(SpellCaster.Validate(caster, Shipped(ExplosiveArrowEntry), target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void SabotageNeedsAStealthedCaster()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = HostileFaction };

            Assert.That(SpellCaster.Validate(caster, Shipped(SabotageEntry), target), Is.EqualTo(CastResult.CasterStateRequired));

            caster.Auras.ApplyAuraFromSpell(caster, MechanicsTestSpells.Stealth(0), 1);
            Assert.That(SpellCaster.Validate(caster, Shipped(SabotageEntry), target), Is.EqualTo(CastResult.Success));
        }

        [Test]
        public void KidneyShotNeedsAnIncapacitatedTarget()
        {
            RuleTestUnit caster = new();
            RuleTestUnit target = new() { FactionId = HostileFaction };

            Assert.That(SpellCaster.Validate(caster, Shipped(KidneyShotEntry), target), Is.EqualTo(CastResult.TargetStateRequired));

            ApplyAuras(caster, target, Shipped(SabotageEntry));
            Assert.That(SpellCaster.Validate(caster, Shipped(KidneyShotEntry), target), Is.EqualTo(CastResult.Success));
        }

        // ---- School numbering and masks ------------------------------------------------------------

        [TestCase(233, AuraType.ModifyDamageReceivedPct, 30, "Frost Fire Shadow Holy", TestName = "ShadowBoltMask30IsAllMagic")]
        [TestCase(21, AuraType.ModifyDamageDealtPct, 30, "Frost Fire Shadow Holy", TestName = "MagicalAmplificationMask30IsAllMagic")]
        [TestCase(33, AuraType.SchoolImmunity, 31, "Physical Frost Fire Shadow Holy", TestName = "DeepFreezeMask31IsEverySchool")]
        [TestCase(8, AuraType.SchoolImmunity, 127, "Physical Frost Fire Shadow Holy", TestName = "DivineProtectionMask127IsEverySchool")]
        [TestCase(401, AuraType.SchoolImmunity, 15, "Physical Frost Fire Shadow", TestName = "NetherverseMask15IsAllButHoly")]
        [TestCase(57, AuraType.ModifyDamageReceivedPct, 4, "Fire", TestName = "FlameArrowMask4IsFire")]
        [TestCase(7, AuraType.ModifyDamageReceivedPct, 1, "Physical", TestName = "FortificationMask1IsPhysical")]
        public void ShippedSchoolMaskCoversTheSchoolsOfItsTooltip(int entry, AuraType auraType, long mask, string covered)
        {
            SpellTemplateEffect effect = FindAura(Shipped(entry), auraType);

            Assert.That(SpellUtils.GetAuraMiscValue(effect), Is.EqualTo(mask));
            Assert.That(CoveredSchools(mask), Is.EqualTo(covered));
        }

        [Test]
        public void AnImmunityAgainstEverySchoolIncludesHolyAndNetherverseLeavesItOpen()
        {
            RuleTestUnit frozen = new();
            RuleTestUnit nether = new();
            ApplyAuras(frozen, frozen, Shipped(DeepFreezeEntry));
            ApplyAuras(nether, nether, Shipped(NetherverseEntry));

            foreach (SpellSchool school in s_DataSchools)
            {
                Assert.That(frozen.Auras.HasSchoolImmunity(school), Is.True, school.ToString());
            }
            Assert.That(nether.Auras.HasSchoolImmunity(SpellSchool.Shadow), Is.True);
            Assert.That(nether.Auras.HasSchoolImmunity(SpellSchool.Holy), Is.False);
        }

        [Test]
        public void EachSchoolIsReducedByItsOwnResistance()
        {
            RuleTestUnit victim = new() { ResistFrost = 1, ResistFire = 2, ResistShadow = 3, ResistHoly = 4 };

            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Frost), Is.EqualTo(1));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Fire), Is.EqualTo(2));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Shadow), Is.EqualTo(3));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Holy), Is.EqualTo(4));
            Assert.That(SpellSchools.ResistOf(victim, SpellSchool.Physical), Is.EqualTo(0));
        }

        [Test]
        public void ASchoolIndexIsTheDataValueAndUnknownValuesArePhysical()
        {
            Assert.That(SpellSchools.FromIndex(2), Is.EqualTo(SpellSchool.Frost));
            Assert.That(SpellSchools.FromIndex(3), Is.EqualTo(SpellSchool.Fire));
            Assert.That(SpellSchools.FromIndex(4), Is.EqualTo(SpellSchool.Shadow));
            Assert.That(SpellSchools.FromIndex(5), Is.EqualTo(SpellSchool.Holy));
            Assert.That(SpellSchools.FromIndex(0), Is.EqualTo(SpellSchool.Physical));
            Assert.That(SpellSchools.FromIndex(6), Is.EqualTo(SpellSchool.Physical));
            Assert.That(SpellSchools.IsMagical(SpellSchool.None), Is.False);
        }

        [Test]
        public void ADamageEffectWithoutAnySchoolIsPhysical()
        {
            SpellTemplate unset = new() { Entry = 982, Effect1 = SpellEffect.SchoolDamage, Effect1Data2 = 10 };
            SpellTemplate shootBow = Shipped(ShootBowEntry);

            Assert.That(SpellSchools.OfDamageEffect(unset, unset.GetEffect(1)), Is.EqualTo(SpellSchool.Physical));
            Assert.That(shootBow.MagicRollSchool, Is.EqualTo(SpellSchool.None));
            Assert.That(SpellSchools.OfDamageEffect(shootBow, shootBow.GetEffect(1)), Is.EqualTo(SpellSchool.Physical));
        }

        [Test]
        public void EveryShippedDamageEffectNamesOneOfTheFiveSchools()
        {
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                for (int slot = 1; slot <= spell.EffectCount; slot++)
                {
                    SpellTemplateEffect effect = spell.GetEffect(slot);
                    if (effect.Effect != SpellEffect.SchoolDamage && effect.Effect != SpellEffect.WeaponDamage) { continue; }
                    Assert.That(effect.Data1, Is.InRange(1L, 5L), $"{spell.Entry} {spell.Name} slot {slot}");
                }
            }
        }

        [Test]
        public void TheDamageRollAppliesADealtModifierOnlyToItsSchools()
        {
            RuleTestUnit attacker = new();
            attacker.Auras.ApplyAuraFromSpell(attacker, DamageDealtBuff(983, SpellSchools.MaskOf(SpellSchool.Fire), 9), 1);
            attacker.Auras.ApplyAuraFromSpell(attacker, DamageDealtBuff(984, 0, 2), 1);

            Assert.That(CombatFormulas.ApplyDamageAuraModifiers(100, attacker, null, (int)SpellSchool.Fire), Is.EqualTo(111));
            Assert.That(CombatFormulas.ApplyDamageAuraModifiers(100, attacker, null, (int)SpellSchool.Frost), Is.EqualTo(102));
            Assert.That(CombatFormulas.ApplyDamageAuraModifiers(100, attacker, null, 0), Is.EqualTo(102), "index 0 is physical");
        }

        // ---- Ground target and projectile launch -----------------------------------------------------

        [Test]
        public void TheResultNamesTheGroundPointClampedToTheSpellRange()
        {
            RuleTestUnit caster = new();
            SpellTemplate spell = MechanicsTestSpells.SelfSpell(0);
            spell.Range = 640f;

            SpellExecutionResult near = SpellExecutor.Execute(caster, spell, caster, CastDestination.At(new Vector3(1f, 0f, 0f)));
            SpellExecutionResult far = SpellExecutor.Execute(caster, spell, caster, CastDestination.At(new Vector3(500f, 0f, 0f)));

            Assert.That(near.Destination.Position.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(far.Result, Is.EqualTo(CastResult.Success));
            Assert.That(
                CellMapSpace.CellDistance(far.Destination.Position), Is.EqualTo(SpellUtils.RangeToCells(640f)).Within(0.01f));
        }

        [Test]
        public void AProjectileTouchingAWallAtLaunchOnlyStopsWhenItFliesIntoIt()
        {
            GameObject wall = new("Wall") { layer = Riftstorm.Game.Movement.WorldCollision2D.ObstacleLayer };
            try
            {
                wall.AddComponent<BoxCollider2D>().size = Vector2.one;
                Physics2D.SyncTransforms();
                Vector3 touching = new(0.5f + ServerProjectile.ObstacleRadius, 0f, 0f);

                Assert.That(ServerProjectile.IsFlightPathClear(touching, new Vector3(3f, 0f, 0f)), Is.True, "away");
                Assert.That(ServerProjectile.IsFlightPathClear(touching, touching + Vector3.up * 0.4f), Is.True, "along");
                Assert.That(ServerProjectile.IsFlightPathClear(touching, new Vector3(-3f, 0f, 0f)), Is.False, "into");
                Assert.That(
                    ServerProjectile.IsFlightPathClear(new Vector3(3f, 0f, 0f), new Vector3(-3f, 0f, 0f)), Is.False, "through");
                Assert.That(ServerProjectile.IsFlightPathClear(Vector3.zero, new Vector3(3f, 0f, 0f)), Is.False, "inside");
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }

        // ---- Helpers ---------------------------------------------------------------------------------

        private static SpellTemplate Shipped(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);
            Assert.That(spell, Is.Not.Null, $"spell {entry} in spells/_templates.json");
            return spell;
        }

        /// <summary>Applies every aura slot of <paramref name="spell"/> to <paramref name="target"/>.</summary>
        private static void ApplyAuras(ICombatUnit caster, ICombatUnit target, SpellTemplate spell)
        {
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                if (AuraFactory.IsApplyAuraEffect(spell.GetEffect(slot).Effect))
                {
                    target.Auras.ApplyAuraFromSpell(caster, spell, slot);
                }
            }
            Assert.That(target.Auras.HasAura(spell.Entry), Is.True, $"aura of {spell.Name}");
        }

        private static SpellTemplateEffect FindAura(SpellTemplate spell, AuraType auraType)
        {
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (AuraFactory.IsApplyAuraEffect(effect.Effect) && (AuraType)effect.Data1 == auraType)
                {
                    return effect;
                }
            }
            Assert.Fail($"{spell.Name} has no {auraType} aura");
            return default;
        }

        /// <summary>Names of the schools <paramref name="mask"/> covers, in data order.</summary>
        private static string CoveredSchools(long mask)
        {
            StringBuilder covered = new();
            foreach (SpellSchool school in s_DataSchools)
            {
                if (!SpellSchools.MaskCovers(mask, school)) { continue; }
                if (covered.Length > 0) { covered.Append(' '); }
                covered.Append(school);
            }
            return covered.ToString();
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
    }
}
