using System;
using Riftstorm.Core.Settings;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>
    /// UI root for the metagame scene. Loads the ConnectScreen UIDocument, exposes form values
    /// to the controller, renders status messages while a connection attempt is in flight and
    /// hosts the Settings panel that replaces the connect form while it is open.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MetagameView : View<MetagameApplication>
    {
        const string k_HiddenClass = "hidden";
        const string k_SelectedClass = "selected";

        /// <summary>
        /// Maximum number of characters allowed in the player name input.
        /// </summary>
        public const int MaxPlayerNameLength = 20;

        /// <summary>
        /// Raised when the user clicks the Connect button.
        /// </summary>
        public event Action ConnectClicked;

        /// <summary>
        /// Raised when the user picks a movement scheme in the Settings panel.
        /// </summary>
        public event Action<MovementScheme> MovementSchemeSelected;

        TextField m_AddressField;
        TextField m_PortField;
        TextField m_NameField;
        Button m_ConnectButton;
        Label m_StatusLabel;

        VisualElement m_ConnectPanel;
        VisualElement m_SettingsPanel;
        Button m_SettingsButton;
        Button m_SettingsBackButton;
        Button m_MovementKeyboardButton;
        Button m_MovementMouseButton;
        Label m_MovementHint;

        void OnEnable()
        {
            VisualElement root = LoadVisualElement();
            if (root == null)
            {
                Debug.LogError("[MetagameView] UIDocument has no rootVisualElement. Assign a Source Asset and PanelSettings on the UIDocument component.");
                return;
            }

            m_AddressField = root.Q<TextField>("address-field");
            m_PortField = root.Q<TextField>("port-field");
            m_NameField = root.Q<TextField>("name-field");
            m_ConnectButton = root.Q<Button>("connect-button");
            m_StatusLabel = root.Q<Label>("status-label");

            m_ConnectPanel = root.Q<VisualElement>("panel");
            m_SettingsPanel = root.Q<VisualElement>("settings-panel");
            m_SettingsButton = root.Q<Button>("settings-button");
            m_SettingsBackButton = root.Q<Button>("settings-back-button");
            m_MovementKeyboardButton = root.Q<Button>("movement-keyboard-button");
            m_MovementMouseButton = root.Q<Button>("movement-mouse-button");
            m_MovementHint = root.Q<Label>("movement-hint");

            if (m_NameField != null)
            {
                // Hard cap via UI Toolkit, damit der Nutzer gar nicht mehr
                // tippen kann. GetPlayerName() clamped zusaetzlich als Safety
                // Net, falls die UXML einen abweichenden Wert vorgibt.
                m_NameField.maxLength = MaxPlayerNameLength;
            }

            if (m_ConnectButton != null)
            {
                m_ConnectButton.clicked += OnConnectButtonClicked;
            }
            if (m_SettingsButton != null)
            {
                m_SettingsButton.clicked += OnSettingsButtonClicked;
            }
            if (m_SettingsBackButton != null)
            {
                m_SettingsBackButton.clicked += OnSettingsBackButtonClicked;
            }
            if (m_MovementKeyboardButton != null)
            {
                m_MovementKeyboardButton.clicked += OnMovementKeyboardClicked;
            }
            if (m_MovementMouseButton != null)
            {
                m_MovementMouseButton.clicked += OnMovementMouseClicked;
            }

            ApplyFonts(root);
        }

        /// <summary>
        /// Wendet die ueber <c>StreamingAssets/interface/ui_fonts.json</c>
        /// konfigurierten Fonts auf die statisch in der UXML/USS definierten
        /// Elemente des Login-Screens an. USS kann das JSON nicht lesen,
        /// deshalb erfolgt das Binding hier per Code anhand der USS-Klassen.
        /// </summary>
        void ApplyFonts(VisualElement root)
        {
            root.Query<Label>(className: "title").ForEach(label => UIFonts.Apply(label, UIFonts.Title));
            root.Query<Label>(className: "subtitle").ForEach(label => UIFonts.Apply(label, UIFonts.Small));
            UIFonts.Apply(m_ConnectButton, UIFonts.Heading);
            UIFonts.Apply(m_SettingsBackButton, UIFonts.Heading);
            UIFonts.Apply(m_SettingsButton, UIFonts.Small);
            UIFonts.Apply(m_MovementKeyboardButton, UIFonts.Body);
            UIFonts.Apply(m_MovementMouseButton, UIFonts.Body);
            UIFonts.Apply(m_MovementHint, UIFonts.Small);
            UIFonts.Apply(m_StatusLabel, UIFonts.Small);

            root.Query<Label>(className: "field-label").ForEach(label => UIFonts.Apply(label, UIFonts.Small));
            root.Query<TextField>().ForEach(field => UIFonts.Apply(field, UIFonts.Body));
        }

        void OnDisable()
        {
            if (m_ConnectButton != null)
            {
                m_ConnectButton.clicked -= OnConnectButtonClicked;
            }
            if (m_SettingsButton != null)
            {
                m_SettingsButton.clicked -= OnSettingsButtonClicked;
            }
            if (m_SettingsBackButton != null)
            {
                m_SettingsBackButton.clicked -= OnSettingsBackButtonClicked;
            }
            if (m_MovementKeyboardButton != null)
            {
                m_MovementKeyboardButton.clicked -= OnMovementKeyboardClicked;
            }
            if (m_MovementMouseButton != null)
            {
                m_MovementMouseButton.clicked -= OnMovementMouseClicked;
            }
        }

        /// <summary>
        /// Highlights the active movement scheme in the Settings panel and explains it.
        /// </summary>
        public void SetMovementScheme(MovementScheme scheme)
        {
            bool keyboard = scheme == MovementScheme.Keyboard;
            m_MovementKeyboardButton?.EnableInClassList(k_SelectedClass, keyboard);
            m_MovementMouseButton?.EnableInClassList(k_SelectedClass, !keyboard);
            if (m_MovementHint != null)
            {
                m_MovementHint.text = keyboard
                    ? "Move with W, A, S, D. Right click an enemy to attack."
                    : "Right click the ground to move. Right click an enemy to attack.";
            }
        }

        void ShowSettings(bool visible)
        {
            m_ConnectPanel?.EnableInClassList(k_HiddenClass, visible);
            m_SettingsPanel?.EnableInClassList(k_HiddenClass, !visible);
        }

        /// <summary>
        /// Initializes field values from the model.
        /// </summary>
        public void Initialize(string serverAddress, ushort serverPort, string playerName)
        {
            m_AddressField?.SetValueWithoutNotify(serverAddress);
            m_PortField?.SetValueWithoutNotify(serverPort.ToString());
            m_NameField?.SetValueWithoutNotify(ClampName(playerName));
        }

        public string GetServerAddress() => m_AddressField?.value ?? string.Empty;

        public bool TryGetServerPort(out ushort port) => ushort.TryParse(m_PortField?.value, out port);

        public string GetPlayerName() => ClampName(m_NameField?.value);

        static string ClampName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }
            return raw.Length > MaxPlayerNameLength ? raw[..MaxPlayerNameLength] : raw;
        }

        /// <summary>
        /// Updates the status line beneath the connect button.
        /// </summary>
        public void SetStatus(string message, StatusKind kind = StatusKind.Info)
        {
            if (m_StatusLabel == null)
            {
                return;
            }

            m_StatusLabel.text = message ?? string.Empty;
            m_StatusLabel.RemoveFromClassList("status-error");
            m_StatusLabel.RemoveFromClassList("status-success");

            switch (kind)
            {
                case StatusKind.Error:
                    m_StatusLabel.AddToClassList("status-error");
                    break;
                case StatusKind.Success:
                    m_StatusLabel.AddToClassList("status-success");
                    break;
            }
        }

        /// <summary>
        /// Enables / disables the connect button while a connection attempt is in flight.
        /// </summary>
        public void SetConnectInteractable(bool interactable)
        {
            m_ConnectButton?.SetEnabled(interactable);
        }

        void OnConnectButtonClicked()
        {
            ConnectClicked?.Invoke();
        }

        void OnSettingsButtonClicked()
        {
            ShowSettings(true);
        }

        void OnSettingsBackButtonClicked()
        {
            ShowSettings(false);
        }

        void OnMovementKeyboardClicked()
        {
            MovementSchemeSelected?.Invoke(MovementScheme.Keyboard);
        }

        void OnMovementMouseClicked()
        {
            MovementSchemeSelected?.Invoke(MovementScheme.Mouse);
        }

        public enum StatusKind
        {
            Info,
            Success,
            Error,
        }
    }
}
