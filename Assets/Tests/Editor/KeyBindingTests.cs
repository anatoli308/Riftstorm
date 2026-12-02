using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Input;
using UnityEngine.InputSystem;

namespace Riftstorm.Tests
{
    /// <summary>Registry, binding text, modifier rule, storage and Escape order of the key bindings.</summary>
    public sealed class KeyBindingTests
    {
        private sealed class FakeSource : IInputSource
        {
            public readonly HashSet<InputChord> Pressed = new();
            public readonly HashSet<InputChord> Held = new();

            public ChordModifiers HeldModifiers { get; set; }

            public bool WasPressed(InputChord input) => Pressed.Contains(new InputChord(input.Key)) || Pressed.Contains(new InputChord(input.Mouse));

            public bool IsHeld(InputChord input) => Held.Contains(new InputChord(input.Key)) || Held.Contains(new InputChord(input.Mouse));

            public void Press(Key key, ChordModifiers modifiers = ChordModifiers.None)
            {
                Pressed.Clear();
                Pressed.Add(new InputChord(key));
                Held.Add(new InputChord(key));
                HeldModifiers = modifiers;
            }

            public void NextFrame() => Pressed.Clear();
        }

        private KeyBindingStore m_Store;
        private ActionEvaluator m_Evaluator;
        private FakeSource m_Source;

        [SetUp]
        public void SetUp()
        {
            InputChordText.LayoutKeyName = null;
            m_Store = new KeyBindingStore(GameActions.All);
            m_Evaluator = new ActionEvaluator(GameActions.All, m_Store);
            m_Source = new FakeSource();
        }

        [Test]
        public void Registry_EveryActionHasUniqueIdNameAndCategory()
        {
            HashSet<string> ids = new();
            foreach (GameAction action in GameActions.All)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(action.Id), "id");
                Assert.IsTrue(ids.Add(action.Id), $"duplicate id {action.Id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(action.DisplayName), $"name of {action.Id}");
                Assert.IsTrue(System.Enum.IsDefined(typeof(InputCategory), action.Category), $"category of {action.Id}");
                Assert.AreSame(action, GameActions.All[action.Index]);
                Assert.IsTrue(GameActions.TryFind(action.Id, out GameAction found) && found == action);
            }
        }

        [Test]
        public void Registry_DefaultBindingsDoNotCollideInsideAContext()
        {
            Dictionary<(InputContext, InputChord), string> seen = new();
            foreach (GameAction action in GameActions.All)
            {
                foreach (InputChord chord in new[] { action.DefaultPrimary, action.DefaultSecondary })
                {
                    if (chord.IsNone)
                    {
                        continue;
                    }
                    (InputContext, InputChord) key = (action.Context, chord);
                    Assert.IsFalse(seen.ContainsKey(key), $"{action.Id} and {(seen.ContainsKey(key) ? seen[key] : "")} share {chord}");
                    seen[key] = action.Id;
                }
            }
        }

        [Test]
        public void Registry_MouseSlotAndMoveCommandShareTheRightButtonAcrossContexts()
        {
            GameAction mouseSlot = GameActions.ActionBarSlot(PlayerSpellInput.MouseSlotIndex);
            Assert.AreEqual(new InputChord(MouseInput.Right), mouseSlot.DefaultPrimary);
            Assert.AreNotEqual(mouseSlot.Context, GameActions.MoveCommand.Context);
            Assert.IsTrue(m_Store.SharesBinding(mouseSlot, GameActions.MoveCommand));
            Assert.IsFalse(m_Store.SharesBinding(GameActions.ActionBarSlot(0), GameActions.MoveCommand));
        }

        [TestCase("Digit1", "1", "1")]
        [TestCase("Shift+Digit1", "Shift+1", "S-1")]
        [TestCase("Ctrl+Q", "Ctrl+Q", "C-Q")]
        [TestCase("Shift+Ctrl+Alt+F5", "Shift+Ctrl+Alt+F5", "S-C-A-F5")]
        [TestCase("Mouse2", "Right Mouse", "RMB")]
        [TestCase("Mouse4", "Mouse 4", "M4")]
        [TestCase("Alt+Mouse5", "Alt+Mouse 5", "A-M5")]
        [TestCase("WheelUp", "Wheel Up", "MWU")]
        [TestCase("WheelDown", "Wheel Down", "MWD")]
        [TestCase("NumpadEnter", "Num Enter", "NEnt")]
        [TestCase("Numpad7", "Num 7", "N7")]
        [TestCase("Period", ".", ".")]
        [TestCase("Space", "Space", "Spc")]
        public void ChordText_RoundTripsAndFormats(string storage, string display, string shortLabel)
        {
            Assert.IsTrue(InputChordText.TryParse(storage, out InputChord chord));
            Assert.AreEqual(storage, InputChordText.ToStorage(chord));
            Assert.AreEqual(display, InputChordText.ToDisplay(chord));
            Assert.AreEqual(shortLabel, InputChordText.ToShortLabel(chord));
        }

        [Test]
        public void ChordText_EmptyIsUnboundAndGarbageIsRejected()
        {
            Assert.IsTrue(InputChordText.TryParse(string.Empty, out InputChord none));
            Assert.IsTrue(none.IsNone);
            Assert.AreEqual(string.Empty, InputChordText.ToShortLabel(none));
            Assert.IsFalse(InputChordText.TryParse("Hyper+Q", out _));
            Assert.IsFalse(InputChordText.TryParse("NoSuchKey", out _));
            Assert.IsFalse(InputChordText.TryParse("Mouse9", out _));
            Assert.IsFalse(InputChordText.TryParse("17", out _));
            Assert.IsFalse(InputChordText.TryParse("LeftShift", out _));
        }

        [Test]
        public void ModifierRule_PlainKeyFiresWithUnrelatedModifierButNotWhenTheCombinationIsBound()
        {
            InputChord plain = new(Key.Digit1);
            InputChord shifted = new(Key.Digit1, ChordModifiers.Shift);
            List<InputChord> onlyPlain = new() { plain };
            List<InputChord> both = new() { plain, shifted };

            Assert.IsTrue(ChordMatcher.Fires(plain, ChordModifiers.None, both));
            Assert.IsTrue(ChordMatcher.Fires(plain, ChordModifiers.Shift, onlyPlain), "unrelated modifier");
            Assert.IsFalse(ChordMatcher.Fires(plain, ChordModifiers.Shift, both), "Shift+1 is bound");
            Assert.IsTrue(ChordMatcher.Fires(shifted, ChordModifiers.Shift, both));
            Assert.IsFalse(ChordMatcher.Fires(shifted, ChordModifiers.None, both), "modifier missing");
            Assert.IsTrue(ChordMatcher.Fires(plain, ChordModifiers.Ctrl, both), "Ctrl+1 is not bound");
            Assert.IsTrue(ChordMatcher.Fires(shifted, ChordModifiers.Shift | ChordModifiers.Ctrl, both));
        }

        [Test]
        public void Evaluator_ShiftCombinationGoesToItsActionOnly()
        {
            GameAction slot1 = GameActions.ActionBarSlot(0);
            m_Store.Rebind(GameActions.ToggleInventory, BindingSlot.Primary, new InputChord(Key.Digit1, ChordModifiers.Shift));

            m_Source.Press(Key.Digit1, ChordModifiers.Shift);
            m_Evaluator.Tick(m_Source, typing: false, menuOpen: false);
            Assert.IsTrue(m_Evaluator.WasPressed(GameActions.ToggleInventory));
            Assert.IsFalse(m_Evaluator.WasPressed(slot1));

            m_Source.Held.Clear();
            m_Source.Press(Key.Digit1);
            m_Evaluator.Tick(m_Source, typing: false, menuOpen: false);
            Assert.IsFalse(m_Evaluator.WasPressed(GameActions.ToggleInventory));
            Assert.IsTrue(m_Evaluator.WasPressed(slot1));
        }

        [Test]
        public void Evaluator_HoldLastsUntilReleaseWhateverTheModifiers()
        {
            m_Source.Press(Key.W);
            m_Evaluator.Tick(m_Source, false, false);
            Assert.IsTrue(m_Evaluator.WasPressed(GameActions.MoveUp));
            Assert.IsTrue(m_Evaluator.IsHeld(GameActions.MoveUp));

            m_Source.NextFrame();
            m_Source.HeldModifiers = ChordModifiers.Shift;
            m_Evaluator.Tick(m_Source, false, false);
            Assert.IsFalse(m_Evaluator.WasPressed(GameActions.MoveUp));
            Assert.IsTrue(m_Evaluator.IsHeld(GameActions.MoveUp));

            m_Source.Held.Clear();
            m_Evaluator.Tick(m_Source, false, false);
            Assert.IsFalse(m_Evaluator.IsHeld(GameActions.MoveUp));
        }

        [Test]
        public void Context_TypingAndMenuLetOnlyFlaggedActionsThrough()
        {
            Assert.IsFalse(ChordMatcher.Allowed(GameActions.ActionBarSlot(0), typing: true, menuOpen: false));
            Assert.IsFalse(ChordMatcher.Allowed(GameActions.MoveUp, typing: true, menuOpen: false));
            Assert.IsTrue(ChordMatcher.Allowed(GameActions.ChatToggle, typing: true, menuOpen: false));
            Assert.IsTrue(ChordMatcher.Allowed(GameActions.Menu, typing: true, menuOpen: true));
            Assert.IsFalse(ChordMatcher.Allowed(GameActions.ChatToggle, typing: false, menuOpen: true));
            Assert.IsFalse(ChordMatcher.Allowed(GameActions.WorldSelect, typing: false, menuOpen: true));

            m_Source.Press(Key.W);
            m_Evaluator.Tick(m_Source, false, false);
            m_Source.NextFrame();
            m_Evaluator.Tick(m_Source, typing: true, menuOpen: false);
            Assert.IsFalse(m_Evaluator.IsHeld(GameActions.MoveUp), "typing releases a held key");
            m_Evaluator.Tick(m_Source, false, false);
            Assert.IsFalse(m_Evaluator.IsHeld(GameActions.MoveUp), "needs a new press afterwards");
        }

        [Test]
        public void Store_WritesOnlyChangesAndReadsThemBack()
        {
            Assert.AreEqual("{\"version\":1,\"bindings\":{}}", m_Store.ToJson());

            m_Store.Rebind(GameActions.ToggleInventory, BindingSlot.Primary, new InputChord(Key.B));
            m_Store.Unbind(GameActions.ChatToggle, BindingSlot.Secondary);
            string json = m_Store.ToJson();
            StringAssert.Contains("\"ui.toggleInventory\":[\"B\",\"\"]", json);
            StringAssert.Contains("\"chat.toggle\":[\"Enter\",\"\"]", json);
            StringAssert.DoesNotContain("actionbar.slot1\"", json);

            KeyBindingStore loaded = new(GameActions.All);
            loaded.LoadJson(json);
            Assert.AreEqual(new InputChord(Key.B), loaded.Get(GameActions.ToggleInventory, BindingSlot.Primary));
            Assert.IsTrue(loaded.Get(GameActions.ChatToggle, BindingSlot.Secondary).IsNone);
            Assert.AreEqual(new InputChord(Key.Digit1), loaded.Get(GameActions.ActionBarSlot(0), BindingSlot.Primary));
        }

        [Test]
        public void Store_IgnoresUnknownIdsBrokenTextAndFixedBindings()
        {
            m_Store.LoadJson("{\"version\":1,\"bindings\":{\"no.such.action\":[\"Q\"],\"ui.toggleSpellbook\":[\"K\"],"
                + "\"ui.toggleCharacter\":[\"NoSuchKey\"],\"world.select\":[\"X\"],\"ui.menu\":[\"F1\",\"F10\"],\"target.next\":7}}");
            Assert.AreEqual(new InputChord(Key.K), m_Store.Get(GameActions.ToggleSpellbook, BindingSlot.Primary));
            Assert.AreEqual(new InputChord(Key.C), m_Store.Get(GameActions.ToggleCharacter, BindingSlot.Primary));
            Assert.AreEqual(new InputChord(MouseInput.Left), m_Store.Get(GameActions.WorldSelect, BindingSlot.Primary));
            Assert.AreEqual(new InputChord(Key.Escape), m_Store.Get(GameActions.Menu, BindingSlot.Primary));
            Assert.AreEqual(new InputChord(Key.F10), m_Store.Get(GameActions.Menu, BindingSlot.Secondary));
            Assert.AreEqual(new InputChord(Key.Tab), m_Store.Get(GameActions.NextTarget, BindingSlot.Primary));

            m_Store.LoadJson("this is not json");
            Assert.AreEqual(new InputChord(Key.P), m_Store.Get(GameActions.ToggleSpellbook, BindingSlot.Primary));
        }

        [Test]
        public void Store_ResetAndUnbind()
        {
            int changes = 0;
            m_Store.Changed += () => changes++;
            m_Store.Unbind(GameActions.NextTarget, BindingSlot.Primary);
            Assert.IsTrue(m_Store.Get(GameActions.NextTarget, BindingSlot.Primary).IsNone);
            Assert.IsTrue(m_Store.GetShown(GameActions.NextTarget).IsNone);

            m_Store.ResetToDefaults();
            Assert.AreEqual(new InputChord(Key.Tab), m_Store.Get(GameActions.NextTarget, BindingSlot.Primary));
            Assert.AreEqual(2, changes);
            Assert.AreEqual("{\"version\":1,\"bindings\":{}}", m_Store.ToJson());
        }

        [Test]
        public void Store_BindingAUsedCombinationMovesIt()
        {
            RebindResult result = m_Store.Rebind(GameActions.ToggleInventory, BindingSlot.Primary, new InputChord(Key.C));
            Assert.AreEqual(RebindStatus.Bound, result.Status);
            Assert.AreSame(GameActions.ToggleCharacter, result.Displaced);
            Assert.IsTrue(m_Store.Get(GameActions.ToggleCharacter, BindingSlot.Primary).IsNone);
            Assert.AreEqual(new InputChord(Key.C), m_Store.Get(GameActions.ToggleInventory, BindingSlot.Primary));

            RebindResult modified = m_Store.Rebind(GameActions.ToggleSpellbook, BindingSlot.Primary, new InputChord(Key.C, ChordModifiers.Shift));
            Assert.IsNull(modified.Displaced, "Shift+C and C are different combinations");

            RebindResult otherContext = m_Store.Rebind(GameActions.ActionBarSlot(0), BindingSlot.Secondary, new InputChord(MouseInput.Right));
            Assert.AreSame(GameActions.ActionBarSlot(PlayerSpellInput.MouseSlotIndex), otherContext.Displaced);
            Assert.AreEqual(new InputChord(MouseInput.Right), m_Store.Get(GameActions.MoveCommand, BindingSlot.Primary), "other context keeps it");
        }

        [Test]
        public void Store_RejectsLeftMouseEscapeAndFixedBindings()
        {
            Assert.AreEqual(RebindStatus.LeftMouseReserved,
                m_Store.Rebind(GameActions.ActionBarSlot(0), BindingSlot.Primary, new InputChord(MouseInput.Left)).Status);
            Assert.AreEqual(RebindStatus.EscapeReserved,
                m_Store.Rebind(GameActions.ToggleInventory, BindingSlot.Primary, new InputChord(Key.Escape)).Status);
            Assert.AreEqual(RebindStatus.ActionFixed,
                m_Store.Rebind(GameActions.WorldSelect, BindingSlot.Secondary, new InputChord(Key.X)).Status);
            Assert.AreEqual(RebindStatus.ActionFixed,
                m_Store.Rebind(GameActions.Menu, BindingSlot.Primary, new InputChord(Key.F1)).Status);
            Assert.AreEqual(RebindStatus.Bound,
                m_Store.Rebind(GameActions.Menu, BindingSlot.Secondary, new InputChord(Key.F10)).Status);
            Assert.AreEqual(RebindStatus.Invalid,
                m_Store.Rebind(GameActions.ToggleInventory, BindingSlot.Primary, new InputChord(Key.LeftShift)).Status);
            Assert.AreEqual(new InputChord(Key.Digit1), m_Store.Get(GameActions.ActionBarSlot(0), BindingSlot.Primary));
        }

        [Test]
        public void EscapeChain_TakesTheFirstStepThatHasSomethingToDo()
        {
            bool[] available = new bool[6];
            Assert.AreEqual(EscapeStep.OpenMenu, EscapeChain.Resolve(available));

            available[(int)EscapeStep.ClearTargetAndStop] = true;
            Assert.AreEqual(EscapeStep.ClearTargetAndStop, EscapeChain.Resolve(available));
            available[(int)EscapeStep.CloseWindows] = true;
            Assert.AreEqual(EscapeStep.CloseWindows, EscapeChain.Resolve(available));
            available[(int)EscapeStep.CancelGroundTarget] = true;
            Assert.AreEqual(EscapeStep.CancelGroundTarget, EscapeChain.Resolve(available));
            available[(int)EscapeStep.CloseChat] = true;
            Assert.AreEqual(EscapeStep.CloseChat, EscapeChain.Resolve(available));
            available[(int)EscapeStep.CloseMenu] = true;
            Assert.AreEqual(EscapeStep.CloseMenu, EscapeChain.Resolve(available));
        }

        [Test]
        public void EscapeChain_RunsEveryHandlerOfTheChosenStepOnly()
        {
            object owner = new();
            List<string> ran = new();
            bool windowOpen = true;
            try
            {
                EscapeChain.Register(owner, EscapeStep.CloseWindows, () => windowOpen, () => { ran.Add("window"); windowOpen = false; });
                EscapeChain.Register(owner, EscapeStep.CloseWindows, () => false, () => ran.Add("closed window"));
                EscapeChain.Register(owner, EscapeStep.ClearTargetAndStop, () => true, () => ran.Add("target"));
                EscapeChain.Register(owner, EscapeStep.OpenMenu, () => true, () => ran.Add("menu"));

                Assert.AreEqual(EscapeStep.CloseWindows, EscapeChain.Run());
                Assert.AreEqual(EscapeStep.ClearTargetAndStop, EscapeChain.Run());
                CollectionAssert.AreEqual(new[] { "window", "target" }, ran);
            }
            finally
            {
                EscapeChain.Unregister(owner);
            }
        }
    }
}
