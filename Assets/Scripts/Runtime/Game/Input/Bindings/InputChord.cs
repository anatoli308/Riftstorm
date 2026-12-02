using System;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Input
{
    /// <summary>Modifier keys that are part of a key combination.</summary>
    [Flags]
    public enum ChordModifiers
    {
        /// <summary>No modifier.</summary>
        None = 0,
        /// <summary>Either Shift key.</summary>
        Shift = 1,
        /// <summary>Either Ctrl key.</summary>
        Ctrl = 2,
        /// <summary>Either Alt key.</summary>
        Alt = 4,
    }

    /// <summary>Mouse inputs a combination can use; the wheel directions count as momentary presses.</summary>
    public enum MouseInput
    {
        /// <summary>No mouse input.</summary>
        None = 0,
        /// <summary>Left button; reserved for selecting in the world and for the interface.</summary>
        Left = 1,
        /// <summary>Right button.</summary>
        Right = 2,
        /// <summary>Middle button.</summary>
        Middle = 3,
        /// <summary>Fourth button (back).</summary>
        Button4 = 4,
        /// <summary>Fifth button (forward).</summary>
        Button5 = 5,
        /// <summary>Wheel turned away from the player.</summary>
        WheelUp = 6,
        /// <summary>Wheel turned towards the player.</summary>
        WheelDown = 7,
    }

    /// <summary>
    /// One key combination: a keyboard key or a mouse input plus the modifiers that must be held.
    /// "Shift+1" and "1" are different combinations. The default value is the empty combination.
    /// </summary>
    public readonly struct InputChord : IEquatable<InputChord>
    {
        /// <summary>The empty combination of an unbound slot.</summary>
        public static readonly InputChord None = default;

        /// <summary>Keyboard key, or <see cref="Key.None"/> for a mouse input.</summary>
        public readonly Key Key;

        /// <summary>Mouse input, or <see cref="MouseInput.None"/> for a keyboard key.</summary>
        public readonly MouseInput Mouse;

        /// <summary>Modifiers that must be held together with the input.</summary>
        public readonly ChordModifiers Modifiers;

        /// <summary>A keyboard combination.</summary>
        /// <param name="key">The key that triggers.</param>
        /// <param name="modifiers">Modifiers that must be held.</param>
        public InputChord(Key key, ChordModifiers modifiers = ChordModifiers.None)
        {
            Key = key;
            Mouse = MouseInput.None;
            Modifiers = modifiers;
        }

        /// <summary>A mouse combination.</summary>
        /// <param name="mouse">The button or wheel direction that triggers.</param>
        /// <param name="modifiers">Modifiers that must be held.</param>
        public InputChord(MouseInput mouse, ChordModifiers modifiers = ChordModifiers.None)
        {
            Key = Key.None;
            Mouse = mouse;
            Modifiers = modifiers;
        }

        /// <summary>True for the empty combination.</summary>
        public bool IsNone => Key == Key.None && Mouse == MouseInput.None;

        /// <summary>True when a mouse button or the wheel triggers the combination.</summary>
        public bool IsMouse => Mouse != MouseInput.None;

        /// <summary>True for the two wheel directions, which cannot be held.</summary>
        public bool IsWheel => Mouse == MouseInput.WheelUp || Mouse == MouseInput.WheelDown;

        /// <summary>True when both combinations use the same key or mouse input, whatever their modifiers.</summary>
        /// <param name="other">Combination to compare with.</param>
        public bool SameInput(InputChord other) => Key == other.Key && Mouse == other.Mouse;

        /// <summary>True for a key that only serves as a modifier and cannot be bound on its own.</summary>
        /// <param name="key">Key to test.</param>
        public static bool IsModifierKey(Key key)
        {
            return key == Key.LeftShift || key == Key.RightShift
                || key == Key.LeftCtrl || key == Key.RightCtrl
                || key == Key.LeftAlt || key == Key.RightAlt;
        }

        /// <inheritdoc/>
        public bool Equals(InputChord other) => Key == other.Key && Mouse == other.Mouse && Modifiers == other.Modifiers;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is InputChord other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => ((int)Key * 397) ^ ((int)Mouse << 8) ^ ((int)Modifiers << 12);

        /// <summary>Equality of key, mouse input and modifiers.</summary>
        public static bool operator ==(InputChord left, InputChord right) => left.Equals(right);

        /// <summary>Inequality of key, mouse input or modifiers.</summary>
        public static bool operator !=(InputChord left, InputChord right) => !left.Equals(right);

        /// <inheritdoc/>
        public override string ToString() => InputChordText.ToStorage(this);
    }
}
