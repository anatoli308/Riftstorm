using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Input
{
    /// <summary>Outcome of <see cref="KeyBindingStore.Rebind"/>.</summary>
    public enum RebindStatus
    {
        /// <summary>The binding was set.</summary>
        Bound = 0,
        /// <summary>The binding of this action cannot be changed.</summary>
        ActionFixed = 1,
        /// <summary>The left mouse button belongs to the world and the interface.</summary>
        LeftMouseReserved = 2,
        /// <summary>Escape always cancels and opens the game menu.</summary>
        EscapeReserved = 3,
        /// <summary>The combination names no key that can be bound.</summary>
        Invalid = 4,
    }

    /// <summary>What <see cref="KeyBindingStore.Rebind"/> did.</summary>
    public readonly struct RebindResult
    {
        /// <summary>Whether the binding was set, or why not.</summary>
        public readonly RebindStatus Status;

        /// <summary>The action that lost the combination to the new binding, or <c>null</c>.</summary>
        public readonly GameAction Displaced;

        /// <summary>Creates a result.</summary>
        public RebindResult(RebindStatus status, GameAction displaced = null)
        {
            Status = status;
            Displaced = displaced;
        }
    }

    /// <summary>
    /// Current bindings of every action in <see cref="GameActions"/>: the defaults with the
    /// player's changes on top. Only the changes are written (<see cref="ToJson"/>), so an action
    /// added later appears with its default and an id that no longer exists is ignored.
    /// </summary>
    public sealed class KeyBindingStore
    {
        private const int FormatVersion = 1;
        private const string VersionField = "version";
        private const string BindingsField = "bindings";

        private readonly IReadOnlyList<GameAction> m_Actions;
        private readonly InputChord[] m_Primary;
        private readonly InputChord[] m_Secondary;
        private readonly List<InputChord> m_BoundChords = new(64);
        private readonly Dictionary<string, GameAction> m_ById;

        /// <summary>Raised after any binding changed.</summary>
        public event Action Changed;

        /// <summary>Creates a store with the default bindings of <paramref name="actions"/>.</summary>
        /// <param name="actions">The registry; <see cref="GameAction.Index"/> must match the position.</param>
        public KeyBindingStore(IReadOnlyList<GameAction> actions)
        {
            m_Actions = actions;
            m_Primary = new InputChord[actions.Count];
            m_Secondary = new InputChord[actions.Count];
            m_ById = new Dictionary<string, GameAction>(actions.Count);
            for (int index = 0; index < actions.Count; index++)
            {
                m_ById[actions[index].Id] = actions[index];
            }
            ApplyDefaults();
            RebuildBoundChords();
        }

        /// <summary>Every bound combination of every action; input of the modifier rule (<see cref="ChordMatcher"/>).</summary>
        public IReadOnlyList<InputChord> BoundChords => m_BoundChords;

        /// <summary>The current binding of <paramref name="action"/> in <paramref name="slot"/>.</summary>
        public InputChord Get(GameAction action, BindingSlot slot)
        {
            return slot == BindingSlot.Primary ? m_Primary[action.Index] : m_Secondary[action.Index];
        }

        /// <summary>The binding an action bar slot or a hint shows: the primary one, else the secondary.</summary>
        public InputChord GetShown(GameAction action)
        {
            InputChord primary = m_Primary[action.Index];
            return primary.IsNone ? m_Secondary[action.Index] : primary;
        }

        /// <summary>True when both actions are bound to one identical combination.</summary>
        public bool SharesBinding(GameAction first, GameAction second)
        {
            return Matches(m_Primary[first.Index], second) || Matches(m_Secondary[first.Index], second);
        }

        /// <summary>
        /// Binds <paramref name="chord"/>. Another action of the same context that used the
        /// combination loses it (<see cref="RebindResult.Displaced"/>); the empty combination unbinds.
        /// </summary>
        public RebindResult Rebind(GameAction action, BindingSlot slot, InputChord chord)
        {
            if (!action.CanRebind(slot))
            {
                return new RebindResult(RebindStatus.ActionFixed);
            }
            if (chord.Mouse == MouseInput.Left)
            {
                return new RebindResult(RebindStatus.LeftMouseReserved);
            }
            if (chord.Key == Key.Escape)
            {
                return new RebindResult(RebindStatus.EscapeReserved);
            }
            if (InputChord.IsModifierKey(chord.Key))
            {
                return new RebindResult(RebindStatus.Invalid);
            }

            GameAction displaced = chord.IsNone ? null : RemoveFromContext(action, slot, chord);
            Set(action, slot, chord);
            RebuildBoundChords();
            Changed?.Invoke();
            return new RebindResult(RebindStatus.Bound, displaced);
        }

        /// <summary>Removes the binding in <paramref name="slot"/>; fixed bindings stay.</summary>
        public void Unbind(GameAction action, BindingSlot slot) => Rebind(action, slot, InputChord.None);

        /// <summary>Puts every action back on its default bindings.</summary>
        public void ResetToDefaults()
        {
            ApplyDefaults();
            RebuildBoundChords();
            Changed?.Invoke();
        }

        /// <summary>The changed bindings as JSON: <c>{"version":1,"bindings":{"id":["primary","secondary"]}}</c>.</summary>
        public string ToJson()
        {
            JObject bindings = new();
            for (int index = 0; index < m_Actions.Count; index++)
            {
                GameAction action = m_Actions[index];
                if (m_Primary[index] == action.DefaultPrimary && m_Secondary[index] == action.DefaultSecondary)
                {
                    continue;
                }
                bindings[action.Id] = new JArray(
                    InputChordText.ToStorage(m_Primary[index]), InputChordText.ToStorage(m_Secondary[index]));
            }
            return new JObject { [VersionField] = FormatVersion, [BindingsField] = bindings }.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>
        /// Replaces the bindings by the defaults plus the changes in <paramref name="json"/>.
        /// Unknown ids, fixed bindings, unreadable combinations and broken text are ignored.
        /// </summary>
        public void LoadJson(string json)
        {
            ApplyDefaults();
            foreach (KeyValuePair<string, JToken> entry in ReadBindings(json))
            {
                if (!m_ById.TryGetValue(entry.Key, out GameAction action) || entry.Value is not JArray chords)
                {
                    continue;
                }
                LoadSlot(action, BindingSlot.Primary, chords, 0);
                LoadSlot(action, BindingSlot.Secondary, chords, 1);
            }
            RebuildBoundChords();
            Changed?.Invoke();
        }

        private static JObject ReadBindings(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new JObject();
            }
            try
            {
                return JObject.Parse(json)[BindingsField] as JObject ?? new JObject();
            }
            catch (Newtonsoft.Json.JsonException)
            {
                return new JObject();
            }
        }

        private void LoadSlot(GameAction action, BindingSlot slot, JArray chords, int position)
        {
            if (position >= chords.Count || chords[position].Type != JTokenType.String || !action.CanRebind(slot)
                || !InputChordText.TryParse((string)chords[position], out InputChord chord)
                || chord.Mouse == MouseInput.Left || chord.Key == Key.Escape)
            {
                return;
            }
            if (!chord.IsNone)
            {
                RemoveFromContext(action, slot, chord);
            }
            Set(action, slot, chord);
        }

        /// <summary>Takes <paramref name="chord"/> away from whoever holds it in the context of <paramref name="action"/>.</summary>
        private GameAction RemoveFromContext(GameAction action, BindingSlot slot, InputChord chord)
        {
            GameAction displaced = null;
            for (int index = 0; index < m_Actions.Count; index++)
            {
                GameAction other = m_Actions[index];
                if (other.Context != action.Context)
                {
                    continue;
                }
                bool sameAction = other == action;
                if (m_Primary[index] == chord && !(sameAction && slot == BindingSlot.Primary) && other.CanRebind(BindingSlot.Primary))
                {
                    m_Primary[index] = InputChord.None;
                    displaced = sameAction ? displaced : other;
                }
                if (m_Secondary[index] == chord && !(sameAction && slot == BindingSlot.Secondary) && other.CanRebind(BindingSlot.Secondary))
                {
                    m_Secondary[index] = InputChord.None;
                    displaced = sameAction ? displaced : other;
                }
            }
            return displaced;
        }

        private bool Matches(InputChord chord, GameAction action)
        {
            return !chord.IsNone && (chord == m_Primary[action.Index] || chord == m_Secondary[action.Index]);
        }

        private void Set(GameAction action, BindingSlot slot, InputChord chord)
        {
            if (slot == BindingSlot.Primary)
            {
                m_Primary[action.Index] = chord;
            }
            else
            {
                m_Secondary[action.Index] = chord;
            }
        }

        private void ApplyDefaults()
        {
            for (int index = 0; index < m_Actions.Count; index++)
            {
                m_Primary[index] = m_Actions[index].DefaultPrimary;
                m_Secondary[index] = m_Actions[index].DefaultSecondary;
            }
        }

        private void RebuildBoundChords()
        {
            m_BoundChords.Clear();
            for (int index = 0; index < m_Actions.Count; index++)
            {
                if (!m_Primary[index].IsNone) { m_BoundChords.Add(m_Primary[index]); }
                if (!m_Secondary[index].IsNone) { m_BoundChords.Add(m_Secondary[index]); }
            }
        }
    }
}
