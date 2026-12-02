using System;
using System.Text;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Text forms of an <see cref="InputChord"/>: the storage form ("Shift+Digit1", "Mouse2",
    /// "WheelUp"), the display form of the key bindings list ("Shift+1", "Right Mouse") and the
    /// short label of an action bar slot ("S-1", "RMB", "MWU").
    /// </summary>
    public static class InputChordText
    {
        private const string MouseButtonPrefix = "Mouse";
        private const string WheelUp = "WheelUp";
        private const string WheelDown = "WheelDown";
        private const string DigitPrefix = "Digit";
        private const string NumpadPrefix = "Numpad";
        private const char Separator = '+';

        /// <summary>
        /// Optional name of a letter or punctuation key on the active keyboard layout; without it
        /// the names follow the US layout the <see cref="Key"/> values are named after.
        /// </summary>
        public static Func<Key, string> LayoutKeyName { get; set; }

        /// <summary>Storage form; the empty combination is the empty string.</summary>
        /// <param name="chord">Combination to write.</param>
        public static string ToStorage(InputChord chord)
        {
            if (chord.IsNone)
            {
                return string.Empty;
            }
            StringBuilder text = new(24);
            AppendModifiers(text, chord.Modifiers, "Shift+", "Ctrl+", "Alt+");
            text.Append(chord.IsMouse ? MouseStorageName(chord.Mouse) : chord.Key.ToString());
            return text.ToString();
        }

        /// <summary>Reads the storage form; the empty string is the empty combination.</summary>
        /// <param name="text">Text written by <see cref="ToStorage"/>.</param>
        /// <param name="chord">The combination, or the empty one when the text is not valid.</param>
        /// <returns>False when the text names no known key, mouse input or modifier.</returns>
        public static bool TryParse(string text, out InputChord chord)
        {
            chord = InputChord.None;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }
            string[] parts = text.Trim().Split(Separator);
            ChordModifiers modifiers = ChordModifiers.None;
            for (int index = 0; index < parts.Length - 1; index++)
            {
                if (!Enum.TryParse(parts[index], true, out ChordModifiers modifier) || !IsSingleModifier(modifier))
                {
                    return false;
                }
                modifiers |= modifier;
            }
            string input = parts[parts.Length - 1];
            if (TryParseMouse(input, out MouseInput mouse))
            {
                chord = new InputChord(mouse, modifiers);
                return true;
            }
            bool isNumber = input.Length > 0 && (char.IsDigit(input[0]) || input[0] == '-');
            if (isNumber || !Enum.TryParse(input, true, out Key key) || key == Key.None || InputChord.IsModifierKey(key))
            {
                return false;
            }
            chord = new InputChord(key, modifiers);
            return true;
        }

        /// <summary>Text of the key bindings list, e.g. "Shift+1"; the empty combination is "Not bound".</summary>
        /// <param name="chord">Combination to show.</param>
        public static string ToDisplay(InputChord chord)
        {
            if (chord.IsNone)
            {
                return "Not bound";
            }
            StringBuilder text = new(24);
            AppendModifiers(text, chord.Modifiers, "Shift+", "Ctrl+", "Alt+");
            text.Append(chord.IsMouse ? MouseDisplayName(chord.Mouse) : KeyDisplayName(chord.Key));
            return text.ToString();
        }

        /// <summary>Short label of an action bar slot, e.g. "S-1", "C-Q", "M4"; empty for the empty combination.</summary>
        /// <param name="chord">Combination to show.</param>
        public static string ToShortLabel(InputChord chord)
        {
            if (chord.IsNone)
            {
                return string.Empty;
            }
            StringBuilder text = new(8);
            AppendModifiers(text, chord.Modifiers, "S-", "C-", "A-");
            text.Append(chord.IsMouse ? MouseShortName(chord.Mouse) : KeyShortName(chord.Key));
            return text.ToString();
        }

        private static void AppendModifiers(StringBuilder text, ChordModifiers modifiers, string shift, string ctrl, string alt)
        {
            if ((modifiers & ChordModifiers.Shift) != 0) { text.Append(shift); }
            if ((modifiers & ChordModifiers.Ctrl) != 0) { text.Append(ctrl); }
            if ((modifiers & ChordModifiers.Alt) != 0) { text.Append(alt); }
        }

        private static bool IsSingleModifier(ChordModifiers modifier)
        {
            return modifier == ChordModifiers.Shift || modifier == ChordModifiers.Ctrl || modifier == ChordModifiers.Alt;
        }

        private static string MouseStorageName(MouseInput mouse)
        {
            switch (mouse)
            {
                case MouseInput.WheelUp: return WheelUp;
                case MouseInput.WheelDown: return WheelDown;
                default: return MouseButtonPrefix + (int)mouse;
            }
        }

        private static bool TryParseMouse(string text, out MouseInput mouse)
        {
            mouse = MouseInput.None;
            if (string.Equals(text, WheelUp, StringComparison.OrdinalIgnoreCase))
            {
                mouse = MouseInput.WheelUp;
                return true;
            }
            if (string.Equals(text, WheelDown, StringComparison.OrdinalIgnoreCase))
            {
                mouse = MouseInput.WheelDown;
                return true;
            }
            if (!text.StartsWith(MouseButtonPrefix, StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(text.Substring(MouseButtonPrefix.Length), out int button)
                || button < (int)MouseInput.Left || button > (int)MouseInput.Button5)
            {
                return false;
            }
            mouse = (MouseInput)button;
            return true;
        }

        private static string MouseDisplayName(MouseInput mouse)
        {
            switch (mouse)
            {
                case MouseInput.Left: return "Left Mouse";
                case MouseInput.Right: return "Right Mouse";
                case MouseInput.Middle: return "Middle Mouse";
                case MouseInput.WheelUp: return "Wheel Up";
                case MouseInput.WheelDown: return "Wheel Down";
                default: return "Mouse " + (int)mouse;
            }
        }

        private static string MouseShortName(MouseInput mouse)
        {
            switch (mouse)
            {
                case MouseInput.Left: return "LMB";
                case MouseInput.Right: return "RMB";
                case MouseInput.Middle: return "MMB";
                case MouseInput.WheelUp: return "MWU";
                case MouseInput.WheelDown: return "MWD";
                default: return "M" + (int)mouse;
            }
        }

        private static string KeyDisplayName(Key key)
        {
            switch (key)
            {
                case Key.Escape: return "Esc";
                case Key.LeftArrow: return "Left";
                case Key.RightArrow: return "Right";
                case Key.UpArrow: return "Up";
                case Key.DownArrow: return "Down";
                case Key.PageUp: return "PgUp";
                case Key.PageDown: return "PgDn";
                case Key.Delete: return "Del";
                case Key.Insert: return "Ins";
                case Key.CapsLock: return "Caps";
                case Key.NumpadEnter: return "Num Enter";
                case Key.NumpadDivide: return "Num /";
                case Key.NumpadMultiply: return "Num *";
                case Key.NumpadPlus: return "Num +";
                case Key.NumpadMinus: return "Num -";
                case Key.NumpadPeriod: return "Num .";
                case Key.NumpadEquals: return "Num =";
            }
            string name = key.ToString();
            if (name.StartsWith(DigitPrefix, StringComparison.Ordinal))
            {
                return name.Substring(DigitPrefix.Length);
            }
            if (name.StartsWith(NumpadPrefix, StringComparison.Ordinal))
            {
                return "Num " + name.Substring(NumpadPrefix.Length);
            }
            if (IsLayoutDependent(key))
            {
                string layoutName = LayoutKeyName?.Invoke(key);
                return string.IsNullOrEmpty(layoutName) ? PunctuationName(key, name) : layoutName.ToUpperInvariant();
            }
            return name;
        }

        private static string KeyShortName(Key key)
        {
            switch (key)
            {
                case Key.Space: return "Spc";
                case Key.Enter: return "Ent";
                case Key.Backspace: return "Bksp";
                case Key.NumpadEnter: return "NEnt";
            }
            string name = key.ToString();
            if (name.StartsWith(NumpadPrefix, StringComparison.Ordinal))
            {
                return "N" + KeyDisplayName(key).Substring("Num ".Length);
            }
            return KeyDisplayName(key);
        }

        /// <summary>Letters and punctuation sit on different keys depending on the keyboard layout.</summary>
        private static bool IsLayoutDependent(Key key)
        {
            return (key >= Key.A && key <= Key.Z) || PunctuationName(key, null) != null
                || (key >= Key.OEM1 && key <= Key.OEM5);
        }

        private static string PunctuationName(Key key, string fallback)
        {
            switch (key)
            {
                case Key.Backquote: return "`";
                case Key.Quote: return "'";
                case Key.Semicolon: return ";";
                case Key.Comma: return ",";
                case Key.Period: return ".";
                case Key.Slash: return "/";
                case Key.Backslash: return "\\";
                case Key.LeftBracket: return "[";
                case Key.RightBracket: return "]";
                case Key.Minus: return "-";
                case Key.Equals: return "=";
                default: return fallback;
            }
        }
    }
}
