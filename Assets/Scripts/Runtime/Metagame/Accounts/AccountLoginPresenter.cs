using System;
using System.Threading.Tasks;
using Riftstorm.Core.Accounts;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// Keeps the one <see cref="AccountFlow"/> of this client for the whole run. The Metagame
    /// scene is reloaded whenever a connection ends, the login must not end with it. It also
    /// passes the connection events on to the flow, in the game scene as well, so the reason of
    /// a disconnect is waiting on the character list.
    /// </summary>
    public static class AccountFlowHost
    {
        private static AccountFlow s_Flow;
        private static ConnectionManager s_Connection;

        /// <summary>The flow that enters the world through <paramref name="connection"/>; created on the first call.</summary>
        /// <param name="connection">The connection manager of the Boot scene.</param>
        public static AccountFlow For(ConnectionManager connection)
        {
            if (s_Flow != null && ReferenceEquals(s_Connection, connection))
            {
                return s_Flow;
            }
            Release();
            AccountSettings settings = AccountSettings.Current;
            s_Connection = connection;
            s_Flow = new AccountFlow(AccountServiceClient.ForPlayers(settings), AccountMemory.InPlayerPrefs(),
                () => Time.realtimeSinceStartupAsDouble, EnterWorld, settings.GuestLogins, Application.version);
            connection.EventManager.AddListener<ConnectionEvent>(OnConnectionEvent);
            return s_Flow;
        }

        // Without a domain reload the statics survive the play session; the login must not.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Release()
        {
            if (!ReferenceEquals(s_Connection, null))
            {
                s_Connection.EventManager.RemoveListener<ConnectionEvent>(OnConnectionEvent);
            }
            s_Connection = null;
            s_Flow = null;
        }

        private static void EnterWorld(string address, ushort port, string token, long characterId)
        {
            LastChoiceStore.SaveServer(address, port);
            s_Connection.StartClient(address, port, token, characterId);
        }

        private static void OnConnectionEvent(ConnectionEvent evt)
        {
            // The connection states broadcast in the middle of their transitions: a defect of the screens must not cut one short.
            try
            {
                s_Flow?.ConnectionChanged(evt.status, evt.detail);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }

    /// <summary>
    /// Puts the account screens into the Metagame screen and connects them with the
    /// <see cref="AccountFlow"/>: clicks become flow calls, every change of the flow state is
    /// rendered. Lives as long as the Metagame scene; <see cref="Dispose"/> takes everything out again.
    /// </summary>
    public sealed class AccountLoginPresenter : IDisposable
    {
        /// <summary>Element name of the button that leads from the guest form back to the login.</summary>
        public const string GuestBackButtonName = "guest-back-button";

        private const string GuestSettingsButtonName = "settings-button";

        private readonly MetagameView m_View;
        private readonly AccountFlow m_Flow;
        private readonly AccountScreens m_Screens;
        private readonly Button m_GuestBackButton;

        /// <summary>Builds the screens, shows the one the flow is on and resumes the flow.</summary>
        /// <param name="view">View of the Metagame scene.</param>
        /// <param name="model">Model of the Metagame scene (game-server address).</param>
        /// <param name="flow">The flow of this client.</param>
        public AccountLoginPresenter(MetagameView view, MetagameModel model, AccountFlow flow)
        {
            m_View = view;
            m_Flow = flow;
            m_Screens = new AccountScreens(Application.version);
            m_Screens.List.SetServer(model.ServerAddress, model.ServerPort);
            m_GuestBackButton = AccountWidgets.Secondary(GuestBackButtonName, "BACK TO LOGIN", flow.ShowLogin);
            view.AddScreens(m_Screens.Root);
            AddGuestBackButton(view.GuestPanel);
            Connect(m_Screens, flow);

            flow.State.Changed += Render;
            Run(flow.RefreshStatusAsync());
            Run(flow.ResumeAsync());
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            m_Flow.State.Changed -= Render;
            m_Screens.Root.RemoveFromHierarchy();
            m_GuestBackButton.RemoveFromHierarchy();
        }

        private void Connect(AccountScreens screens, AccountFlow flow)
        {
            CharacterActions characters = flow.Characters;

            screens.Login.LoginRequested += (username, password) => Run(flow.LoginAsync(username, password));
            screens.Login.RegisterRequested += flow.ShowRegister;
            screens.Login.GuestRequested += flow.ShowGuest;
            screens.Login.SettingsRequested += m_View.OpenSettings;

            screens.Register.RegisterRequested += (username, password, repeat) => Run(flow.RegisterAsync(username, password, repeat));
            screens.Register.BackRequested += flow.ShowLogin;

            screens.List.Selected += characters.Select;
            screens.List.EnterRequested += flow.EnterWorld;
            screens.List.NewRequested += characters.ShowCreate;
            screens.List.DeleteRequested += characters.AskDelete;
            screens.List.DeleteConfirmed += typed => Run(characters.DeleteSelectedAsync(typed));
            screens.List.DeleteCancelled += characters.CancelDelete;
            screens.List.RefreshRequested += () => Run(characters.RefreshAsync());
            screens.List.LogoutRequested += () => Run(flow.LogoutAsync());
            screens.List.SettingsRequested += m_View.OpenSettings;

            screens.Create.CreateRequested += (name, gender, head) => Run(characters.CreateAsync(name, gender, head));
            screens.Create.BackRequested += characters.ShowList;
            screens.Create.LogoutRequested += () => Run(flow.LogoutAsync());
        }

        private void Render()
        {
            AccountFlowState state = m_Flow.State;
            m_Screens.Render(state);
            m_View.ShowForm(state.Screen == AccountScreen.Guest ? m_View.GuestPanel : m_Screens.Root);
        }

        private void AddGuestBackButton(VisualElement guestPanel)
        {
            if (guestPanel == null)
            {
                return;
            }
            VisualElement settingsButton = guestPanel.Q<VisualElement>(GuestSettingsButtonName);
            int index = settingsButton != null ? guestPanel.IndexOf(settingsButton) + 1 : guestPanel.childCount;
            guestPanel.Insert(index, m_GuestBackButton);
        }

        /// <summary>Starts a flow call from a click; a defect inside it reaches the console instead of vanishing with the task.</summary>
        private static async void Run(Task call)
        {
            try
            {
                await call;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
