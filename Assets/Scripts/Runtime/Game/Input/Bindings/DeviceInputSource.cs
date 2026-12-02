using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Keyboard and mouse of the Input System as an <see cref="IInputSource"/>. The only place that
    /// asks a device for a key or a button. Presses can also be injected for one frame
    /// (<see cref="Simulate"/>), which is how a play-mode check drives the game without a focused
    /// Game view.
    /// </summary>
    internal sealed class DeviceInputSource : IInputSource
    {
        private readonly List<InputChord> m_Pending = new(4);
        private readonly List<InputChord> m_Simulated = new(4);

        /// <inheritdoc/>
        public ChordModifiers HeldModifiers
        {
            get
            {
                if (m_Simulated.Count > 0)
                {
                    return m_Simulated[0].Modifiers;
                }
                Keyboard keyboard = Keyboard.current;
                if (keyboard == null)
                {
                    return ChordModifiers.None;
                }
                ChordModifiers held = ChordModifiers.None;
                if (keyboard.shiftKey.isPressed) { held |= ChordModifiers.Shift; }
                if (keyboard.ctrlKey.isPressed) { held |= ChordModifiers.Ctrl; }
                if (keyboard.altKey.isPressed) { held |= ChordModifiers.Alt; }
                return held;
            }
        }

        /// <summary>Makes <paramref name="chord"/> count as pressed during the next evaluated frame.</summary>
        public void Simulate(InputChord chord) => m_Pending.Add(chord);

        /// <summary>Starts a frame: injected presses of the last frame end, queued ones begin.</summary>
        public void BeginFrame()
        {
            m_Simulated.Clear();
            m_Simulated.AddRange(m_Pending);
            m_Pending.Clear();
        }

        /// <inheritdoc/>
        public bool WasPressed(InputChord input)
        {
            for (int index = 0; index < m_Simulated.Count; index++)
            {
                if (m_Simulated[index].SameInput(input))
                {
                    return true;
                }
            }
            if (input.IsMouse)
            {
                return MousePressed(input.Mouse);
            }
            KeyControl key = FindKey(input.Key);
            return key != null && key.wasPressedThisFrame;
        }

        /// <inheritdoc/>
        public bool IsHeld(InputChord input)
        {
            if (input.IsMouse)
            {
                ButtonControl button = FindButton(input.Mouse);
                return button != null && button.isPressed;
            }
            KeyControl key = FindKey(input.Key);
            return key != null && key.isPressed;
        }

        /// <summary>
        /// The combination that went down in this frame, with the held modifiers; used to capture
        /// a new binding. Modifier keys on their own are not reported.
        /// </summary>
        public bool TryReadPressed(out InputChord chord)
        {
            ChordModifiers modifiers = HeldModifiers;
            if (m_Simulated.Count > 0)
            {
                chord = m_Simulated[0];
                return true;
            }
            for (MouseInput mouse = MouseInput.Left; mouse <= MouseInput.WheelDown; mouse++)
            {
                if (MousePressed(mouse))
                {
                    chord = new InputChord(mouse, modifiers);
                    return true;
                }
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            {
                for (int index = 0; index < keyboard.allKeys.Count; index++)
                {
                    KeyControl key = keyboard.allKeys[index];
                    if (key != null && key.wasPressedThisFrame && !InputChord.IsModifierKey(key.keyCode))
                    {
                        chord = new InputChord(key.keyCode, modifiers);
                        return true;
                    }
                }
            }
            chord = InputChord.None;
            return false;
        }

        /// <summary>Name of <paramref name="key"/> on the active keyboard layout, or <c>null</c> without a keyboard.</summary>
        public static string LayoutName(Key key)
        {
            KeyControl control = FindKey(key);
            return control != null ? control.displayName : null;
        }

        private static KeyControl FindKey(Key key)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || key <= Key.None || (int)key > Keyboard.KeyCount)
            {
                return null;
            }
            return keyboard[key];
        }

        private static bool MousePressed(MouseInput input)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }
            if (input == MouseInput.WheelUp)
            {
                return mouse.scroll.ReadValue().y > 0f;
            }
            if (input == MouseInput.WheelDown)
            {
                return mouse.scroll.ReadValue().y < 0f;
            }
            ButtonControl button = FindButton(input);
            return button != null && button.wasPressedThisFrame;
        }

        private static ButtonControl FindButton(MouseInput input)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return null;
            }
            switch (input)
            {
                case MouseInput.Left: return mouse.leftButton;
                case MouseInput.Right: return mouse.rightButton;
                case MouseInput.Middle: return mouse.middleButton;
                case MouseInput.Button4: return mouse.backButton;
                case MouseInput.Button5: return mouse.forwardButton;
                default: return null;
            }
        }
    }
}
