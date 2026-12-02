using System.Collections.Generic;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// The rules that decide whether a bound combination fires, as pure functions.
    /// </summary>
    public static class ChordMatcher
    {
        /// <summary>
        /// Modifier rule: a binding fires when all of its modifiers are held and no other bound
        /// combination on the same key asks for more of the held modifiers. So "1" still fires
        /// while an unrelated Shift is held, but not when "Shift+1" is bound to something.
        /// </summary>
        /// <param name="binding">The binding whose key was just pressed.</param>
        /// <param name="held">Modifiers held at that moment.</param>
        /// <param name="boundChords">Every bound combination of every action.</param>
        public static bool Fires(InputChord binding, ChordModifiers held, IReadOnlyList<InputChord> boundChords)
        {
            if (binding.IsNone || (binding.Modifiers & held) != binding.Modifiers)
            {
                return false;
            }
            if (binding.Modifiers == held)
            {
                return true;
            }
            for (int index = 0; index < boundChords.Count; index++)
            {
                InputChord other = boundChords[index];
                bool asksForMore = other.Modifiers != binding.Modifiers
                    && (other.Modifiers & binding.Modifiers) == binding.Modifiers;
                if (asksForMore && other.SameInput(binding) && (other.Modifiers & held) == other.Modifiers)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Context rule: while a text field has the keyboard or the game menu is open, only the
        /// actions flagged for that situation fire.
        /// </summary>
        /// <param name="action">Action to test.</param>
        /// <param name="typing">True while a text field has the keyboard.</param>
        /// <param name="menuOpen">True while the game menu or one of its pages is open.</param>
        public static bool Allowed(GameAction action, bool typing, bool menuOpen)
        {
            return (!typing || action.WorksWhileTyping) && (!menuOpen || action.WorksInMenu);
        }
    }
}
