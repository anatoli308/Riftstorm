using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// The one registry of player-facing input actions. An action added here appears in the key
    /// bindings list with its default; code reads it through <see cref="GameInput"/>.
    /// </summary>
    public static class GameActions
    {
        /// <summary>Number of slots of the bottom action bar: number row, right mouse slot, left end slot.</summary>
        public const int ActionBarSlotCount = 12;

        /// <summary>Index of the bottom bar slot drawn at the left end; it is the last index so stored loadouts keep their positions.</summary>
        public const int ActionBarLeftSlotIndex = ActionBarSlotCount - 1;

        /// <summary>Number of slots of the right action bar.</summary>
        public const int ActionBarRightSlotCount = 12;

        private static readonly List<GameAction> s_All = new(48);
        private static readonly Dictionary<string, GameAction> s_ById = new(48);

        /// <summary>Walk towards the top of the screen.</summary>
        public static readonly GameAction MoveUp = Add(new("move.up", "Move Up", InputCategory.Movement, new InputChord(Key.W), kind: InputActionKind.Hold));
        /// <summary>Walk towards the bottom of the screen.</summary>
        public static readonly GameAction MoveDown = Add(new("move.down", "Move Down", InputCategory.Movement, new InputChord(Key.S), kind: InputActionKind.Hold));
        /// <summary>Walk to the left.</summary>
        public static readonly GameAction MoveLeft = Add(new("move.left", "Move Left", InputCategory.Movement, new InputChord(Key.A), kind: InputActionKind.Hold));
        /// <summary>Walk to the right.</summary>
        public static readonly GameAction MoveRight = Add(new("move.right", "Move Right", InputCategory.Movement, new InputChord(Key.D), kind: InputActionKind.Hold));
        /// <summary>Walk to the cursor or follow and attack the unit under it; repeats while held.</summary>
        public static readonly GameAction MoveCommand = Add(new("move.command", "Move / Attack At Cursor", InputCategory.Movement,
            new InputChord(MouseInput.Right), kind: InputActionKind.Hold, context: InputContext.PointerCommand));

        /// <summary>Switch between the melee and the ranged auto-attack.</summary>
        public static readonly GameAction ToggleWeaponMode = Add(new("combat.toggleWeaponMode", "Toggle Melee / Ranged", InputCategory.Combat, new InputChord(Key.T)));
        /// <summary>Show or hide the attack range circle.</summary>
        public static readonly GameAction ToggleRangeIndicator = Add(new("combat.toggleRangeIndicator", "Toggle Attack Range Circle", InputCategory.Combat, new InputChord(Key.Period)));

        private static readonly GameAction[] s_ActionBarSlots = AddActionBarSlots();
        private static readonly GameAction[] s_ActionBarRightSlots = AddActionBarRightSlots();

        /// <summary>Lock the next hostile unit in view.</summary>
        public static readonly GameAction NextTarget = Add(new("target.next", "Target Next Enemy", InputCategory.Targeting, new InputChord(Key.Tab)));
        /// <summary>Left click in the world: select a unit, pick loot up, confirm a ground target.</summary>
        public static readonly GameAction WorldSelect = Add(new("world.select", "Select / Interact", InputCategory.Targeting,
            new InputChord(MouseInput.Left), rebind: RebindRule.Fixed));
        /// <summary>Talk to the vendor or pick up the loot under the cursor, else the current target, else the nearest one in reach.</summary>
        public static readonly GameAction Interact = Add(new("world.interact", "Interact", InputCategory.Targeting, new InputChord(Key.F)));

        /// <summary>Open or close the character window.</summary>
        public static readonly GameAction ToggleCharacter = Add(new("ui.toggleCharacter", "Character", InputCategory.Interface, new InputChord(Key.C)));
        /// <summary>Open or close the inventory.</summary>
        public static readonly GameAction ToggleInventory = Add(new("ui.toggleInventory", "Inventory", InputCategory.Interface, new InputChord(Key.I)));
        /// <summary>Open or close the spellbook.</summary>
        public static readonly GameAction ToggleSpellbook = Add(new("ui.toggleSpellbook", "Spellbook", InputCategory.Interface, new InputChord(Key.P)));
        /// <summary>Open or close the PvP panel.</summary>
        public static readonly GameAction TogglePvp = Add(new("ui.togglePvp", "PvP", InputCategory.Interface, new InputChord(Key.H)));
        /// <summary>Open or close the social window (who is online).</summary>
        public static readonly GameAction ToggleSocial = Add(new("ui.toggleSocial", "Social", InputCategory.Interface, new InputChord(Key.O)));
        /// <summary>Cancel what is open or selected, else open the game menu (<see cref="EscapeChain"/>).</summary>
        public static readonly GameAction Menu = Add(new("ui.menu", "Cancel / Game Menu", InputCategory.Interface, new InputChord(Key.Escape),
            rebind: RebindRule.PrimaryFixed, worksWhileTyping: true, worksInMenu: true));

        /// <summary>Open the chat input; while typing, send the line.</summary>
        public static readonly GameAction ChatToggle = Add(new("chat.toggle", "Open Chat / Send", InputCategory.Chat,
            new InputChord(Key.Enter), new InputChord(Key.NumpadEnter), worksWhileTyping: true));

        /// <summary>Every action, in the order of the key bindings list.</summary>
        public static IReadOnlyList<GameAction> All => s_All;

        /// <summary>The action of the bottom action bar slot <paramref name="slotIndex"/> (0-based).</summary>
        /// <param name="slotIndex">Slot index below <see cref="ActionBarSlotCount"/>.</param>
        public static GameAction ActionBarSlot(int slotIndex) => s_ActionBarSlots[slotIndex];

        /// <summary>The action of the right action bar slot <paramref name="slotIndex"/> (0-based).</summary>
        /// <param name="slotIndex">Slot index below <see cref="ActionBarRightSlotCount"/>.</param>
        public static GameAction ActionBarRightSlot(int slotIndex) => s_ActionBarRightSlots[slotIndex];

        /// <summary>The action of a slot of either action bar.</summary>
        /// <param name="slot">Bar and 0-based slot index.</param>
        public static GameAction ActionBarSlot(ActionSlotRef slot)
        {
            return slot.Bar == ActionBarId.Right ? s_ActionBarRightSlots[slot.Index] : s_ActionBarSlots[slot.Index];
        }

        /// <summary>Finds an action by its id.</summary>
        /// <param name="id">Stable id, e.g. <c>ui.toggleInventory</c>.</param>
        /// <param name="action">The action, or <c>null</c>.</param>
        public static bool TryFind(string id, out GameAction action)
        {
            action = null;
            return id != null && s_ById.TryGetValue(id, out action);
        }

        /// <summary>Slots 1 to 10 on the number row, slot 11 on the right mouse button, the left end slot on the middle one.</summary>
        private static GameAction[] AddActionBarSlots()
        {
            Key[] numberRow =
            {
                Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
                Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0,
            };
            GameAction[] slots = new GameAction[ActionBarSlotCount];
            for (int index = 0; index < slots.Length; index++)
            {
                bool leftEnd = index == ActionBarLeftSlotIndex;
                InputChord chord = index < numberRow.Length
                    ? new InputChord(numberRow[index])
                    : new InputChord(leftEnd ? MouseInput.Middle : MouseInput.Right);
                string name = leftEnd ? $"Action Bar Slot {index + 1} (Left End)" : $"Action Bar Slot {index + 1}";
                slots[index] = Add(new($"actionbar.slot{index + 1}", name, InputCategory.ActionBar, chord));
            }
            return slots;
        }

        /// <summary>The right bar starts without keys; the player binds what he wants.</summary>
        private static GameAction[] AddActionBarRightSlots()
        {
            GameAction[] slots = new GameAction[ActionBarRightSlotCount];
            for (int index = 0; index < slots.Length; index++)
            {
                slots[index] = Add(new($"actionbar.right{index + 1}", $"Right Bar Slot {index + 1}", InputCategory.ActionBarRight, default));
            }
            return slots;
        }

        private static GameAction Add(GameAction action)
        {
            action.Index = s_All.Count;
            s_All.Add(action);
            s_ById.Add(action.Id, action);
            return action;
        }
    }
}
