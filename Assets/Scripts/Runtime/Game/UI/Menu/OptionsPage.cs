using System;
using System.Collections.Generic;
using Riftstorm.Core.Settings;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Menu
{
    /// <summary>
    /// Options page of the in-game menu. Every option is one row with a label and its choices; the
    /// values live in the same settings services as the settings panel of the start screen
    /// (<see cref="ControlSettings"/>, <see cref="DisplaySettings"/>), so both show the same state.
    /// </summary>
    internal sealed class OptionsPage
    {
        private sealed class ChoiceRow
        {
            public Label[] Buttons;
            public Func<int> Selected;
        }

        private readonly GameMenuConfig m_Config;
        private readonly VisualElement m_Rows;
        private readonly List<ChoiceRow> m_ChoiceRows = new(4);

        /// <summary>The panel of the page; shown and hidden by the menu.</summary>
        public VisualElement Panel { get; }

        /// <summary>Builds the page with the options the client has.</summary>
        /// <param name="config">Menu layout.</param>
        /// <param name="onClose">Runs when the player leaves the page.</param>
        public OptionsPage(GameMenuConfig config, Action onClose)
        {
            m_Config = config;
            Panel = GameMenuWidgets.BuildPanel("menu-options", "Options", config.optionsWidth, config);
            m_Rows = new VisualElement { name = "menu-options-rows" };
            Panel.Add(m_Rows);

            ControlSettings controls = ServiceLocator.Get<ControlSettings>();
            DisplaySettings display = ServiceLocator.Get<DisplaySettings>();
            if (controls != null)
            {
                AddChoiceRow("movement", "Movement", new[] { "WASD", "MOUSE" },
                    () => controls.MovementScheme == MovementScheme.Mouse ? 1 : 0,
                    choice => controls.MovementScheme = choice == 1 ? MovementScheme.Mouse : MovementScheme.Keyboard);
            }
            if (display != null)
            {
                AddChoiceRow("weather", "Weather effects", new[] { "ON", "OFF" },
                    () => display.WeatherEffects ? 0 : 1,
                    choice => display.WeatherEffects = choice == 0);
                AddChoiceRow("rightbar", "Show right action bar", new[] { "ON", "OFF" },
                    () => display.ShowRightActionBar ? 0 : 1,
                    choice => display.ShowRightActionBar = choice == 0);
            }

            VisualElement footer = GameMenuWidgets.BuildFooter(config.padding);
            footer.style.justifyContent = Justify.FlexEnd;
            footer.Add(GameMenuWidgets.BuildButton("menu-options-close", "Back", config.footerButtonWidth,
                config.footerButtonHeight, config.buttonFontSize, onClose));
            Panel.Add(footer);
        }

        /// <summary>Reads every option again, e.g. when the page opens.</summary>
        public void Refresh()
        {
            for (int row = 0; row < m_ChoiceRows.Count; row++)
            {
                ChoiceRow choiceRow = m_ChoiceRows[row];
                int selected = choiceRow.Selected();
                for (int choice = 0; choice < choiceRow.Buttons.Length; choice++)
                {
                    bool isSelected = choice == selected;
                    choiceRow.Buttons[choice].style.backgroundColor =
                        new StyleColor(isSelected ? GameMenuWidgets.SelectedColor : HudStyle.SlotBackground);
                    choiceRow.Buttons[choice].style.color = new StyleColor(isSelected ? Color.white : HudStyle.AccentGold);
                }
            }
        }

        /// <summary>Adds an option with a fixed set of choices, one of which is selected.</summary>
        /// <param name="name">Element name suffix of the row.</param>
        /// <param name="label">Text of the row.</param>
        /// <param name="choices">Texts of the choices.</param>
        /// <param name="selected">Index of the choice that is in effect.</param>
        /// <param name="select">Puts the choice with that index into effect.</param>
        private void AddChoiceRow(string name, string label, string[] choices, Func<int> selected, Action<int> select)
        {
            VisualElement row = new() { name = "menu-option-" + name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = m_Config.optionRowHeight;

            Label text = GameMenuWidgets.BuildText(label, m_Config.rowFontSize, GameMenuWidgets.TextColor);
            text.style.flexGrow = 1f;
            row.Add(text);

            ChoiceRow choiceRow = new() { Buttons = new Label[choices.Length], Selected = selected };
            for (int index = 0; index < choices.Length; index++)
            {
                int choice = index;
                Label button = GameMenuWidgets.BuildButton($"menu-option-{name}-{index}", choices[index],
                    m_Config.optionChoiceWidth, m_Config.optionRowHeight - 8f, m_Config.rowFontSize, () =>
                    {
                        select(choice);
                        Refresh();
                    });
                button.style.marginLeft = 6f;
                // Der Hover-Stil des Buttons wuerde die Markierung der Auswahl ueberschreiben.
                button.RegisterCallback<PointerLeaveEvent>(_ => Refresh());
                choiceRow.Buttons[index] = button;
                row.Add(button);
            }
            m_ChoiceRows.Add(choiceRow);
            m_Rows.Add(row);
        }
    }
}
