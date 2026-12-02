using System;
using System.Collections.Generic;
using Riftstorm.Game.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Menu
{
    /// <summary>
    /// Key bindings page of the in-game menu: every action of <see cref="GameActions"/> grouped by
    /// category, with a button for its primary and its secondary binding. A left click on a button
    /// captures the next key or mouse button (with the held modifiers), a right click clears the
    /// binding. Changes apply and are stored at once (<see cref="GameInput.Bindings"/>).
    /// </summary>
    internal sealed class KeyBindingsPage
    {
        private const string DefaultHint =
            "Click a binding to change it, right-click to clear it. Left click is reserved for selecting and the interface.";
        private const string LeftMouseReason = "Left click is reserved for selecting and the interface.";
        private const string EscapeReason = "Escape always cancels and opens the menu; use the second binding for another key.";
        private const string CapturePrompt = "Press a key...";
        private const float NameColumnWidth = 210f;
        private const float ButtonGap = 6f;

        private static readonly string[] s_CategoryNames =
        {
            "Movement", "Combat", "Action Bar", "Action Bar 2", "Targeting", "Interface", "Chat", "Camera / Misc",
        };

        private sealed class Row
        {
            public GameAction Action;
            public Label Primary;
            public Label Secondary;
            public Label Message;
        }

        private readonly GameMenuConfig m_Config;
        private readonly MenuConfirmDialog m_Confirm;
        private readonly List<Row> m_Rows = new(32);
        private readonly Label m_Status;

        private Row m_CaptureRow;
        private BindingSlot m_CaptureSlot;
        private int m_CaptureStartFrame = -1;
        private int m_CaptureEndFrame = -1;
        private Row m_MessageRow;
        private float m_MessageUntil;

        /// <summary>The panel of the page; shown and hidden by the menu.</summary>
        public VisualElement Panel { get; }

        /// <summary>True while the page waits for the key of a new binding.</summary>
        public bool IsCapturing => m_CaptureRow != null;

        /// <summary>Builds the page from the registry.</summary>
        /// <param name="config">Menu layout.</param>
        /// <param name="confirm">Dialog that asks before all bindings are reset.</param>
        /// <param name="onClose">Runs when the player leaves the page.</param>
        public KeyBindingsPage(GameMenuConfig config, MenuConfirmDialog confirm, Action onClose)
        {
            m_Config = config;
            m_Confirm = confirm;
            Panel = GameMenuWidgets.BuildPanel("menu-keybindings", "Key Bindings", config.keyBindingsWidth, config);

            Panel.Add(BuildColumnCaptions());
            ScrollView list = new(ScrollViewMode.Vertical) { name = "menu-keybindings-list" };
            list.style.height = config.keyBindingsListHeight;
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Panel.Add(list);
            BuildRows(list);

            m_Status = GameMenuWidgets.BuildText(DefaultHint, config.rowFontSize - 1f, GameMenuWidgets.MutedColor);
            m_Status.name = "menu-keybindings-status";
            m_Status.style.marginTop = config.padding * 0.5f;
            m_Status.style.minHeight = 2f * config.rowFontSize + 6f;
            Panel.Add(m_Status);

            VisualElement footer = GameMenuWidgets.BuildFooter(config.padding * 0.5f);
            footer.Add(GameMenuWidgets.BuildButton("menu-keybindings-reset", "Reset All To Defaults", config.footerButtonWidth + 40f,
                config.footerButtonHeight, config.buttonFontSize, AskReset));
            footer.Add(GameMenuWidgets.BuildButton("menu-keybindings-close", "Back", config.footerButtonWidth,
                config.footerButtonHeight, config.buttonFontSize, onClose));
            Panel.Add(footer);
            Refresh();
        }

        /// <summary>Writes the current binding onto every button.</summary>
        public void Refresh()
        {
            KeyBindingStore bindings = GameInput.Bindings;
            for (int index = 0; index < m_Rows.Count; index++)
            {
                Row row = m_Rows[index];
                WriteButton(row, BindingSlot.Primary, bindings);
                WriteButton(row, BindingSlot.Secondary, bindings);
            }
        }

        /// <summary>Per frame while the page is open: takes the captured key and ends the conflict message.</summary>
        public void Update()
        {
            if (m_MessageRow != null && Time.unscaledTime >= m_MessageUntil)
            {
                m_MessageRow.Message.text = string.Empty;
                m_MessageRow = null;
            }
            if (m_CaptureRow == null || Time.frameCount == m_CaptureStartFrame
                || !GameInput.TryReadPressedChord(out InputChord chord))
            {
                return;
            }
            Row row = m_CaptureRow;
            BindingSlot slot = m_CaptureSlot;
            EndCapture();
            ApplyCaptured(row, slot, chord);
        }

        /// <summary>Stops waiting for a key without changing anything, e.g. when the page closes.</summary>
        public void EndCapture()
        {
            if (m_CaptureRow == null)
            {
                return;
            }
            m_CaptureRow = null;
            m_CaptureEndFrame = Time.frameCount;
            GameInput.CaptureActive = false;
            m_Status.text = DefaultHint;
            Refresh();
        }

        private void ApplyCaptured(Row row, BindingSlot slot, InputChord chord)
        {
            RebindResult result = GameInput.Bindings.Rebind(row.Action, slot, chord);
            switch (result.Status)
            {
                case RebindStatus.Bound:
                    if (result.Displaced != null)
                    {
                        ShowRowMessage(row, $"Was bound to {result.Displaced.DisplayName}");
                    }
                    break;
                case RebindStatus.LeftMouseReserved:
                    m_Status.text = LeftMouseReason;
                    break;
                case RebindStatus.EscapeReserved:
                    m_Status.text = "Cancelled. " + DefaultHint;
                    break;
                default:
                    m_Status.text = "That key cannot be bound.";
                    break;
            }
        }

        private void BeginCapture(Row row, BindingSlot slot)
        {
            if (m_Confirm.IsOpen)
            {
                return;
            }
            EndCapture();
            if (!row.Action.CanRebind(slot))
            {
                m_Status.text = row.Action == GameActions.WorldSelect ? LeftMouseReason : EscapeReason;
                return;
            }
            m_CaptureRow = row;
            m_CaptureSlot = slot;
            m_CaptureStartFrame = Time.frameCount;
            GameInput.CaptureActive = true;
            ButtonOf(row, slot).text = CapturePrompt;
            m_Status.text = $"Press a key or mouse button for \"{row.Action.DisplayName}\" (Esc to cancel).";
        }

        private void Unbind(Row row, BindingSlot slot)
        {
            // Der Rechtsklick, der gerade als neue Belegung gefangen wurde, loescht nicht.
            if (IsCapturing || m_Confirm.IsOpen || Time.frameCount <= m_CaptureEndFrame + 1 || !row.Action.CanRebind(slot))
            {
                return;
            }
            GameInput.Bindings.Unbind(row.Action, slot);
        }

        private void AskReset()
        {
            EndCapture();
            m_Confirm.Show("Reset all key bindings to their defaults?", "Reset", () => GameInput.Bindings.ResetToDefaults());
        }

        private void ShowRowMessage(Row row, string message)
        {
            if (m_MessageRow != null)
            {
                m_MessageRow.Message.text = string.Empty;
            }
            row.Message.text = message;
            m_MessageRow = row;
            m_MessageUntil = Time.unscaledTime + m_Config.conflictMessageSeconds;
        }

        private void WriteButton(Row row, BindingSlot slot, KeyBindingStore bindings)
        {
            if (row == m_CaptureRow && slot == m_CaptureSlot)
            {
                return;
            }
            Label button = ButtonOf(row, slot);
            InputChord chord = bindings.Get(row.Action, slot);
            bool canRebind = row.Action.CanRebind(slot);
            button.text = chord.IsNone ? (canRebind ? "-" : string.Empty) : InputChordText.ToDisplay(chord);
            button.style.color = new StyleColor(canRebind ? HudStyle.AccentGold : GameMenuWidgets.MutedColor);
        }

        private static Label ButtonOf(Row row, BindingSlot slot) => slot == BindingSlot.Primary ? row.Primary : row.Secondary;

        private VisualElement BuildColumnCaptions()
        {
            VisualElement captions = new() { name = "menu-keybindings-captions" };
            captions.style.flexDirection = FlexDirection.Row;
            captions.style.marginBottom = 4f;
            Label action = GameMenuWidgets.BuildText("Action", m_Config.rowFontSize, GameMenuWidgets.MutedColor);
            action.style.flexGrow = 1f;
            captions.Add(action);
            captions.Add(BuildCaption("Key 1"));
            captions.Add(BuildCaption("Key 2"));
            // Platz des vertikalen Scrollers der Liste darunter.
            captions.style.paddingRight = 16f;
            return captions;
        }

        private Label BuildCaption(string text)
        {
            Label caption = GameMenuWidgets.BuildText(text, m_Config.rowFontSize, GameMenuWidgets.MutedColor);
            caption.style.width = m_Config.bindingButtonWidth;
            caption.style.marginLeft = ButtonGap;
            caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            return caption;
        }

        private void BuildRows(ScrollView list)
        {
            IReadOnlyList<GameAction> actions = GameActions.All;
            for (int category = 0; category < s_CategoryNames.Length; category++)
            {
                bool hasHeader = false;
                for (int index = 0; index < actions.Count; index++)
                {
                    if ((int)actions[index].Category != category)
                    {
                        continue;
                    }
                    if (!hasHeader)
                    {
                        list.Add(BuildCategoryHeader(s_CategoryNames[category]));
                        hasHeader = true;
                    }
                    list.Add(BuildRow(actions[index]));
                }
            }
        }

        private Label BuildCategoryHeader(string text)
        {
            Label header = GameMenuWidgets.BuildText(text, m_Config.rowFontSize, Color.white);
            header.name = "menu-keybindings-category";
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginTop = 8f;
            header.style.marginBottom = 2f;
            return header;
        }

        private VisualElement BuildRow(GameAction action)
        {
            VisualElement element = new() { name = "menu-keybinding-" + action.Id };
            element.style.flexDirection = FlexDirection.Row;
            element.style.alignItems = Align.Center;
            element.style.height = m_Config.bindingRowHeight;

            Label name = GameMenuWidgets.BuildText(action.DisplayName, m_Config.rowFontSize, GameMenuWidgets.TextColor);
            name.style.width = NameColumnWidth;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            element.Add(name);

            Row row = new() { Action = action };
            row.Message = GameMenuWidgets.BuildText(string.Empty, m_Config.rowFontSize - 2f, HudStyle.AccentGold);
            row.Message.name = "menu-keybinding-message";
            row.Message.style.flexGrow = 1f;
            row.Message.style.flexShrink = 1f;
            row.Message.style.whiteSpace = WhiteSpace.NoWrap;
            row.Message.style.overflow = Overflow.Hidden;
            element.Add(row.Message);

            row.Primary = BuildBindingButton(row, BindingSlot.Primary);
            row.Secondary = BuildBindingButton(row, BindingSlot.Secondary);
            element.Add(row.Primary);
            element.Add(row.Secondary);
            m_Rows.Add(row);
            return element;
        }

        private Label BuildBindingButton(Row row, BindingSlot slot)
        {
            Label button = GameMenuWidgets.BuildButton(
                slot == BindingSlot.Primary ? "menu-keybinding-primary" : "menu-keybinding-secondary", string.Empty,
                m_Config.bindingButtonWidth, m_Config.bindingRowHeight - 4f, m_Config.rowFontSize, () => BeginCapture(row, slot));
            button.style.marginLeft = ButtonGap;
            button.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == (int)MouseButton.RightMouse)
                {
                    Unbind(row, slot);
                }
            });
            return button;
        }
    }
}
