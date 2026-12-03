using System;
using System.Collections.Generic;
using Riftstorm.Core.Characters;
using Riftstorm.Core.Settings;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>
    /// UI root for the metagame scene. Loads the ConnectScreen UIDocument with the character
    /// creation form (name, body, head, server), exposes the form to the controller,
    /// renders field and status messages and hosts the Settings panel that replaces the form
    /// while it is open. It decides nothing: the controller validates and connects.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MetagameView : View<MetagameApplication>
    {
        const string k_HiddenClass = "hidden";
        const string k_SelectedClass = "selected";

        /// <summary>Raised when the user clicks the Play button.</summary>
        public event Action PlayClicked;

        /// <summary>Raised when the user edits the name; argument is the raw text.</summary>
        public event Action<string> NameChanged;

        /// <summary>Raised with the index of the gender the user picked.</summary>
        public event Action<int> GenderSelected;

        /// <summary>Raised with the index of the head the user picked.</summary>
        public event Action<int> HeadSelected;

        /// <summary>Raised when the user picks a movement scheme in the Settings panel.</summary>
        public event Action<MovementScheme> MovementSchemeSelected;

        /// <summary>Raised when the user turns the weather effects on or off in the Settings panel.</summary>
        public event Action<bool> WeatherEffectsSelected;

        TextField m_AddressField;
        TextField m_PortField;
        TextField m_NameField;
        Label m_NameError;
        Label m_ChoiceError;
        Label m_StartSummary;
        VisualElement m_HeadSection;
        Button m_PlayButton;
        Label m_StatusLabel;

        OptionButtonGroup m_Genders;
        OptionButtonGroup m_Heads;

        VisualElement m_ConnectPanel;
        VisualElement m_ActiveForm;
        bool m_SettingsOpen;
        VisualElement m_SettingsPanel;
        Button m_SettingsButton;
        Button m_SettingsBackButton;
        Button m_MovementKeyboardButton;
        Button m_MovementMouseButton;
        Label m_MovementHint;
        Button m_WeatherOnButton;
        Button m_WeatherOffButton;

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
            m_NameError = root.Q<Label>("name-error");
            m_ChoiceError = root.Q<Label>("choice-error");
            m_StartSummary = root.Q<Label>("start-summary");
            m_HeadSection = root.Q<VisualElement>("head-section");
            m_PlayButton = root.Q<Button>("connect-button");
            m_StatusLabel = root.Q<Label>("status-label");

            m_Genders = new OptionButtonGroup(root.Q<VisualElement>("gender-options"));
            m_Heads = new OptionButtonGroup(root.Q<VisualElement>("head-options"));
            m_Genders.Selected += OnGenderSelected;
            m_Heads.Selected += OnHeadSelected;

            m_ConnectPanel = root.Q<VisualElement>("panel");
            m_ActiveForm = m_ConnectPanel;
            m_SettingsOpen = false;
            m_SettingsPanel = root.Q<VisualElement>("settings-panel");
            m_SettingsButton = root.Q<Button>("settings-button");
            m_SettingsBackButton = root.Q<Button>("settings-back-button");
            m_MovementKeyboardButton = root.Q<Button>("movement-keyboard-button");
            m_MovementMouseButton = root.Q<Button>("movement-mouse-button");
            m_MovementHint = root.Q<Label>("movement-hint");
            m_WeatherOnButton = root.Q<Button>("weather-on-button");
            m_WeatherOffButton = root.Q<Button>("weather-off-button");

            if (m_NameField != null)
            {
                m_NameField.maxLength = CharacterChoiceRules.MaxNameLength;
                m_NameField.RegisterValueChangedCallback(OnNameFieldChanged);
            }
            if (m_PlayButton != null)
            {
                m_PlayButton.clicked += OnPlayButtonClicked;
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
            if (m_WeatherOnButton != null)
            {
                m_WeatherOnButton.clicked += OnWeatherOnClicked;
            }
            if (m_WeatherOffButton != null)
            {
                m_WeatherOffButton.clicked += OnWeatherOffClicked;
            }

            ApplyFonts(root);
        }

        /// <summary>
        /// Wendet die ueber <c>StreamingAssets/interface/ui_fonts.json</c>
        /// konfigurierten Fonts auf die statisch in der UXML/USS definierten
        /// Elemente des Screens an. USS kann das JSON nicht lesen,
        /// deshalb erfolgt das Binding hier per Code anhand der USS-Klassen.
        /// </summary>
        void ApplyFonts(VisualElement root)
        {
            root.Query<Label>(className: "title").ForEach(label => UIFonts.Apply(label, UIFonts.Title));
            root.Query<Label>(className: "subtitle").ForEach(label => UIFonts.Apply(label, UIFonts.Small));
            UIFonts.Apply(m_PlayButton, UIFonts.Heading);
            UIFonts.Apply(m_SettingsBackButton, UIFonts.Heading);
            UIFonts.Apply(m_SettingsButton, UIFonts.Small);
            UIFonts.Apply(m_MovementKeyboardButton, UIFonts.Body);
            UIFonts.Apply(m_MovementMouseButton, UIFonts.Body);
            UIFonts.Apply(m_MovementHint, UIFonts.Small);
            UIFonts.Apply(m_WeatherOnButton, UIFonts.Body);
            UIFonts.Apply(m_WeatherOffButton, UIFonts.Body);
            UIFonts.Apply(m_StartSummary, UIFonts.Small);
            UIFonts.Apply(m_StatusLabel, UIFonts.Small);

            root.Query<Label>(className: "field-label").ForEach(label => UIFonts.Apply(label, UIFonts.Small));
            root.Query<Label>(className: "field-error").ForEach(label => UIFonts.Apply(label, UIFonts.Small));
            root.Query<Label>(className: "section-title").ForEach(label => UIFonts.Apply(label, UIFonts.Small));
            root.Query<TextField>().ForEach(field => UIFonts.Apply(field, UIFonts.Body));
        }

        void OnDisable()
        {
            if (m_Genders != null)
            {
                m_Genders.Selected -= OnGenderSelected;
                m_Heads.Selected -= OnHeadSelected;
            }
            m_NameField?.UnregisterValueChangedCallback(OnNameFieldChanged);
            if (m_PlayButton != null)
            {
                m_PlayButton.clicked -= OnPlayButtonClicked;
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
            if (m_WeatherOnButton != null)
            {
                m_WeatherOnButton.clicked -= OnWeatherOnClicked;
            }
            if (m_WeatherOffButton != null)
            {
                m_WeatherOffButton.clicked -= OnWeatherOffClicked;
            }
        }

        // ---- Character form ----

        /// <summary>Fills the name field without raising <see cref="NameChanged"/>.</summary>
        public void SetName(string playerName) => m_NameField?.SetValueWithoutNotify(playerName ?? string.Empty);

        /// <summary>Raw text of the name field.</summary>
        public string GetName() => m_NameField?.value ?? string.Empty;

        /// <summary>Shows the genders to choose from.</summary>
        public void SetGenders(IReadOnlyList<string> labels) => m_Genders?.SetOptions(labels);

        /// <summary>Highlights the chosen gender.</summary>
        public void SelectGender(int index) => m_Genders?.Select(index);

        /// <summary>Shows the heads of the chosen gender; the control is hidden when there is no choice to make.</summary>
        public void SetHeads(IReadOnlyList<string> labels)
        {
            m_Heads?.SetOptions(labels);
            m_HeadSection?.EnableInClassList(k_HiddenClass, labels.Count <= 1);
        }

        /// <summary>Highlights the chosen head.</summary>
        public void SelectHead(int index) => m_Heads?.Select(index);

        /// <summary>Shows the line that tells what a new character starts with.</summary>
        public void SetStartSummary(string summary)
        {
            if (m_StartSummary != null)
            {
                m_StartSummary.text = summary ?? string.Empty;
            }
        }

        /// <summary>Message under the name field; empty clears it.</summary>
        public void SetNameError(string message) => SetText(m_NameError, message);

        /// <summary>Message under the body controls; empty clears it.</summary>
        public void SetChoiceError(string message) => SetText(m_ChoiceError, message);

        // ---- Server ----

        /// <summary>Fills the server fields.</summary>
        public void SetServer(string serverAddress, ushort serverPort)
        {
            m_AddressField?.SetValueWithoutNotify(serverAddress);
            m_PortField?.SetValueWithoutNotify(serverPort.ToString());
        }

        /// <summary>Text of the server address field.</summary>
        public string GetServerAddress() => m_AddressField?.value ?? string.Empty;

        /// <summary>Reads the port field; <c>false</c> when it is not a port number.</summary>
        public bool TryGetServerPort(out ushort port) => ushort.TryParse(m_PortField?.value, out port);

        // ---- Status and settings ----

        /// <summary>
        /// Updates the status line beneath the Play button.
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
        /// Enables / disables the Play button while a connection attempt is in flight.
        /// </summary>
        public void SetConnectInteractable(bool interactable)
        {
            m_PlayButton?.SetEnabled(interactable);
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

        /// <summary>Highlights whether weather effects are on in the Settings panel.</summary>
        public void SetWeatherEffects(bool enabled)
        {
            m_WeatherOnButton?.EnableInClassList(k_SelectedClass, enabled);
            m_WeatherOffButton?.EnableInClassList(k_SelectedClass, !enabled);
        }

        void ShowSettings(bool visible)
        {
            m_SettingsOpen = visible;
            m_ActiveForm?.EnableInClassList(k_HiddenClass, visible);
            m_SettingsPanel?.EnableInClassList(k_HiddenClass, !visible);
        }

        // ---- Account screens ----

        /// <summary>The guest form (character without an account).</summary>
        public VisualElement GuestPanel => m_ConnectPanel;

        /// <summary>Adds the container of the account screens next to the guest form.</summary>
        public void AddScreens(VisualElement screens)
        {
            m_ConnectPanel?.parent?.Add(screens);
        }

        /// <summary>Makes <paramref name="form"/> the one visible form; the Settings panel covers it while it is open.</summary>
        public void ShowForm(VisualElement form)
        {
            if (form == null || form == m_ActiveForm)
            {
                return;
            }
            m_ActiveForm?.AddToClassList(k_HiddenClass);
            m_ActiveForm = form;
            m_ActiveForm.EnableInClassList(k_HiddenClass, m_SettingsOpen);
        }

        /// <summary>Opens the Settings panel in place of the visible form.</summary>
        public void OpenSettings() => ShowSettings(true);

        static void SetText(Label label, string message)
        {
            if (label == null)
            {
                return;
            }
            label.text = message ?? string.Empty;
            label.EnableInClassList(k_HiddenClass, string.IsNullOrEmpty(message));
        }

        void OnNameFieldChanged(ChangeEvent<string> change) => NameChanged?.Invoke(change.newValue);

        void OnGenderSelected(int index) => GenderSelected?.Invoke(index);

        void OnHeadSelected(int index) => HeadSelected?.Invoke(index);


        void OnPlayButtonClicked() => PlayClicked?.Invoke();

        void OnSettingsButtonClicked() => ShowSettings(true);

        void OnSettingsBackButtonClicked() => ShowSettings(false);

        void OnMovementKeyboardClicked() => MovementSchemeSelected?.Invoke(MovementScheme.Keyboard);

        void OnMovementMouseClicked() => MovementSchemeSelected?.Invoke(MovementScheme.Mouse);

        void OnWeatherOnClicked() => WeatherEffectsSelected?.Invoke(true);

        void OnWeatherOffClicked() => WeatherEffectsSelected?.Invoke(false);

        public enum StatusKind
        {
            Info,
            Success,
            Error,
        }
    }
}
