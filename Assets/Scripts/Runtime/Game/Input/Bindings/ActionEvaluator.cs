using System.Collections.Generic;

namespace Riftstorm.Game.Input
{
    /// <summary>What the keyboard and the mouse report in the current frame.</summary>
    public interface IInputSource
    {
        /// <summary>Modifiers held right now.</summary>
        ChordModifiers HeldModifiers { get; }

        /// <summary>True in the frame the key or mouse input of <paramref name="input"/> went down; modifiers are not looked at.</summary>
        bool WasPressed(InputChord input);

        /// <summary>True while the key or mouse button of <paramref name="input"/> is down; modifiers are not looked at.</summary>
        bool IsHeld(InputChord input);
    }

    /// <summary>
    /// Turns the device state of a frame into the state of every action: pressed this frame and
    /// held. A hold starts with a press that satisfies the modifier rule and lasts until the key is
    /// released, whatever happens to the modifiers meanwhile; an action that the context blocks is
    /// released and needs a new press.
    /// </summary>
    public sealed class ActionEvaluator
    {
        private readonly IReadOnlyList<GameAction> m_Actions;
        private readonly KeyBindingStore m_Store;
        private readonly bool[] m_Pressed;
        private readonly bool[] m_Held;
        private readonly InputChord[] m_Fired;

        /// <summary>Creates the evaluator for <paramref name="actions"/> bound by <paramref name="store"/>.</summary>
        public ActionEvaluator(IReadOnlyList<GameAction> actions, KeyBindingStore store)
        {
            m_Actions = actions;
            m_Store = store;
            m_Pressed = new bool[actions.Count];
            m_Held = new bool[actions.Count];
            m_Fired = new InputChord[actions.Count];
        }

        /// <summary>True in the frame a binding of <paramref name="action"/> was pressed.</summary>
        public bool WasPressed(GameAction action) => m_Pressed[action.Index];

        /// <summary>True from the press of <paramref name="action"/> until its key is released.</summary>
        public bool IsHeld(GameAction action) => m_Held[action.Index];

        /// <summary>The binding that pressed <paramref name="action"/> last.</summary>
        public InputChord FiredChord(GameAction action) => m_Fired[action.Index];

        /// <summary>Evaluates one frame.</summary>
        /// <param name="source">Device state of the frame.</param>
        /// <param name="typing">True while a text field has the keyboard.</param>
        /// <param name="menuOpen">True while the game menu is open.</param>
        public void Tick(IInputSource source, bool typing, bool menuOpen)
        {
            ChordModifiers held = source.HeldModifiers;
            IReadOnlyList<InputChord> bound = m_Store.BoundChords;
            for (int index = 0; index < m_Actions.Count; index++)
            {
                GameAction action = m_Actions[index];
                m_Pressed[index] = false;
                if (!ChordMatcher.Allowed(action, typing, menuOpen))
                {
                    m_Held[index] = false;
                    continue;
                }
                if (TryPress(source, held, bound, m_Store.Get(action, BindingSlot.Primary), index)
                    || TryPress(source, held, bound, m_Store.Get(action, BindingSlot.Secondary), index))
                {
                    continue;
                }
                if (m_Held[index])
                {
                    m_Held[index] = source.IsHeld(m_Fired[index]);
                }
            }
        }

        private bool TryPress(IInputSource source, ChordModifiers held, IReadOnlyList<InputChord> bound, InputChord chord, int index)
        {
            if (chord.IsNone || !source.WasPressed(chord) || !ChordMatcher.Fires(chord, held, bound))
            {
                return false;
            }
            m_Pressed[index] = true;
            m_Held[index] = !chord.IsWheel;
            m_Fired[index] = chord;
            return true;
        }

        /// <summary>Ends every press and hold, e.g. while the next key is captured as a binding.</summary>
        public void ReleaseAll()
        {
            for (int index = 0; index < m_Actions.Count; index++)
            {
                m_Pressed[index] = false;
                m_Held[index] = false;
            }
        }
    }
}
