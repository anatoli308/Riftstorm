using System;
using System.Collections.Generic;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// What sits on the action bars of one character: for every slot of every bar an ability, a
    /// usable item or nothing. Pure model; <see cref="PlayerSpellInput"/> owns the instance of
    /// the local player and <see cref="ActionBarLoadoutStorage"/> turns it into text.
    /// </summary>
    public sealed class ActionBarLoadout
    {
        /// <summary>Number of action bars.</summary>
        public const int BarCount = 2;

        /// <summary>Number of slots of all bars together.</summary>
        public const int TotalSlotCount = GameActions.ActionBarSlotCount + GameActions.ActionBarRightSlotCount;

        private readonly ActionSlotContent[][] m_Bars =
        {
            new ActionSlotContent[GameActions.ActionBarSlotCount],
            new ActionSlotContent[GameActions.ActionBarRightSlotCount],
        };

        /// <summary>Number of slots of <paramref name="bar"/>; 0 for an unknown bar.</summary>
        public static int SlotCount(ActionBarId bar)
        {
            switch (bar)
            {
                case ActionBarId.Bottom: return GameActions.ActionBarSlotCount;
                case ActionBarId.Right: return GameActions.ActionBarRightSlotCount;
                default: return 0;
            }
        }

        /// <summary>True when <paramref name="slot"/> names an existing slot.</summary>
        public static bool IsValid(ActionSlotRef slot)
        {
            return slot.Index >= 0 && slot.Index < SlotCount(slot.Bar);
        }

        /// <summary>Content of <paramref name="slot"/>; empty for a slot that does not exist.</summary>
        public ActionSlotContent Get(ActionSlotRef slot)
        {
            return IsValid(slot) ? m_Bars[(int)slot.Bar][slot.Index] : ActionSlotContent.Empty;
        }

        /// <summary>Puts <paramref name="content"/> on <paramref name="slot"/>.</summary>
        /// <returns>True when the slot exists and its content changed.</returns>
        public bool Set(ActionSlotRef slot, ActionSlotContent content)
        {
            if (!IsValid(slot) || m_Bars[(int)slot.Bar][slot.Index].Equals(content))
            {
                return false;
            }
            m_Bars[(int)slot.Bar][slot.Index] = content;
            return true;
        }

        /// <summary>
        /// Exchanges the contents of two slots, on one bar or across bars; with an empty target
        /// this moves the source.
        /// </summary>
        /// <returns>True when both slots exist, differ and at least one of them changed.</returns>
        public bool Swap(ActionSlotRef first, ActionSlotRef second)
        {
            if (!IsValid(first) || !IsValid(second) || first == second)
            {
                return false;
            }
            ActionSlotContent firstContent = Get(first);
            ActionSlotContent secondContent = Get(second);
            if (firstContent.Equals(secondContent))
            {
                return false;
            }
            m_Bars[(int)first.Bar][first.Index] = secondContent;
            m_Bars[(int)second.Bar][second.Index] = firstContent;
            return true;
        }

        /// <summary>Empties every slot.</summary>
        public void Clear()
        {
            for (int bar = 0; bar < m_Bars.Length; bar++)
            {
                Array.Clear(m_Bars[bar], 0, m_Bars[bar].Length);
            }
        }

        /// <summary>
        /// Replaces a whole bar by abilities, slot by slot; entries of 0 or less and slots beyond
        /// <paramref name="spellEntries"/> become empty.
        /// </summary>
        public void SetAbilities(ActionBarId bar, IReadOnlyList<int> spellEntries)
        {
            int count = SlotCount(bar);
            for (int index = 0; index < count; index++)
            {
                int entry = spellEntries != null && index < spellEntries.Count ? spellEntries[index] : 0;
                m_Bars[(int)bar][index] = ActionSlotContent.Ability(entry);
            }
        }

        /// <summary>Empties every slot whose content <paramref name="keep"/> rejects.</summary>
        /// <param name="keep">Decides for a non-empty content whether it stays.</param>
        /// <param name="changed">Receives the emptied slots; may be <c>null</c>.</param>
        /// <returns>Number of emptied slots.</returns>
        public int RemoveWhereNot(Func<ActionSlotContent, bool> keep, List<ActionSlotRef> changed = null)
        {
            int removed = 0;
            for (int bar = 0; bar < m_Bars.Length; bar++)
            {
                ActionSlotContent[] slots = m_Bars[bar];
                for (int index = 0; index < slots.Length; index++)
                {
                    if (slots[index].IsEmpty || keep(slots[index]))
                    {
                        continue;
                    }
                    slots[index] = ActionSlotContent.Empty;
                    changed?.Add(new ActionSlotRef((ActionBarId)bar, index));
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>Empties every ability slot whose spell <paramref name="isKnown"/> rejects; items stay.</summary>
        /// <param name="isKnown">Whether the character has learned a spell entry.</param>
        /// <param name="changed">Receives the emptied slots; may be <c>null</c>.</param>
        /// <returns>Number of emptied slots.</returns>
        public int ClearUnknownAbilities(Func<int, bool> isKnown, List<ActionSlotRef> changed = null)
        {
            int removed = 0;
            for (int bar = 0; bar < m_Bars.Length; bar++)
            {
                ActionSlotContent[] slots = m_Bars[bar];
                for (int index = 0; index < slots.Length; index++)
                {
                    if (!slots[index].IsAbility || isKnown(slots[index].Id))
                    {
                        continue;
                    }
                    slots[index] = ActionSlotContent.Empty;
                    changed?.Add(new ActionSlotRef((ActionBarId)bar, index));
                    removed++;
                }
            }
            return removed;
        }
    }
}
