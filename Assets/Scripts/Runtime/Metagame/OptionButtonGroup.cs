using System;
using System.Collections.Generic;
using Riftstorm.Management.FontManagement;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>
    /// A row of buttons of which exactly one is selected (gender, head, class). Pure UI: it
    /// builds the buttons from labels, highlights the selected one and reports clicks.
    /// </summary>
    public sealed class OptionButtonGroup
    {
        private const string k_ButtonClass = "option-button";
        private const string k_SelectedClass = "selected";

        private readonly VisualElement m_Container;
        private readonly List<Button> m_Buttons = new();

        /// <summary>Raised with the index of the clicked option.</summary>
        public event Action<int> Selected;

        /// <summary>Number of options.</summary>
        public int Count => m_Buttons.Count;

        /// <summary>Creates the group inside <paramref name="container"/>; a missing container makes every call a no-op.</summary>
        public OptionButtonGroup(VisualElement container)
        {
            m_Container = container;
        }

        /// <summary>Replaces the options; nothing is selected afterwards.</summary>
        /// <param name="labels">One label per option.</param>
        public void SetOptions(IReadOnlyList<string> labels)
        {
            if (m_Container == null)
            {
                return;
            }
            m_Container.Clear();
            m_Buttons.Clear();
            for (int index = 0; index < labels.Count; index++)
            {
                int option = index;
                Button button = new(() => Selected?.Invoke(option)) { text = labels[index] };
                button.AddToClassList(k_ButtonClass);
                UIFonts.Apply(button, UIFonts.Body);
                m_Container.Add(button);
                m_Buttons.Add(button);
            }
        }

        /// <summary>Highlights the option with <paramref name="index"/> and clears the others.</summary>
        public void Select(int index)
        {
            for (int option = 0; option < m_Buttons.Count; option++)
            {
                m_Buttons[option].EnableInClassList(k_SelectedClass, option == index);
            }
        }
    }
}
