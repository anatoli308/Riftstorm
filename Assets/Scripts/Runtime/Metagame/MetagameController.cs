using System.Collections.Generic;
using Riftstorm.Core.Characters;
using Riftstorm.Core.Settings;
using Riftstorm.Core.Web;
using Riftstorm.Gameplay.Progression;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>
    /// Drives the character creation: fills the view from the progression data and the last
    /// choice, keeps the model in step with the form, validates the choice with
    /// <see cref="CharacterChoiceRules"/> when the player presses Play and then starts the client
    /// connect flow on <see cref="ConnectionManager"/>. Also listens to ConnectionEvent so the UI
    /// can reflect connection results, and writes the Settings panel's choices to
    /// <see cref="ControlSettings"/>.
    /// </summary>
    public class MetagameController : Controller<MetagameApplication>
    {
        ConnectionManager m_ConnectionManager;
        ControlSettings m_ControlSettings;
        DisplaySettings m_DisplaySettings;

        void OnEnable()
        {
            if (App?.View != null)
            {
                App.View.PlayClicked += HandlePlayClicked;
                App.View.NameChanged += HandleNameChanged;
                App.View.GenderSelected += HandleGenderSelected;
                App.View.HeadSelected += HandleHeadSelected;
                App.View.ClassSelected += HandleClassSelected;
                App.View.MovementSchemeSelected += HandleMovementSchemeSelected;
                App.View.WeatherEffectsSelected += HandleWeatherEffectsSelected;
            }
        }

        void Start()
        {
            MetagameModel model = App.Model;
            MetagameView view = App.View;
            if (model != null && view != null)
            {
                LastChoiceStore.Load(model);
                // Hosted in the browser, the game server is reached through the page's own host.
                if (HostedPage.TryGetGameEndpoint(out string host, out ushort hostPort))
                {
                    model.ServerAddress = host;
                    model.ServerPort = hostPort;
                }
                view.SetServer(model.ServerAddress, model.ServerPort);
                ShowCharacter(model, view);
                view.SetStatus($"Create your character. Version {Application.version}.");
            }

            m_ControlSettings = ServiceLocator.Get<ControlSettings>();
            m_DisplaySettings = ServiceLocator.Get<DisplaySettings>();
            if (view != null)
            {
                view.SetMovementScheme(m_ControlSettings != null ? m_ControlSettings.MovementScheme : MovementScheme.Keyboard);
                view.SetWeatherEffects(m_DisplaySettings == null || m_DisplaySettings.WeatherEffects);
            }

            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            if (entry != null && entry.ConnectionManager != null)
            {
                m_ConnectionManager = entry.ConnectionManager;
                m_ConnectionManager.EventManager.AddListener<ConnectionEvent>(HandleConnectionEvent);
            }
        }

        void OnDisable()
        {
            if (App?.View != null)
            {
                App.View.PlayClicked -= HandlePlayClicked;
                App.View.NameChanged -= HandleNameChanged;
                App.View.GenderSelected -= HandleGenderSelected;
                App.View.HeadSelected -= HandleHeadSelected;
                App.View.ClassSelected -= HandleClassSelected;
                App.View.MovementSchemeSelected -= HandleMovementSchemeSelected;
                App.View.WeatherEffectsSelected -= HandleWeatherEffectsSelected;
            }

            if (m_ConnectionManager != null)
            {
                m_ConnectionManager.EventManager.RemoveListener<ConnectionEvent>(HandleConnectionEvent);
                m_ConnectionManager = null;
            }
        }

        /// <summary>
        /// Public entry point if connection should be triggered from outside the UI.
        /// </summary>
        public void RequestConnect()
        {
            HandlePlayClicked();
        }

        // ---- Character form ----

        /// <summary>Fills every character control from the model; a stored choice that no longer exists falls back to the first option.</summary>
        void ShowCharacter(MetagameModel model, MetagameView view)
        {
            CharacterAppearance appearance = CharacterAppearance.Current;
            IReadOnlyList<ClassArchetype> classes = ProgressionTables.Current.Classes;

            CharacterChoice character = model.Character;
            if (character.Gender < 0 || character.Gender >= appearance.Genders.Count)
            {
                character.Gender = 0;
            }
            if (ClassIndex(classes, character.ClassId) < 0 && classes.Count > 0)
            {
                character.ClassId = classes[0].Id;
            }
            model.Character = character;

            List<string> labels = new(appearance.Genders.Count);
            for (int index = 0; index < appearance.Genders.Count; index++)
            {
                labels.Add(appearance.Genders[index].Name);
            }
            view.SetGenders(labels);

            labels = new List<string>(classes.Count);
            for (int index = 0; index < classes.Count; index++)
            {
                labels.Add(classes[index].Name);
            }
            view.SetClasses(labels);

            view.SetName(character.Name);
            view.SetNameError(null);
            view.SetChoiceError(null);
            view.SelectGender(character.Gender);
            ShowHeads(model, view);
            ShowClass(model, view);
        }

        /// <summary>Lists the heads of the chosen gender and keeps the chosen head inside that list.</summary>
        void ShowHeads(MetagameModel model, MetagameView view)
        {
            IReadOnlyList<HeadOption> heads = CharacterAppearance.Current.GenderOrFirst(model.Character.Gender).Heads;
            if (model.Character.Head < 0 || model.Character.Head >= heads.Count)
            {
                model.Character.Head = 0;
            }
            List<string> labels = new(heads.Count);
            for (int index = 0; index < heads.Count; index++)
            {
                labels.Add(heads[index].Name);
            }
            view.SetHeads(labels);
            view.SelectHead(model.Character.Head);
        }

        void ShowClass(MetagameModel model, MetagameView view)
        {
            IReadOnlyList<ClassArchetype> classes = ProgressionTables.Current.Classes;
            int index = ClassIndex(classes, model.Character.ClassId);
            view.SelectClass(index, index >= 0 ? ClassSummaryText.Line(classes[index]) : string.Empty);
        }

        static int ClassIndex(IReadOnlyList<ClassArchetype> classes, int classId)
        {
            for (int index = 0; index < classes.Count; index++)
            {
                if (classes[index].Id == classId)
                {
                    return index;
                }
            }
            return -1;
        }

        void HandleNameChanged(string playerName)
        {
            App.Model.Character.Name = playerName;
            App.View.SetNameError(null);
        }

        void HandleGenderSelected(int gender)
        {
            App.Model.Character.Gender = gender;
            App.View.SelectGender(gender);
            App.View.SetChoiceError(null);
            ShowHeads(App.Model, App.View);
        }

        void HandleHeadSelected(int head)
        {
            App.Model.Character.Head = head;
            App.View.SelectHead(head);
            App.View.SetChoiceError(null);
        }

        void HandleClassSelected(int classIndex)
        {
            IReadOnlyList<ClassArchetype> classes = ProgressionTables.Current.Classes;
            if (classIndex < 0 || classIndex >= classes.Count)
            {
                return;
            }
            App.Model.Character.ClassId = classes[classIndex].Id;
            App.View.SetChoiceError(null);
            ShowClass(App.Model, App.View);
        }

        void HandleMovementSchemeSelected(MovementScheme scheme)
        {
            if (m_ControlSettings == null)
            {
                Debug.LogError("[MetagameController] ControlSettings service is not registered; the choice cannot be stored.");
                return;
            }

            m_ControlSettings.MovementScheme = scheme;
            App.View?.SetMovementScheme(scheme);
        }

        void HandleWeatherEffectsSelected(bool enabled)
        {
            if (m_DisplaySettings == null)
            {
                Debug.LogError("[MetagameController] DisplaySettings service is not registered; the choice cannot be stored.");
                return;
            }

            m_DisplaySettings.WeatherEffects = enabled;
            App.View?.SetWeatherEffects(enabled);
        }

        // ---- Play ----

        void HandlePlayClicked()
        {
            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            if (entry == null || entry.ConnectionManager == null)
            {
                Debug.LogError("[MetagameController] ApplicationEntryPoint or ConnectionManager not available.");
                App.View?.SetStatus("Connection manager unavailable.", MetagameView.StatusKind.Error);
                return;
            }

            MetagameView view = App.View;
            MetagameModel model = App.Model;
            if (view == null || model == null)
            {
                Debug.LogError("[MetagameController] View or Model missing on MetagameApplication.");
                return;
            }

            if (!TryReadCharacter(model, view) || !TryReadServer(model, view))
            {
                return;
            }

            LastChoiceStore.Save(model);
            view.SetConnectInteractable(false);
            view.SetStatus($"Connecting to {model.ServerAddress}:{model.ServerPort}...");
            entry.ConnectionManager.StartClient(model.ServerAddress, model.ServerPort, model.Character);
        }

        /// <summary>Normalizes the name and checks the choice with the rules the server uses; shows the problem under its field.</summary>
        bool TryReadCharacter(MetagameModel model, MetagameView view)
        {
            model.Character.Name = CharacterChoiceRules.NormalizeName(view.GetName());
            view.SetName(model.Character.Name);

            CharacterChoiceError error = CharacterChoiceRules.Validate(model.Character, CharacterOptions.Current);
            bool nameError = CharacterChoiceRules.IsNameError(error);
            view.SetNameError(nameError ? CharacterChoiceRules.Message(error) : null);
            view.SetChoiceError(nameError ? null : CharacterChoiceRules.Message(error));
            if (error != CharacterChoiceError.None)
            {
                view.SetStatus("Check your character.", MetagameView.StatusKind.Error);
            }
            return error == CharacterChoiceError.None;
        }

        bool TryReadServer(MetagameModel model, MetagameView view)
        {
            string address = view.GetServerAddress();
            if (string.IsNullOrWhiteSpace(address))
            {
                view.SetStatus("Server address is required.", MetagameView.StatusKind.Error);
                return false;
            }
            if (!view.TryGetServerPort(out ushort port))
            {
                view.SetStatus("Port must be a number between 0 and 65535.", MetagameView.StatusKind.Error);
                return false;
            }
            model.ServerAddress = address.Trim();
            model.ServerPort = port;
            return true;
        }

        void HandleConnectionEvent(ConnectionEvent evt)
        {
            MetagameView view = App?.View;
            if (view == null)
            {
                return;
            }

            switch (evt.status)
            {
                case ConnectStatus.Success:
                    view.SetStatus("Connected. Loading game...", MetagameView.StatusKind.Success);
                    break;
                case ConnectStatus.StartClientFailed:
                    view.SetStatus("Could not reach the server. Check address and port.", MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.ServerFull:
                    view.SetStatus("Server is full.", MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.VersionMismatch:
                    string serverVersion = string.IsNullOrEmpty(evt.detail) ? "newer" : evt.detail;
                    view.SetStatus(
                        $"Version mismatch: client {Application.version}, server {serverVersion}. Reload the page to update.",
                        MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.CharacterRejected:
                    string reason = string.IsNullOrEmpty(evt.detail) ? "The server refused this character." : evt.detail;
                    view.SetStatus(reason, MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.LoggedInAgain:
                    view.SetStatus("Disconnected: logged in from another client.", MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.ServerEndedSession:
                    view.SetStatus("Server ended the session.", MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.UserRequestedDisconnect:
                    view.SetStatus("Disconnected.");
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.GenericDisconnect:
                    view.SetStatus("Disconnected from server.", MetagameView.StatusKind.Error);
                    view.SetConnectInteractable(true);
                    break;
                case ConnectStatus.Reconnecting:
                    view.SetStatus("Reconnecting...");
                    break;
            }
        }
    }
}
