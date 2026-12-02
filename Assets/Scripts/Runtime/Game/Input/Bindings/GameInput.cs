using Riftstorm.Game.UI.Console;
using UnityEngine;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// The way the game reads input: every question about a key goes through an action of
    /// <see cref="GameActions"/>. Holds the player's bindings (<see cref="Bindings"/>, stored as
    /// one JSON string in the PlayerPrefs key <see cref="PrefsKey"/>, per machine) and evaluates
    /// the devices once per frame, on the first question of that frame.
    /// </summary>
    public static class GameInput
    {
        /// <summary>PlayerPrefs key of the changed bindings.</summary>
        public const string PrefsKey = "Riftstorm.KeyBindings";

        private static KeyBindingStore s_Store;
        private static ActionEvaluator s_Evaluator;
        private static DeviceInputSource s_Device;
        private static int s_EvaluatedFrame = -1;
        private static object s_MenuOwner;

        /// <summary>Current bindings; changes apply at once and are stored.</summary>
        public static KeyBindingStore Bindings
        {
            get
            {
                EnsureCreated();
                return s_Store;
            }
        }

        /// <summary>True while the game menu is open: only actions flagged for the menu fire.</summary>
        public static bool MenuOpen => s_MenuOwner != null;

        /// <summary>True while the key bindings page waits for the next key: no action fires.</summary>
        public static bool CaptureActive { get; set; }

        /// <summary>Opens or closes the menu context for <paramref name="owner"/>.</summary>
        /// <param name="owner">The menu; it must close the context when it is disabled.</param>
        /// <param name="open">True while the menu is open.</param>
        public static void SetMenuOpen(object owner, bool open)
        {
            if (open)
            {
                s_MenuOwner = owner;
            }
            else if (ReferenceEquals(s_MenuOwner, owner))
            {
                s_MenuOwner = null;
            }
        }

        /// <summary>True in the frame a binding of <paramref name="action"/> was pressed.</summary>
        public static bool WasPressed(GameAction action)
        {
            Evaluate();
            return s_Evaluator.WasPressed(action);
        }

        /// <summary>True from the press of <paramref name="action"/> until its key is released.</summary>
        public static bool IsHeld(GameAction action)
        {
            Evaluate();
            return s_Evaluator.IsHeld(action);
        }

        /// <summary>The binding that pressed <paramref name="action"/> last.</summary>
        public static InputChord FiredChord(GameAction action)
        {
            Evaluate();
            return s_Evaluator.FiredChord(action);
        }

        /// <summary>True in the frame the action with the id <paramref name="actionId"/> was pressed; false for an unknown id.</summary>
        public static bool WasPressed(string actionId)
        {
            return GameActions.TryFind(actionId, out GameAction action) && WasPressed(action);
        }

        /// <summary>True while the action with the id <paramref name="actionId"/> is held; false for an unknown id.</summary>
        public static bool IsHeld(string actionId)
        {
            return GameActions.TryFind(actionId, out GameAction action) && IsHeld(action);
        }

        /// <summary>Direction of four held actions (x = right, y = up), normalised on diagonals.</summary>
        public static Vector2 Axis(GameAction left, GameAction right, GameAction down, GameAction up)
        {
            float x = (IsHeld(right) ? 1f : 0f) - (IsHeld(left) ? 1f : 0f);
            float y = (IsHeld(up) ? 1f : 0f) - (IsHeld(down) ? 1f : 0f);
            Vector2 direction = new(x, y);
            return x != 0f && y != 0f ? direction.normalized : direction;
        }

        /// <summary>The combination that went down in this frame, for capturing a new binding.</summary>
        public static bool TryReadPressedChord(out InputChord chord)
        {
            Evaluate();
            return s_Device.TryReadPressed(out chord);
        }

        /// <summary>Test hook: <paramref name="chord"/> counts as pressed during the next frame.</summary>
        internal static void SimulatePress(InputChord chord)
        {
            EnsureCreated();
            s_Device.Simulate(chord);
        }

        private static void Evaluate()
        {
            EnsureCreated();
            int frame = Time.frameCount;
            if (frame == s_EvaluatedFrame)
            {
                return;
            }
            s_EvaluatedFrame = frame;
            s_Device.BeginFrame();
            if (CaptureActive)
            {
                s_Evaluator.ReleaseAll();
                return;
            }
            s_Evaluator.Tick(s_Device, ChatFocusState.IsTyping, MenuOpen);
        }

        private static void EnsureCreated()
        {
            if (s_Store != null)
            {
                return;
            }
            s_Store = new KeyBindingStore(GameActions.All);
            s_Store.LoadJson(PlayerPrefs.GetString(PrefsKey, string.Empty));
            s_Store.Changed += Save;
            s_Evaluator = new ActionEvaluator(GameActions.All, s_Store);
            s_Device = new DeviceInputSource();
            InputChordText.LayoutKeyName = DeviceInputSource.LayoutName;
        }

        private static void Save()
        {
            PlayerPrefs.SetString(PrefsKey, s_Store.ToJson());
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Store = null;
            s_Evaluator = null;
            s_Device = null;
            s_EvaluatedFrame = -1;
            s_MenuOwner = null;
            CaptureActive = false;
        }
    }
}
