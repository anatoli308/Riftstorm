using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Pvp;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Who may harm or help whom (<see cref="CombatRelations"/>) and what a hardcore death takes.</summary>
    public sealed class PvpCombatTests
    {
        private const int PlayerFaction = (int)UnitFaction.PlayerDefault;
        private const int HostileFaction = (int)UnitFaction.Hostile;

        private static Unit Player(bool flagged = false, bool inCombat = false)
        {
            return new Unit { IsPlayer = true, FactionId = PlayerFaction, IsPvpFlagged = flagged, IsInCombat = inCombat };
        }

        private static Unit Npc(int faction = HostileFaction) => new() { FactionId = faction };

        private static SpellTemplate Spell(SpellEffect effect, SpellTargetType targetType, bool positive, int radius = 0)
        {
            return new SpellTemplate
            {
                Entry = 990,
                Effect1 = effect,
                Effect1TargetType = targetType,
                Effect1Positive = positive ? 1 : 0,
                Effect1Radius = radius,
            };
        }

        private static SpellTemplateEffect Slot(SpellEffect effect, SpellTargetType targetType, bool positive)
        {
            return Spell(effect, targetType, positive).GetEffect(1);
        }

        [Test]
        public void NpcAndPlayerRelationsFollowTheFactionAsBefore()
        {
            Unit npc = Npc();
            Unit otherNpc = Npc();
            Unit friendlyNpc = Npc(PlayerFaction);

            foreach (bool flagged in new[] { false, true })
            {
                Unit player = Player(flagged);
                Assert.That(CombatRelations.MayHarm(npc, player), Is.True);
                Assert.That(CombatRelations.MayHarm(player, npc), Is.True);
                Assert.That(CombatRelations.MayHarmByArea(player, npc), Is.True);
                Assert.That(CombatRelations.MayHarmByArea(npc, player), Is.True);
                Assert.That(CombatRelations.IsFriendlyTarget(player, npc), Is.False);
                Assert.That(CombatRelations.IsFriendlyTarget(player, friendlyNpc), Is.True);
                Assert.That(CombatRelations.MayHarm(player, friendlyNpc), Is.False);
            }
            Assert.That(CombatRelations.MayHarm(npc, otherNpc), Is.False);
            Assert.That(CombatRelations.IsFriendlyTarget(npc, otherNpc), Is.True);
            Assert.That(CombatRelations.MayHelpByArea(npc, otherNpc), Is.True);
        }

        [Test]
        public void PlayerMayHarmOnlyFlaggedPlayersAndNeverHimself()
        {
            Unit attacker = Player();
            Unit flaggedAttacker = Player(flagged: true);

            Assert.That(CombatRelations.MayHarm(attacker, Player()), Is.False);
            Assert.That(CombatRelations.MayHarm(flaggedAttacker, Player()), Is.False, "the attacker's own flag does not matter");
            Assert.That(CombatRelations.MayHarm(attacker, Player(flagged: true)), Is.True);
            Assert.That(CombatRelations.MayHarm(flaggedAttacker, flaggedAttacker), Is.False);
        }

        [Test]
        public void PlayersStayValidFriendlyTargetsWhetherFlaggedOrNot()
        {
            Unit healer = Player();

            Assert.That(CombatRelations.IsFriendlyTarget(healer, Player()), Is.True);
            Assert.That(CombatRelations.IsFriendlyTarget(healer, Player(flagged: true)), Is.True);
            Assert.That(CombatRelations.IsFriendlyTarget(healer, healer), Is.True);
        }

        [Test]
        public void HostileAreaOfAnUnflaggedCasterIgnoresPlayersAndStillHitsNpcs()
        {
            Unit unflagged = Player();
            Unit flagged = Player(flagged: true);

            Assert.That(CombatRelations.MayHarmByArea(unflagged, Player(flagged: true)), Is.False);
            Assert.That(CombatRelations.MayHarmByArea(unflagged, Npc()), Is.True);
            Assert.That(CombatRelations.MayHarmByArea(flagged, Player(flagged: true)), Is.True);
            Assert.That(CombatRelations.MayHarmByArea(flagged, Player()), Is.False);
            Assert.That(CombatRelations.MayHarmByArea(flagged, flagged), Is.False);
        }

        [Test]
        public void BeneficialAreaOfAnUnflaggedCasterSkipsFlaggedPlayersInCombat()
        {
            Unit unflagged = Player();

            Assert.That(CombatRelations.MayHelpByArea(unflagged, Player(flagged: true, inCombat: true)), Is.False);
            Assert.That(CombatRelations.MayHelpByArea(unflagged, Player(flagged: true)), Is.True);
            Assert.That(CombatRelations.MayHelpByArea(unflagged, Player()), Is.True);
            Assert.That(CombatRelations.MayHelpByArea(unflagged, unflagged), Is.True);
            Assert.That(CombatRelations.MayHelpByArea(Player(flagged: true), Player(flagged: true, inCombat: true)), Is.True);
            Assert.That(CombatRelations.MayHelpByArea(unflagged, Npc()), Is.False);
        }

        [Test]
        public void AttackOnAFlaggedPlayerLandsAndFlagsTheAttacker()
        {
            Unit attacker = Player();
            SpellTemplateEffect damage = Slot(SpellEffect.ApplyAura, SpellTargetType.UnitHostile, positive: false);

            bool admitted = CombatRelations.ServerAdmitEffect(attacker, Player(flagged: true), damage);

            Assert.That(admitted, Is.True);
            Assert.That(attacker.PvpActions, Is.EqualTo(1));
        }

        [Test]
        public void AttackOnAnUnflaggedPlayerIsSkippedAndFlagsNobody()
        {
            Unit attacker = Player(flagged: true);
            SpellTemplateEffect damage = Slot(SpellEffect.ApplyAura, SpellTargetType.UnitAreaSrcHostile, positive: false);

            bool admitted = CombatRelations.ServerAdmitEffect(attacker, Player(), damage);

            Assert.That(admitted, Is.False);
            Assert.That(attacker.PvpActions, Is.EqualTo(0));
        }

        [Test]
        public void HelpFlagsTheHelperOnlyForAFlaggedPlayerInCombat()
        {
            SpellTemplateEffect heal = Slot(SpellEffect.Heal, SpellTargetType.UnitFriendly, positive: true);
            Unit helper = Player();

            Assert.That(CombatRelations.ServerAdmitEffect(helper, Player(), heal), Is.True);
            Assert.That(CombatRelations.ServerAdmitEffect(helper, Player(flagged: true), heal), Is.True);
            Assert.That(CombatRelations.ServerAdmitEffect(helper, helper, heal), Is.True);
            Assert.That(helper.PvpActions, Is.EqualTo(0));

            Assert.That(CombatRelations.ServerAdmitEffect(helper, Player(flagged: true, inCombat: true), heal), Is.True);
            Assert.That(helper.PvpActions, Is.EqualTo(1));
        }

        [Test]
        public void EffectsBetweenPlayerAndNpcNeverCountAsPvpAction()
        {
            Unit player = Player();
            Unit npc = Npc();
            SpellTemplateEffect damage = Slot(SpellEffect.ApplyAura, SpellTargetType.UnitHostile, positive: false);

            Assert.That(CombatRelations.ServerAdmitEffect(player, npc, damage), Is.True);
            Assert.That(CombatRelations.ServerAdmitEffect(npc, player, damage), Is.True);
            Assert.That(player.PvpActions + npc.PvpActions, Is.EqualTo(0));
        }

        [Test]
        public void UndirectedAttackIsRefusedOnAnUnflaggedPlayerButDispelIsNot()
        {
            Unit caster = Player();
            SpellTemplate freeze = Spell(SpellEffect.ApplyAura, SpellTargetType.UnitAny, positive: false);
            SpellTemplate dispel = Spell(SpellEffect.Dispel, SpellTargetType.UnitAny, positive: false);

            Assert.That(CombatRelations.AttacksProtectedPlayer(caster, Player(), freeze), Is.True);
            Assert.That(CombatRelations.AttacksProtectedPlayer(caster, Player(flagged: true), freeze), Is.False);
            Assert.That(CombatRelations.AttacksProtectedPlayer(caster, Npc(), freeze), Is.False);
            Assert.That(CombatRelations.AttacksProtectedPlayer(caster, Player(), dispel), Is.False);
        }

        [Test]
        public void DispelRemovesBuffsFromEnemiesAndDebuffsFromAllies()
        {
            Unit caster = Player();
            SpellTemplateEffect dispel = Slot(SpellEffect.Dispel, SpellTargetType.UnitAny, positive: false);

            Assert.That(CombatRelations.ActsHostile(caster, Npc(), dispel), Is.True);
            Assert.That(CombatRelations.ActsHostile(caster, Player(), dispel), Is.False);
            Assert.That(CombatRelations.ActsHostile(caster, caster, dispel), Is.False);
            Assert.That(CombatRelations.ActsHostile(caster, Player(flagged: true), dispel), Is.True);
            Assert.That(CombatRelations.ActsHostile(Npc(), Npc(), dispel), Is.False);
        }

        [Test]
        public void TabSelectsHostileNpcsAndFlaggedPlayersOnlyForAFlaggedPlayer()
        {
            Unit unflagged = Player();
            Unit flagged = Player(flagged: true);

            Assert.That(CombatRelations.IsTabTarget(unflagged, Npc()), Is.True);
            Assert.That(CombatRelations.IsTabTarget(unflagged, Npc((int)UnitFaction.Friendly)), Is.False);
            Assert.That(CombatRelations.IsTabTarget(unflagged, Player(flagged: true)), Is.False);
            Assert.That(CombatRelations.IsTabTarget(flagged, Player(flagged: true)), Is.True);
            Assert.That(CombatRelations.IsTabTarget(flagged, Player()), Is.False);
            Assert.That(CombatRelations.IsTabTarget(flagged, flagged), Is.False);
        }

        [Test]
        public void FriendlyOnlySpellFallsBackToTheCasterOnlyForAHostileNpc()
        {
            Unit caster = Player();
            Unit flaggedPlayer = Player(flagged: true);
            SpellTemplate heal = Spell(SpellEffect.Heal, SpellTargetType.UnitFriendly, positive: true);

            Assert.That(SpellCastTargeting.ResolvePrimaryTarget(caster, heal, Npc()), Is.SameAs(caster));
            Assert.That(SpellCastTargeting.ResolvePrimaryTarget(caster, heal, flaggedPlayer), Is.SameAs(flaggedPlayer));
            Assert.That(SpellCastTargeting.ResolvePrimaryTarget(caster, heal, null), Is.SameAs(caster));
        }

        [Test]
        public void HardcoreDeathTakesEveryStackEveryEquippedItemAndAllGold()
        {
            FakeContainer inventory = new(ItemInstance.FromTemplate(11), 5, ItemInstance.Empty, 0, ItemInstance.FromTemplate(12), 1);
            FakeContainer equipment = new(ItemInstance.FromTemplate(21), 1, ItemInstance.FromTemplate(22), 1);
            FakePurse purse = new(1234);
            List<CarriedStack> taken = new();

            int gold = HardcoreLoss.TakeEverything(new ICarriedContainer[] { inventory, equipment }, purse, taken);

            Assert.That(gold, Is.EqualTo(1234));
            Assert.That(purse.Gold, Is.EqualTo(0));
            Assert.That(taken.ConvertAll(stack => stack.Item.TemplateId), Is.EqualTo(new[] { 11, 12, 21, 22 }));
            Assert.That(taken.ConvertAll(stack => stack.Count), Is.EqualTo(new[] { 5, 1, 1, 1 }));
            Assert.That(inventory.IsEmpty && equipment.IsEmpty, Is.True, "nothing is left on the player");
        }

        [Test]
        public void HardcoreDeathKeepsGoldWithoutAPurse()
        {
            List<CarriedStack> taken = new();

            int gold = HardcoreLoss.TakeEverything(new ICarriedContainer[] { new FakeContainer() }, null, taken);

            Assert.That(gold, Is.EqualTo(0));
            Assert.That(taken, Is.Empty);
        }

        [Test]
        public void LargeDropNeverEvictsItsOwnEntries()
        {
            DropRules rules = DropRules.Default;
            const int ownDrops = 150;
            List<int> ground = new();
            for (int old = 0; old < rules.MaxItems; old++) { ground.Add(-1); }

            for (int placed = 0; placed < ownDrops; placed++)
            {
                for (int evict = GroundLootRules.EntriesToEvict(ground.Count, placed, rules); evict > 0; evict--)
                {
                    ground.RemoveAt(0);
                }
                ground.Add(placed);
            }

            Assert.That(ground.Count, Is.EqualTo(rules.MaxItems));
            Assert.That(ground.FindAll(entry => entry >= 0).Count, Is.EqualTo(ownDrops));
        }

        [Test]
        public void DropLargerThanTheCapStaysComplete()
        {
            DropRules rules = DropRules.Default;
            int ownDrops = rules.MaxItems + 100;
            int count = 0;

            for (int placed = 0; placed < ownDrops; placed++)
            {
                count += 1 - GroundLootRules.EntriesToEvict(count, placed, rules);
            }

            Assert.That(count, Is.EqualTo(ownDrops));
            Assert.That(GroundLootRules.EntriesToEvict(count, 0, rules), Is.EqualTo(101), "the next ordinary drop shrinks the ground to the cap again");
        }

        [Test]
        public void BatchEntryCarriesItsOwnLifetimeAndReservation()
        {
            GroundLootEntry unreserved = GroundLootRules.CreateEntry(
                1, Vector2.zero, ItemInstance.FromTemplate(1), 1, 0, GroundLootEntry.NoOwner, 100.0, 600.0, 0.0);
            GroundLootEntry reserved = GroundLootRules.CreateEntry(
                2, Vector2.zero, ItemInstance.FromTemplate(1), 1, 0, 7UL, 100.0, 600.0, 20.0);

            Assert.That(unreserved.ExpiresAt, Is.EqualTo(700.0));
            Assert.That(GroundLootRules.MayPickUp(unreserved, 3UL, 100.0), Is.True);
            Assert.That(GroundLootRules.MayPickUp(reserved, 3UL, 110.0), Is.False);
            Assert.That(GroundLootRules.MayPickUp(reserved, 3UL, 120.0), Is.True);
        }

        /// <summary>Combat unit with settable side, flag and combat state; counts its PvP actions.</summary>
        private sealed class Unit : ICombatUnit
        {
            public ulong Guid => 0UL;
            public int Health => 100;
            public int MaxHealth => 100;
            public int Mana => 0;
            public int MaxMana => 100;
            public int Level => 1;
            public Vector3 Position => Vector3.zero;
            public Vector3 Forward => Vector3.down;
            public bool IsStunned => false;
            public bool IsSilenced => false;
            public bool IsRooted => false;
            public bool IsDead => false;
            public bool IsInCombat { get; set; }
            public bool IsPlayer { get; set; }
            public int FactionId { get; set; }
            public bool IsPvpFlagged { get; set; }
            public AuraManager Auras => null;
            public CooldownManager Cooldowns => null;
            public IUnitStats Stats => null;
            public bool IsImpulseActive => false;

            /// <summary>Number of PvP actions noted for this unit.</summary>
            public int PvpActions { get; private set; }

            public void ServerNotePvpAction() => PvpActions++;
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

        /// <summary>Container built from (item, count) pairs.</summary>
        private sealed class FakeContainer : ICarriedContainer
        {
            private readonly List<CarriedStack> m_Slots = new();

            public FakeContainer(params object[] itemsAndCounts)
            {
                for (int index = 0; index + 1 < itemsAndCounts.Length; index += 2)
                {
                    m_Slots.Add(new CarriedStack((ItemInstance)itemsAndCounts[index], (int)itemsAndCounts[index + 1]));
                }
            }

            public int SlotCount => m_Slots.Count;

            public bool IsEmpty => m_Slots.TrueForAll(slot => slot.Count == 0);

            public bool TryTake(int slot, out CarriedStack stack)
            {
                stack = m_Slots[slot];
                m_Slots[slot] = default;
                return stack.Count > 0;
            }
        }

        private sealed class FakePurse : ICarriedGold
        {
            public FakePurse(int gold) => Gold = gold;

            public int Gold { get; private set; }

            public int TakeAll()
            {
                int gold = Gold;
                Gold = 0;
                return gold;
            }
        }
    }
}
