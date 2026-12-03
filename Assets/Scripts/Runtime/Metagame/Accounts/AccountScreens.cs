using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The four account screens inside one container. <see cref="Render"/> shows the screen of
    /// the <see cref="AccountFlowState"/> and hides the others; for the guest form none of them
    /// is visible.
    /// </summary>
    public sealed class AccountScreens
    {
        /// <summary>Element name of the container.</summary>
        public const string ContainerName = "account-screens";

        private bool m_Rendered;
        private AccountScreen m_Shown;

        /// <summary>Builds the screens.</summary>
        /// <param name="clientVersion">Version of this build for the login screen.</param>
        public AccountScreens(string clientVersion)
        {
            Root = new VisualElement { name = ContainerName };
            Login = new LoginScreen(clientVersion);
            Register = new RegisterScreen();
            List = new CharacterListScreen();
            Create = new CharacterCreateScreen();
            Root.Add(Login.Root);
            Root.Add(Register.Root);
            Root.Add(List.Root);
            Root.Add(Create.Root);
        }

        /// <summary>The container with the four panels.</summary>
        public VisualElement Root { get; }

        /// <summary>The login screen.</summary>
        public LoginScreen Login { get; }

        /// <summary>The account creation.</summary>
        public RegisterScreen Register { get; }

        /// <summary>The character list.</summary>
        public CharacterListScreen List { get; }

        /// <summary>The character creation.</summary>
        public CharacterCreateScreen Create { get; }

        /// <summary>The panel of <paramref name="screen"/>; <c>null</c> for the guest form, which is not one of these.</summary>
        public VisualElement PanelOf(AccountScreen screen)
        {
            switch (screen)
            {
                case AccountScreen.Login: return Login.Root;
                case AccountScreen.Register: return Register.Root;
                case AccountScreen.Characters: return List.Root;
                case AccountScreen.CreateCharacter: return Create.Root;
                default: return null;
            }
        }

        /// <summary>Shows the screen of <paramref name="state"/> with its content.</summary>
        public void Render(AccountFlowState state)
        {
            bool entered = !m_Rendered || m_Shown != state.Screen;
            m_Rendered = true;
            m_Shown = state.Screen;
            if (entered)
            {
                // A password stays in its field only while that screen is in use.
                Login.ClearSecrets();
                Register.ClearSecrets();
                ShowOnly(PanelOf(state.Screen));
            }
            switch (state.Screen)
            {
                case AccountScreen.Login:
                    Login.Render(state, entered);
                    break;
                case AccountScreen.Register:
                    Register.Render(state, entered);
                    break;
                case AccountScreen.Characters:
                    List.Render(state);
                    break;
                case AccountScreen.CreateCharacter:
                    Create.Render(state, entered);
                    break;
            }
        }

        private void ShowOnly(VisualElement panel)
        {
            AccountWidgets.SetVisible(Login.Root, panel == Login.Root);
            AccountWidgets.SetVisible(Register.Root, panel == Register.Root);
            AccountWidgets.SetVisible(List.Root, panel == List.Root);
            AccountWidgets.SetVisible(Create.Root, panel == Create.Root);
        }
    }
}
