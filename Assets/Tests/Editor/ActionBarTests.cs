using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.ActionBar;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Action bars: loadout model and storage, slot states, item counts, registry and tooltip texts.</summary>
    public sealed class ActionBarTests
    {
        private const int Fireball = 133;
        private const int Heal = 200;
        private const int Potion = 4021;

        // ---------------------------------------------------------------- loadout model

        [Test]
        public void Loadout_HasBothBarsWithTheirSlotCounts()
        {
            Assert.AreEqual(12, ActionBarLoadout.SlotCount(ActionBarId.Bottom));
            Assert.AreEqual(12, ActionBarLoadout.SlotCount(ActionBarId.Right));
            Assert.AreEqual(24, ActionBarLoadout.TotalSlotCount);
            Assert.IsTrue(ActionBarLoadout.IsValid(ActionSlotRef.Right(11)));
            Assert.IsFalse(ActionBarLoadout.IsValid(ActionSlotRef.Bottom(12)));
            Assert.IsFalse(ActionBarLoadout.IsValid(ActionSlotRef.Right(-1)));
        }

        [Test]
        public void Loadout_SetReportsChangeAndIgnoresMissingSlots()
        {
            ActionBarLoadout loadout = new();
            Assert.IsTrue(loadout.Set(ActionSlotRef.Right(3), ActionSlotContent.Item(Potion)));
            Assert.IsFalse(loadout.Set(ActionSlotRef.Right(3), ActionSlotContent.Item(Potion)), "same content");
            Assert.IsFalse(loadout.Set(ActionSlotRef.Right(12), ActionSlotContent.Ability(Fireball)), "no such slot");
            Assert.IsTrue(loadout.Get(ActionSlotRef.Right(3)).IsItem);
            Assert.IsTrue(loadout.Get(ActionSlotRef.Right(12)).IsEmpty);
            Assert.IsTrue(ActionSlotContent.Ability(0).IsEmpty);
            Assert.IsTrue(ActionSlotContent.Item(-4).IsEmpty);
        }

        [Test]
        public void Loadout_SwapExchangesAcrossBarsAndMovesOntoAnEmptySlot()
        {
            ActionBarLoadout loadout = new();
            loadout.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(Fireball));
            loadout.Set(ActionSlotRef.Right(5), ActionSlotContent.Item(Potion));

            Assert.IsTrue(loadout.Swap(ActionSlotRef.Bottom(0), ActionSlotRef.Right(5)));
            Assert.AreEqual(ActionSlotContent.Item(Potion), loadout.Get(ActionSlotRef.Bottom(0)));
            Assert.AreEqual(ActionSlotContent.Ability(Fireball), loadout.Get(ActionSlotRef.Right(5)));

            Assert.IsTrue(loadout.Swap(ActionSlotRef.Right(5), ActionSlotRef.Right(6)), "move onto an empty slot");
            Assert.IsTrue(loadout.Get(ActionSlotRef.Right(5)).IsEmpty);
            Assert.AreEqual(ActionSlotContent.Ability(Fireball), loadout.Get(ActionSlotRef.Right(6)));

            Assert.IsFalse(loadout.Swap(ActionSlotRef.Right(6), ActionSlotRef.Right(6)), "same slot");
            Assert.IsFalse(loadout.Swap(ActionSlotRef.Right(6), ActionSlotRef.Right(40)), "no such slot");
            Assert.IsFalse(loadout.Swap(ActionSlotRef.Bottom(3), ActionSlotRef.Bottom(4)), "both empty");
        }

        [Test]
        public void Loadout_ClearingASlotLeavesTheOthers()
        {
            ActionBarLoadout loadout = new();
            loadout.Set(ActionSlotRef.Bottom(1), ActionSlotContent.Ability(Fireball));
            loadout.Set(ActionSlotRef.Bottom(2), ActionSlotContent.Ability(Heal));
            Assert.IsTrue(loadout.Set(ActionSlotRef.Bottom(1), ActionSlotContent.Empty));
            Assert.IsTrue(loadout.Get(ActionSlotRef.Bottom(1)).IsEmpty);
            Assert.AreEqual(Heal, loadout.Get(ActionSlotRef.Bottom(2)).Id);
        }

        [Test]
        public void Loadout_ClearUnknownAbilitiesKeepsKnownOnesAndItems()
        {
            ActionBarLoadout loadout = new();
            loadout.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(Fireball));
            loadout.Set(ActionSlotRef.Right(0), ActionSlotContent.Ability(Heal));
            loadout.Set(ActionSlotRef.Right(1), ActionSlotContent.Item(Fireball));
            List<ActionSlotRef> changed = new();

            int removed = loadout.ClearUnknownAbilities(entry => entry == Heal, changed);

            Assert.AreEqual(1, removed);
            CollectionAssert.AreEqual(new[] { ActionSlotRef.Bottom(0) }, changed);
            Assert.IsTrue(loadout.Get(ActionSlotRef.Bottom(0)).IsEmpty);
            Assert.AreEqual(ActionSlotContent.Ability(Heal), loadout.Get(ActionSlotRef.Right(0)));
            Assert.AreEqual(ActionSlotContent.Item(Fireball), loadout.Get(ActionSlotRef.Right(1)), "an item with the same id is not an ability");
        }

        [Test]
        public void Loadout_RemoveWhereNotDropsWhateverTheRuleRejects()
        {
            ActionBarLoadout loadout = new();
            loadout.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(Fireball));
            loadout.Set(ActionSlotRef.Right(2), ActionSlotContent.Item(Potion));
            Assert.AreEqual(1, loadout.RemoveWhereNot(content => content.IsAbility));
            Assert.IsTrue(loadout.Get(ActionSlotRef.Right(2)).IsEmpty);
            Assert.IsFalse(loadout.Get(ActionSlotRef.Bottom(0)).IsEmpty);
        }

        // ---------------------------------------------------------------- storage

        [Test]
        public void Storage_RoundTripsBothBarsAbilitiesAndItems()
        {
            ActionBarLoadout loadout = new();
            loadout.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(81));
            loadout.Set(ActionSlotRef.Bottom(10), ActionSlotContent.Ability(Fireball));
            loadout.Set(ActionSlotRef.Right(3), ActionSlotContent.Item(Potion));
            loadout.Set(ActionSlotRef.Right(11), ActionSlotContent.Ability(Heal));

            string text = ActionBarLoadoutStorage.Write(loadout);
            Assert.AreEqual("2|0.0.a.81,0.10.a.133,1.3.i.4021,1.11.a.200", text);

            ActionBarLoadout read = new();
            Assert.IsTrue(ActionBarLoadoutStorage.TryRead(text, read));
            Assert.AreEqual(text, ActionBarLoadoutStorage.Write(read));
            Assert.AreEqual(ActionSlotContent.Item(Potion), read.Get(ActionSlotRef.Right(3)));
            Assert.IsTrue(read.Get(ActionSlotRef.Bottom(1)).IsEmpty);
        }

        [Test]
        public void Storage_EmptyLoadoutRoundTrips()
        {
            ActionBarLoadout read = new();
            read.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(81));
            Assert.AreEqual("2|", ActionBarLoadoutStorage.Write(new ActionBarLoadout()));
            Assert.IsTrue(ActionBarLoadoutStorage.TryRead("2|", read), "an emptied bar is a stored choice, not a missing one");
            Assert.IsTrue(read.Get(ActionSlotRef.Bottom(0)).IsEmpty);
        }

        [Test]
        public void Storage_ReadsTheOldSpellListIntoTheBottomBar()
        {
            ActionBarLoadout read = new();
            read.Set(ActionSlotRef.Right(0), ActionSlotContent.Item(Potion));

            Assert.IsTrue(ActionBarLoadoutStorage.TryRead("81,82,0,133,0,0,0,0,0,0,200,999", read));

            Assert.AreEqual(ActionSlotContent.Ability(81), read.Get(ActionSlotRef.Bottom(0)));
            Assert.AreEqual(ActionSlotContent.Ability(82), read.Get(ActionSlotRef.Bottom(1)));
            Assert.IsTrue(read.Get(ActionSlotRef.Bottom(2)).IsEmpty);
            Assert.AreEqual(ActionSlotContent.Ability(Fireball), read.Get(ActionSlotRef.Bottom(3)));
            Assert.AreEqual(ActionSlotContent.Ability(Heal), read.Get(ActionSlotRef.Bottom(10)));
            Assert.IsTrue(read.Get(ActionSlotRef.Bottom(11)).IsEmpty, "the old list had eleven slots; the twelfth entry is dropped");
            Assert.IsTrue(read.Get(ActionSlotRef.Right(0)).IsEmpty, "the right bar starts empty");
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        [TestCase("3|0.0.a.81")]
        [TestCase("x|0.0.a.81")]
        public void Storage_NothingStoredOrUnknownVersionGivesNoLoadout(string text)
        {
            ActionBarLoadout read = new();
            read.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(81));
            Assert.IsFalse(ActionBarLoadoutStorage.TryRead(text, read));
            Assert.IsTrue(read.Get(ActionSlotRef.Bottom(0)).IsEmpty);
        }

        [Test]
        public void Storage_SkipsBrokenEntriesAndKeepsTheRest()
        {
            ActionBarLoadout read = new();
            Assert.IsTrue(ActionBarLoadoutStorage.TryRead("2|0.0.a.81,garbage,5.0.a.9,1.99.a.9,0.1.q.7,0.2.a.x,0.3.a.0,1.2.i.4021", read));
            Assert.AreEqual("2|0.0.a.81,1.2.i.4021", ActionBarLoadoutStorage.Write(read));
        }

        // ---------------------------------------------------------------- item counts

        [Test]
        public void ItemCounts_SumAllStacksAndFindTheFirstOne()
        {
            InventoryItem[] slots = new InventoryItem[6];
            slots[1] = Stack(Potion, 3);
            slots[2] = Stack(77, 9);
            slots[4] = Stack(Potion, 5);
            Func<int, InventoryItem> slotAt = index => slots[index];

            Assert.AreEqual(8, InventoryItemCounts.TotalOf(slotAt, slots.Length, Potion));
            Assert.AreEqual(1, InventoryItemCounts.FirstSlotOf(slotAt, slots.Length, Potion));
            Assert.AreEqual(0, InventoryItemCounts.TotalOf(slotAt, slots.Length, 5));
            Assert.AreEqual(InventoryItemCounts.NoSlot, InventoryItemCounts.FirstSlotOf(slotAt, slots.Length, 5));
            Assert.AreEqual(0, InventoryItemCounts.TotalOf(slotAt, 0, Potion), "inventory not replicated yet");
        }

        private static InventoryItem Stack(int templateId, int count)
        {
            return new InventoryItem(templateId, count);
        }

        // ---------------------------------------------------------------- slot states

        [Test]
        public void State_HostileSpellOnAHostileTargetInRangeIsReady()
        {
            Unit caster = new();
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            Assert.AreEqual(ActionSlotState.Ready, ActionSlotStateRules.Evaluate(HostileBolt(), caster, enemy, 0));
        }

        [Test]
        public void State_RunningTimerShowsCooldownOnlyWhenNothingElseIsWrong()
        {
            Unit caster = new();
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            Assert.AreEqual(ActionSlotState.OnCooldown, ActionSlotStateRules.Evaluate(HostileBolt(), caster, enemy, 1500));
            Assert.AreEqual(ActionSlotState.NoTarget, ActionSlotStateRules.Evaluate(HostileBolt(), caster, null, 1500));
        }

        [Test]
        public void State_PlayerOnCooldownOrGlobalCooldownIsCooldownWhileTheServerCheckRefuses()
        {
            Unit caster = new() { IsPlayer = true, Cooldowns = new CooldownManager() };
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            SpellTemplate spell = HostileBolt();
            caster.Cooldowns.StartCooldown(spell.Entry, 5000);
            caster.Cooldowns.StartGcd();

            Assert.AreEqual(CastResult.OnCooldown, SpellCaster.Validate(caster, spell, enemy));
            Assert.AreEqual(CastResult.Success, SpellCaster.ValidateIgnoringCooldowns(caster, spell, enemy));
            Assert.AreEqual(ActionSlotState.OnCooldown, ActionSlotStateRules.Evaluate(spell, caster, enemy, 5000));
            Assert.AreEqual(ActionSlotState.NoTarget, ActionSlotStateRules.Evaluate(spell, caster, null, 5000), "the tint wins over the timer");
        }

        [Test]
        public void State_NotEnoughManaIsNoMana()
        {
            Unit caster = new() { Mana = 5 };
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            SpellTemplate spell = HostileBolt();
            spell.ManaFormula = "20";
            Assert.AreEqual(ActionSlotState.NoMana, ActionSlotStateRules.Evaluate(spell, caster, enemy, 0));
        }

        [Test]
        public void State_TargetBeyondTheRangeIsOutOfRangeAndInsideTheMinimumIsTooClose()
        {
            Unit caster = new();
            SpellTemplate spell = HostileBolt();
            float maxCells = SpellUtils.RangeToCells(spell.Range);
            float minCells = SpellUtils.RangeToCells(spell.RangeMin);
            Unit far = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, maxCells + 2f) };
            Unit near = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, minCells * 0.5f) };

            Assert.AreEqual(ActionSlotState.OutOfRange, ActionSlotStateRules.Evaluate(spell, caster, far, 0));
            Assert.AreEqual(ActionSlotState.TooClose, ActionSlotStateRules.Evaluate(spell, caster, near, 0));
        }

        [Test]
        public void State_HostileSpellWithoutTargetOrOnAFriendIsNoTarget()
        {
            Unit caster = new();
            Unit friend = new() { FactionId = 1, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            Unit corpse = new() { FactionId = 2, Health = 0, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            Assert.AreEqual(ActionSlotState.NoTarget, ActionSlotStateRules.Evaluate(HostileBolt(), caster, null, 0));
            Assert.AreEqual(ActionSlotState.NoTarget, ActionSlotStateRules.Evaluate(HostileBolt(), caster, friend, 0));
            Assert.AreEqual(ActionSlotState.NoTarget, ActionSlotStateRules.Evaluate(HostileBolt(), caster, corpse, 0));
        }

        [Test]
        public void State_FriendlySpellFallsBackToTheCasterSoItStaysReady()
        {
            Unit caster = new();
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 60f) };
            Assert.AreEqual(ActionSlotState.Ready, ActionSlotStateRules.Evaluate(FriendlyHeal(), caster, null, 0));
            Assert.AreEqual(ActionSlotState.Ready, ActionSlotStateRules.Evaluate(FriendlyHeal(), caster, enemy, 0), "a hostile selection far away does not matter");
        }

        [Test]
        public void State_DeadOrSilencedCasterAndMissingSpellAreUnusable()
        {
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 5f) };
            Unit dead = new() { Health = 0 };
            Unit silenced = new() { MechanicMask = MechanicMasks.Silence };
            Unit stunned = new() { MechanicMask = MechanicMasks.Stun };
            SpellTemplate silenceable = HostileBolt();
            silenceable.PreventionType = MechanicMasks.Silence;

            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.Evaluate(HostileBolt(), dead, enemy, 0));
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.Evaluate(silenceable, silenced, enemy, 0));
            Assert.AreEqual(ActionSlotState.Ready, ActionSlotStateRules.Evaluate(HostileBolt(), silenced, enemy, 0), "not subject to silence");
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.Evaluate(HostileBolt(), stunned, enemy, 0));
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.Evaluate(null, new Unit(), enemy, 0));
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.Evaluate(HostileBolt(), null, enemy, 0));
        }

        [Test]
        public void State_MissingMeleeWeaponIsUnusable()
        {
            Unit unarmed = new() { IsPlayer = true, BaseWeaponDamage = 0 };
            Unit enemy = new() { FactionId = 2, Position = CellMapSpace.OffsetAlong(Vector3.right, 1f) };
            SpellTemplate strike = HostileBolt();
            strike.RangeMin = 0f;
            strike.RequiredEquipment = 10L;
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.Evaluate(strike, unarmed, enemy, 0));
        }

        [Test]
        public void State_ItemWithoutAPieceIsUnusableAndFollowsItsSpellOtherwise()
        {
            Unit caster = new();
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.EvaluateItem(FriendlyHeal(), 0, caster, null, 0));
            Assert.AreEqual(ActionSlotState.Ready, ActionSlotStateRules.EvaluateItem(FriendlyHeal(), 2, caster, null, 0));
            Assert.AreEqual(ActionSlotState.OnCooldown, ActionSlotStateRules.EvaluateItem(FriendlyHeal(), 2, caster, null, 800));
            Assert.AreEqual(ActionSlotState.Unusable, ActionSlotStateRules.EvaluateItem(null, 2, caster, null, 0), "item without a use spell");
        }

        [TestCase(CastResult.Success, ActionSlotState.Ready)]
        [TestCase(CastResult.NotEnoughMana, ActionSlotState.NoMana)]
        [TestCase(CastResult.OutOfRange, ActionSlotState.OutOfRange)]
        [TestCase(CastResult.TooClose, ActionSlotState.TooClose)]
        [TestCase(CastResult.NoTarget, ActionSlotState.NoTarget)]
        [TestCase(CastResult.TargetFriendly, ActionSlotState.NoTarget)]
        [TestCase(CastResult.TargetAuraRequired, ActionSlotState.NoTarget)]
        [TestCase(CastResult.CasterDead, ActionSlotState.Unusable)]
        [TestCase(CastResult.NoMeleeWeapon, ActionSlotState.Unusable)]
        [TestCase(CastResult.CasterAuraRequired, ActionSlotState.Unusable)]
        public void State_GroupsCastResults(CastResult result, ActionSlotState expected)
        {
            Assert.AreEqual(expected, ActionSlotStateRules.FromCastResult(result));
        }

        [Test]
        public void Cooldown_ShowsTheLongerOfOwnAndSharedTimer()
        {
            Assert.AreEqual(8000, ActionSlotStateRules.ShownCooldown(8000, 10000, 900, 1500, out int total));
            Assert.AreEqual(10000, total);
            Assert.AreEqual(900, ActionSlotStateRules.ShownCooldown(300, 10000, 900, 1500, out total));
            Assert.AreEqual(1500, total);
            Assert.AreEqual(0, ActionSlotStateRules.ShownCooldown(0, 10000, 0, 1500, out total));
            Assert.AreEqual(0, total);
            Assert.AreEqual(700, ActionSlotStateRules.ShownCooldown(700, 0, 0, 1500, out total));
            Assert.AreEqual(700, total, "unknown full length: the sweep starts full");
        }

        // ---------------------------------------------------------------- targeting rule

        [Test]
        public void Targeting_FriendlyOnlySpellGoesToTheCasterWithoutOrWithAHostileSelection()
        {
            Unit caster = new();
            Unit friend = new() { FactionId = 1 };
            Unit enemy = new() { FactionId = 2 };
            SpellTemplate heal = FriendlyHeal();

            Assert.AreSame(caster, SpellCastTargeting.ResolvePrimaryTarget(caster, heal, null));
            Assert.AreSame(caster, SpellCastTargeting.ResolvePrimaryTarget(caster, heal, enemy));
            Assert.AreSame(friend, SpellCastTargeting.ResolvePrimaryTarget(caster, heal, friend));
            Assert.AreSame(caster, SpellCastTargeting.ResolvePrimaryTarget(caster, heal, caster));
        }

        [Test]
        public void Targeting_HostileSpellKeepsTheSelectionAndHasNoneWithoutIt()
        {
            Unit caster = new();
            Unit friend = new() { FactionId = 1 };
            Unit enemy = new() { FactionId = 2 };
            SpellTemplate bolt = HostileBolt();

            Assert.IsNull(SpellCastTargeting.ResolvePrimaryTarget(caster, bolt, null));
            Assert.AreSame(enemy, SpellCastTargeting.ResolvePrimaryTarget(caster, bolt, enemy));
            Assert.AreSame(friend, SpellCastTargeting.ResolvePrimaryTarget(caster, bolt, friend), "the validation refuses it, not the targeting");
        }

        // ---------------------------------------------------------------- registry, lock, texts

        [Test]
        public void Registry_HasTwelveRightBarActionsWithUniqueIdsAndNoDefaultKey()
        {
            HashSet<string> ids = new();
            foreach (GameAction action in GameActions.All)
            {
                Assert.IsTrue(ids.Add(action.Id), $"duplicate id {action.Id}");
            }
            Assert.AreEqual(12, GameActions.ActionBarRightSlotCount);
            for (int index = 0; index < GameActions.ActionBarRightSlotCount; index++)
            {
                GameAction action = GameActions.ActionBarRightSlot(index);
                Assert.AreEqual($"actionbar.right{index + 1}", action.Id);
                Assert.AreEqual(InputCategory.ActionBarRight, action.Category);
                Assert.AreEqual(InputContext.Gameplay, action.Context);
                Assert.AreEqual(RebindRule.Free, action.Rebind);
                Assert.IsTrue(action.DefaultPrimary.IsNone, "unbound by default");
                Assert.IsTrue(action.DefaultSecondary.IsNone);
                Assert.AreSame(action, GameActions.ActionBarSlot(ActionSlotRef.Right(index)));
                Assert.IsTrue(GameActions.TryFind(action.Id, out GameAction found));
                Assert.AreSame(action, found);
            }
            Assert.AreSame(GameActions.ActionBarSlot(4), GameActions.ActionBarSlot(ActionSlotRef.Bottom(4)));
        }

        [Test]
        public void Registry_RightBarSlotShowsItsReboundKeyAsShortLabel()
        {
            KeyBindingStore store = new(GameActions.All);
            GameAction action = GameActions.ActionBarRightSlot(0);
            Assert.AreEqual(string.Empty, InputChordText.ToShortLabel(store.GetShown(action)));

            Assert.IsTrue(InputChordText.TryParse("Shift+Digit1", out InputChord chord));
            store.Rebind(action, BindingSlot.Primary, chord);

            Assert.AreEqual("S-1", InputChordText.ToShortLabel(store.GetShown(action)));
            Assert.AreEqual(new InputChord(UnityEngine.InputSystem.Key.Digit1), store.Get(GameActions.ActionBarSlot(0), BindingSlot.Primary),
                "plain 1 stays on the bottom bar");
        }

        [Test]
        public void Lock_DraggingNeedsAnOpenLockOrShift()
        {
            Assert.IsTrue(ActionBarDragRules.CanDrag(locked: false, shiftHeld: false));
            Assert.IsTrue(ActionBarDragRules.CanDrag(locked: true, shiftHeld: true));
            Assert.IsFalse(ActionBarDragRules.CanDrag(locked: true, shiftHeld: false));
        }

        [Test]
        public void TooltipText_ShowsRankAndKeyOnlyWhenThereIsOne()
        {
            Assert.AreEqual("Fireball (Rank 2/10)", ActionBarTooltipText.AbilityName("Fireball", Fireball, 2, 10));
            Assert.AreEqual("Fireball (Rank 1)", ActionBarTooltipText.AbilityName("Fireball", Fireball, 1, 1));
            Assert.AreEqual("Fireball", ActionBarTooltipText.AbilityName("Fireball", Fireball, 0, 10));
            Assert.AreEqual("#133", ActionBarTooltipText.AbilityName(" ", Fireball, 0, 0));
            Assert.AreEqual("Instant \u2022 Key: Shift+1", ActionBarTooltipText.WithKey("Instant", "Shift+1"));
            Assert.AreEqual("Key: 1", ActionBarTooltipText.WithKey(string.Empty, "1"));
            Assert.AreEqual("Instant", ActionBarTooltipText.WithKey("Instant", string.Empty));
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Damage spell for hostile units with a range window.</summary>
        private static SpellTemplate HostileBolt()
        {
            return new SpellTemplate
            {
                Entry = Fireball,
                Range = 400f,
                RangeMin = 100f,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
            };
        }

        /// <summary>Heal for friendly units, the caster included.</summary>
        private static SpellTemplate FriendlyHeal()
        {
            return new SpellTemplate
            {
                Entry = Heal,
                Range = 400f,
                Effect1 = SpellEffect.Heal,
                Effect1TargetType = SpellTargetType.UnitFriendly,
                Effect1Positive = 1,
            };
        }

        /// <summary>Combat unit with settable position, faction, mana and mechanic mask.</summary>
        private sealed class Unit : ICombatUnit, IUnitStats
        {
            public Unit()
            {
                AuraManager auras = new();
                auras.SetOwner(this);
                Auras = auras;
            }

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
            public int HealingReceivedPctMod => 0;
            public int GetDamageDealtPctMod(int schoolIndex) => 0;

            public ulong Guid => 0UL;
            public int Health { get; set; } = 100;
            public int MaxHealth { get; set; } = 100;
            public int Mana { get; set; } = 100;
            public int MaxMana { get; set; } = 100;
            public Vector3 Position { get; set; }
            public Vector3 Forward => Vector3.down;
            public bool IsStunned => false;
            public bool IsSilenced => false;
            public bool IsRooted => false;
            public bool IsDead => Health <= 0;
            public int MechanicMask { get; set; }
            public bool IsPlayer { get; set; }
            public int FactionId { get; set; } = 1;
            public AuraManager Auras { get; }
            public CooldownManager Cooldowns { get; set; }
            public IUnitStats Stats => this;
            public bool IsImpulseActive => false;

            public int GetSpellRank(int spellEntry) => 1;
            public bool IsFreeBasicAttack(int spellEntry) => false;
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
}
