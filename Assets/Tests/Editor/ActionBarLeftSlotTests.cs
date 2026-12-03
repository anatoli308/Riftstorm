using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Input;
using Riftstorm.Game.UI.ActionBar;

namespace Riftstorm.Tests
{
    /// <summary>The slot at the left end of the bottom action bar: registry, storage and placement.</summary>
    public sealed class ActionBarLeftSlotTests
    {
        private const int Fireball = 133;

        [Test]
        public void Registry_LeftSlotIsTheLastBottomIndexOnTheMiddleMouseButton()
        {
            Assert.AreEqual(11, PlayerSpellInput.LeftSlotIndex);
            GameAction action = GameActions.ActionBarSlot(ActionSlotRef.Bottom(PlayerSpellInput.LeftSlotIndex));
            Assert.AreEqual("actionbar.slot12", action.Id);
            Assert.AreEqual(InputCategory.ActionBar, action.Category);
            Assert.AreEqual(InputContext.Gameplay, action.Context);
            Assert.AreEqual(RebindRule.Free, action.Rebind);
            Assert.AreEqual(new InputChord(MouseInput.Middle), action.DefaultPrimary);
            Assert.IsTrue(action.DefaultPrimary.IsMouse, "a mouse binding aims ground spells at the cursor");
            Assert.AreEqual(new InputChord(MouseInput.Right), GameActions.ActionBarSlot(PlayerSpellInput.MouseSlotIndex).DefaultPrimary);
        }

        [Test]
        public void Registry_LeftSlotHasAUniqueIdAndItsDefaultCollidesWithNothing()
        {
            GameAction leftSlot = GameActions.ActionBarSlot(PlayerSpellInput.LeftSlotIndex);
            HashSet<string> ids = new();
            foreach (GameAction action in GameActions.All)
            {
                Assert.IsTrue(ids.Add(action.Id), $"duplicate id {action.Id}");
                if (action == leftSlot)
                {
                    continue;
                }
                Assert.AreNotEqual(leftSlot.DefaultPrimary, action.DefaultPrimary, $"{action.Id} primary");
                Assert.AreNotEqual(leftSlot.DefaultPrimary, action.DefaultSecondary, $"{action.Id} secondary");
            }
            KeyBindingStore store = new(GameActions.All);
            Assert.AreEqual("MMB", InputChordText.ToShortLabel(store.GetShown(leftSlot)));
        }

        [Test]
        public void Storage_RoundTripsTheLeftSlot()
        {
            ActionBarLoadout loadout = new();
            loadout.Set(ActionSlotRef.Bottom(0), ActionSlotContent.Ability(81));
            loadout.Set(ActionSlotRef.Bottom(PlayerSpellInput.LeftSlotIndex), ActionSlotContent.Ability(Fireball));

            string text = ActionBarLoadoutStorage.Write(loadout);
            Assert.AreEqual("2|0.0.a.81,0.11.a.133", text);

            ActionBarLoadout read = new();
            Assert.IsTrue(ActionBarLoadoutStorage.TryRead(text, read));
            Assert.AreEqual(ActionSlotContent.Ability(Fireball), read.Get(ActionSlotRef.Bottom(PlayerSpellInput.LeftSlotIndex)));
            Assert.AreEqual(text, ActionBarLoadoutStorage.Write(read));
        }

        [Test]
        public void Storage_LoadoutStoredBeforeTheLeftSlotKeepsItsSlots()
        {
            const string stored = "2|0.0.a.81,0.1.a.82,0.10.a.133,1.0.a.81";
            ActionBarLoadout read = new();

            Assert.IsTrue(ActionBarLoadoutStorage.TryRead(stored, read));

            Assert.AreEqual(ActionSlotContent.Ability(81), read.Get(ActionSlotRef.Bottom(0)));
            Assert.AreEqual(ActionSlotContent.Ability(82), read.Get(ActionSlotRef.Bottom(1)));
            Assert.AreEqual(ActionSlotContent.Ability(Fireball), read.Get(ActionSlotRef.Bottom(PlayerSpellInput.MouseSlotIndex)));
            Assert.IsTrue(read.Get(ActionSlotRef.Bottom(PlayerSpellInput.LeftSlotIndex)).IsEmpty);
            Assert.AreEqual(stored, ActionBarLoadoutStorage.Write(read));
        }

        [Test]
        public void Placement_OldIndicesStayWhereTheyWereAndTheLeftSlotSitsInFrontOfSlotOne()
        {
            int count = ActionBarLoadout.SlotCount(ActionBarId.Bottom);
            for (int index = 0; index <= PlayerSpellInput.MouseSlotIndex; index++)
            {
                Assert.AreEqual(index, ActionBarSlotPlacement.VisualPosition(index, count, ActionBarSlotPlacement.BottomLeadingSlots));
            }
            Assert.AreEqual(-1, ActionBarSlotPlacement.VisualPosition(PlayerSpellInput.LeftSlotIndex, count, ActionBarSlotPlacement.BottomLeadingSlots));
            Assert.AreEqual(11, ActionBarSlotPlacement.VisualPosition(11, 12, 0), "a bar without leading slots is in index order");
        }
    }
}
