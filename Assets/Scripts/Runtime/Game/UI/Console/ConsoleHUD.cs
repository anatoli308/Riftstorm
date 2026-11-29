using System.Collections.Generic;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Console
{
    /// <summary>
    /// World chat and local console view with a scrollable backlog and Enter/Escape input.
    /// Layout is loaded from <see cref="ConsoleConfig"/>.
    /// </summary>
    /// <remarks>
    /// Reines UI mit lokalem <see cref="ConsoleLog"/> als Datenquelle und
    /// <see cref="ConsoleLog.SubmitCommand(string)"/> als Submission-Hook. Der
    /// <see cref="ConsoleManager"/> abonniert <see cref="ConsoleLog.CommandSubmitted"/>
    /// und antwortet ueber <see cref="ConsoleLog.Add(string, ConsoleChannel)"/>.
    /// </remarks>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ConsoleHUD : MonoBehaviour
    {
        private static readonly Color k_ColorStandard = new(0.92f, 0.92f, 0.92f, 1f);
        private static readonly Color k_ColorError = new(0.95f, 0.30f, 0.30f, 1f);
        private static readonly Color k_ColorWarning = new(0.95f, 0.85f, 0.30f, 1f);
        private static readonly Color k_ColorSystem = new(0.70f, 0.70f, 0.70f, 1f);
        private static readonly Color k_ColorCommand = new(0.45f, 0.85f, 0.95f, 1f);
        private static readonly Color k_ColorChat = new(0.60f, 0.75f, 1.00f, 1f);

        private UIDocument m_Document;
        private ConsoleConfig m_Config;

        private VisualElement m_Root;
        private VisualElement m_Panel;
        private ScrollView m_LogView;
        private VisualElement m_InputRow;
        private TextField m_InputField;
        private VisualElement m_EnterButton;

        private InputAction m_ToggleAction;
        private bool m_InputActive;
        // The Enter key that opens the input must not submit it in the same frame.
        private int m_InputOpenedFrame = -1;

        private void OnEnable()
        {
            m_Document = GetComponent<UIDocument>();
            m_Root = m_Document != null ? m_Document.rootVisualElement : null;
            if (m_Root == null)
            {
                Debug.LogError("[ConsoleHUD] UIDocument hat kein rootVisualElement. Source Asset + PanelSettings am UIDocument-Component pruefen.");
                return;
            }

            m_Config = ConsoleConfigLoader.Load();
            ConsoleLog.SetMaxLines(m_Config.logMaxLines);

            BuildVisualTree();
            HydrateBacklog();
            ConsoleLog.LineAppended += OnLineAppended;
            ConsoleLog.Cleared += OnLogCleared;

            // Enter/NumpadEnter togglet den Chat-Input. Im aktiven Zustand wird
            // dieselbe Aktion vom TextField-KeyDown-Hook konsumiert (Submit/Close),
            // damit das InputAction-Performed hier nichts mehr macht.
            m_ToggleAction = new(name: "ServerChatToggle", binding: "<Keyboard>/enter");
            m_ToggleAction.AddBinding("<Keyboard>/numpadEnter");
            m_ToggleAction.performed += OnToggleActionPerformed;
            m_ToggleAction.Enable();

            // Persistente Chat-Optik: Panel + Log sind immer sichtbar, nur die
            // Input-Row togglet (WoW-Style). m_Config.openOnStart bleibt nur als
            // Hinweis, ob der Cursor direkt im Eingabefeld stehen soll.
            SetInputActive(m_Config.openOnStart);
        }

        private void OnDisable()
        {
            ConsoleLog.LineAppended -= OnLineAppended;
            ConsoleLog.Cleared -= OnLogCleared;

            if (m_ToggleAction != null)
            {
                m_ToggleAction.performed -= OnToggleActionPerformed;
                m_ToggleAction.Disable();
                m_ToggleAction.Dispose();
                m_ToggleAction = null;
            }

            // Falls beim Despawn noch ein Typing-Flag haengt, sauber freigeben,
            // sonst bleibt PlayerInputController dauerhaft suppressed.
            ChatFocusState.SetTyping(false);

            if (m_Root != null)
            {
                m_Root.Clear();
            }
            m_Panel = null;
            m_LogView = null;
            m_InputRow = null;
            m_InputField = null;
            m_EnterButton = null;
        }

        // ---------------------------------------------------------------------
        // Build
        // ---------------------------------------------------------------------

        private void BuildVisualTree()
        {
            m_Root.Clear();
            m_Root.pickingMode = PickingMode.Ignore;

            m_Panel = new() { name = "console-panel" };
            m_Panel.style.position = Position.Absolute;
            m_Panel.style.left = m_Config.anchorLeft;
            m_Panel.style.bottom = m_Config.anchorBottom;
            m_Panel.style.width = m_Config.panelWidth;
            m_Panel.style.height = m_Config.panelHeight;
            m_Panel.pickingMode = PickingMode.Position;
            m_Root.Add(m_Panel);

            m_Panel.style.backgroundColor = new Color(0.035f, 0.045f, 0.06f, 0.82f);
            m_Panel.style.borderTopWidth = 1;
            m_Panel.style.borderBottomWidth = 1;
            m_Panel.style.borderLeftWidth = 1;
            m_Panel.style.borderRightWidth = 1;
            Color border = new(0.4f, 0.48f, 0.56f, 0.65f);
            m_Panel.style.borderTopColor = border;
            m_Panel.style.borderBottomColor = border;
            m_Panel.style.borderLeftColor = border;
            m_Panel.style.borderRightColor = border;
            m_Panel.style.borderTopLeftRadius = 4;
            m_Panel.style.borderTopRightRadius = 4;
            m_Panel.style.borderBottomLeftRadius = 4;
            m_Panel.style.borderBottomRightRadius = 4;
            Label title = new("1 WORLD  |  2 REGION  |  ENTER TO CHAT") { name = "console-title", pickingMode = PickingMode.Ignore };
            title.style.position = Position.Absolute;
            title.style.left = m_Config.logInsetLeft;
            title.style.top = 8;
            title.style.color = new Color(0.75f, 0.85f, 1f);
            title.style.fontSize = m_Config.logFontSize;
            UIFonts.Apply(title, UIFonts.Heading);
            m_Panel.Add(title);
            BuildLogView(m_Panel);
            BuildInputField(m_Panel);
            Button send = new(SubmitFromInput) { name = "console-enter", text = "Send" };
            send.style.position = Position.Absolute;
            send.style.right = m_Config.enterButtonInsetRight;
            send.style.bottom = m_Config.enterButtonInsetBottom;
            send.style.width = m_Config.enterButtonWidth;
            send.style.height = m_Config.enterButtonHeight;
            send.style.color = k_ColorStandard;
            send.style.backgroundColor = new Color(0.15f, 0.21f, 0.28f, 0.9f);
            UIFonts.Apply(send, UIFonts.Body);
            m_EnterButton = send;
            m_Panel.Add(send);
        }

        private void BuildLogView(VisualElement parent)
        {
            m_LogView = new() { name = "console-log" };
            m_LogView.style.position = Position.Absolute;
            m_LogView.style.left = m_Config.logInsetLeft;
            m_LogView.style.right = m_Config.logInsetRight;
            m_LogView.style.top = m_Config.logInsetTop;
            m_LogView.style.bottom = m_Config.logInsetBottom;
            m_LogView.mode = ScrollViewMode.Vertical;
            m_LogView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            m_LogView.verticalScrollerVisibility = ScrollerVisibility.Auto;
            parent.Add(m_LogView);
        }

        private void BuildInputField(VisualElement parent)
        {
            // Wrapper-Row: nur dieses Element wird ein-/ausgeblendet, damit Log
            // und Frame dauerhaft sichtbar bleiben (WoW-Style persistent chat).
            m_InputRow = new() { name = "console-input-row" };
            m_InputRow.style.position = Position.Absolute;
            m_InputRow.style.left = m_Config.inputInsetLeft;
            m_InputRow.style.right = m_Config.inputInsetRight;
            m_InputRow.style.bottom = m_Config.inputInsetBottom;
            m_InputRow.style.height = m_Config.inputHeight;
            m_InputRow.pickingMode = PickingMode.Ignore;
            parent.Add(m_InputRow);

            m_InputField = new() { name = "console-input" };
            m_InputField.style.position = Position.Absolute;
            m_InputField.style.left = 0f;
            m_InputField.style.right = 0f;
            m_InputField.style.top = 0f;
            m_InputField.style.bottom = 0f;
            m_InputField.style.fontSize = m_Config.inputFontSize;
            m_InputField.style.color = new StyleColor(k_ColorStandard);
            m_InputField.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.55f));
            UIFonts.Apply(m_InputField, UIFonts.Body);
            // UIToolkit-Quirk: das aeussere TextField rendert keinen Text; die
            // tatsaechliche TextElement-Instanz liegt im Child
            // ".unity-text-field__input" und erbt color/font NICHT vom Parent.
            // Ohne expliziten Override bleibt der Cursor/Text weiss auf hellem
            // Hintergrund. Wir warten einen Frame, bis das Template instanziiert
            // ist, und setzen die visuellen Properties direkt am Inner-Element.
            // Zusaetzlich Border/Margin/Padding 0 setzen, sonst beschneidet der
            // Unity-Default-Style die Baseline und der Text wird oben/unten
            // abgeschnitten.
            m_InputField.schedule.Execute(() =>
            {
                VisualElement inner = m_InputField.Q(className: "unity-text-field__input");
                if (inner == null) { return; }
                inner.style.color = new StyleColor(k_ColorStandard);
                inner.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.55f));
                inner.style.fontSize = m_Config.inputFontSize;
                inner.style.unityTextAlign = TextAnchor.MiddleLeft;
                inner.style.whiteSpace = WhiteSpace.NoWrap;
                inner.style.overflow = Overflow.Hidden;
                inner.style.paddingLeft = 6;
                inner.style.paddingRight = 6;
                inner.style.paddingTop = 0;
                inner.style.paddingBottom = 0;
                inner.style.marginTop = 0;
                inner.style.marginBottom = 0;
                inner.style.borderTopWidth = 0;
                inner.style.borderBottomWidth = 0;
                inner.style.borderLeftWidth = 0;
                inner.style.borderRightWidth = 0;
                UIFonts.Apply(inner, UIFonts.Body);
            });
            // Focus-Events koppeln das ChatFocusState-Gate, damit Spell-Hotkeys
            // (1..0), Attack, NextTarget, ClearTarget und MoveCommand waehrend
            // des Tippens NICHT feuern. Siehe PlayerInputController.IsSuppressedByChat.
            m_InputField.RegisterCallback<FocusInEvent>(_ => ChatFocusState.SetTyping(true));
            m_InputField.RegisterCallback<FocusOutEvent>(_ => ChatFocusState.SetTyping(false));
            m_InputField.RegisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);
            m_InputRow.Add(m_InputField);
        }

        // ---------------------------------------------------------------------
        // State + Events
        // ---------------------------------------------------------------------

        /// <summary>
        /// Aktiviert/Deaktiviert die Chat-Input-Row. Das Chat-Panel und der Log
        /// bleiben dauerhaft sichtbar — nur das Eingabefeld + der Enter-Button
        /// togglen (WoW-Style). Setzt zusaetzlich das ChatFocusState-Gate,
        /// damit Gameplay-Hotkeys waehrend des Tippens unterdrueckt werden.
        /// </summary>
        private void SetInputActive(bool active)
        {
            m_InputActive = active;
            if (m_InputRow != null)
            {
                m_InputRow.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (m_EnterButton != null)
            {
                m_EnterButton.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (active)
            {
                ScrollToBottom();
                m_InputField?.Focus();
            }
            else
            {
                m_InputField?.SetValueWithoutNotify(string.Empty);
                m_InputField?.Blur();
                ChatFocusState.SetTyping(false);
            }
        }

        private void OnToggleActionPerformed(InputAction.CallbackContext _)
        {
            // Wenn der Input bereits aktiv ist, hat der TextField-KeyDown-Hook
            // Enter schon konsumiert (Submit/Close). Hier nur der Open-Fall.
            if (m_InputActive)
            {
                return;
            }
            // Ignore only the opening key event, not the next Enter press.
            m_InputOpenedFrame = Time.frameCount;
            SetInputActive(true);
        }

        private void OnInputKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                if (m_InputOpenedFrame == Time.frameCount)
                {
                    evt.StopPropagation();
                    return;
                }
                SubmitFromInput();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                // Cancel ohne Submit + Propagation stoppen, damit der globale
                // ClearTarget-Input (ESC) nicht zusaetzlich den Target-Lock loest.
                SetInputActive(false);
                evt.StopPropagation();
            }
        }

        /// <summary>
        /// Submit-Logik: leerer (getrimmter) Text schliesst die Input-Row
        /// (Toggle-off via Enter), gefuellter Text wird gesendet und die Row
        /// schliesst danach — naechstes Enter oeffnet sie wieder.
        /// </summary>
        private void SubmitFromInput()
        {
            if (m_InputField == null)
            {
                return;
            }
            string text = m_InputField.value;
            if (string.IsNullOrWhiteSpace(text))
            {
                SetInputActive(false);
                return;
            }
            m_InputField.SetValueWithoutNotify(string.Empty);
            ChatFocusState.SetTyping(true);
            ConsoleLog.SubmitCommand(text);
            SetInputActive(false);
        }

        private void ScrollToBottom()
        {
            if (m_LogView == null)
            {
                return;
            }
            m_LogView.schedule.Execute(() =>
            {
                Vector2 off = m_LogView.scrollOffset;
                off.y = float.MaxValue;
                m_LogView.scrollOffset = off;
            }).ExecuteLater(1);
        }

        // ---------------------------------------------------------------------
        // Log-Rendering
        // ---------------------------------------------------------------------

        private void HydrateBacklog()
        {
            IReadOnlyCollection<ConsoleLine> snapshot = ConsoleLog.Snapshot();
            foreach (ConsoleLine line in snapshot)
            {
                AppendLineLabel(line);
            }
            ScrollToBottom();
        }

        private void OnLineAppended(ConsoleLine line)
        {
            AppendLineLabel(line);
            ScrollToBottom();
        }

        private void OnLogCleared()
        {
            if (m_LogView == null)
            {
                return;
            }
            m_LogView.Clear();
        }

        private void AppendLineLabel(ConsoleLine line)
        {
            if (m_LogView == null)
            {
                return;
            }
            Label label = new(line.Text) { name = "console-line" };
            label.enableRichText = false;
            label.style.color = new StyleColor(ColorFor(line.Channel));
            label.style.fontSize = m_Config.logFontSize;
            label.style.whiteSpace = WhiteSpace.Normal;
            UIFonts.Apply(label, UIFonts.Body);
            m_LogView.Add(label);
            while (m_LogView.contentContainer.childCount > m_Config.logMaxLines && m_LogView.contentContainer.childCount > 1)
            {
                m_LogView.contentContainer.RemoveAt(0);
            }
        }

        private static Color ColorFor(ConsoleChannel channel) => channel switch
        {
            ConsoleChannel.Error => k_ColorError,
            ConsoleChannel.Warning => k_ColorWarning,
            ConsoleChannel.System => k_ColorSystem,
            ConsoleChannel.Command => k_ColorCommand,
            ConsoleChannel.Chat => k_ColorChat,
            _ => k_ColorStandard,
        };

    }
}
