using System;
using System.Collections.Generic;
using System.Text;
using Riftstorm.Core.Accounts;
using Riftstorm.Management.FontManagement;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The character list of the logged-in account: selectable rows, the game-server fields,
    /// "Enter world", "New character", "Delete" with its confirmation, "Refresh" and "Log out".
    /// Pure view: it raises what the player asks for and renders the <see cref="AccountFlowState"/>.
    /// </summary>
    public sealed class CharacterListScreen
    {
        /// <summary>Element name of the panel.</summary>
        public const string PanelName = "characters-panel";

        /// <summary>Element name of the scrollable list.</summary>
        public const string ListName = "characters-list";

        /// <summary>Start of the element name of a row; the character id follows.</summary>
        public const string RowNamePrefix = "character-row-";

        /// <summary>Element name of the line with the character count or the limit.</summary>
        public const string CountName = "characters-count";

        /// <summary>Element name of the server address field.</summary>
        public const string AddressFieldName = "characters-address-field";

        /// <summary>Element name of the server port field.</summary>
        public const string PortFieldName = "characters-port-field";

        /// <summary>Element name of the "Enter world" button.</summary>
        public const string EnterButtonName = "characters-enter-button";

        /// <summary>Element name of the "New character" button.</summary>
        public const string NewButtonName = "characters-new-button";

        /// <summary>Element name of the "Delete" button.</summary>
        public const string DeleteButtonName = "characters-delete-button";

        /// <summary>Element name of the "Refresh" button.</summary>
        public const string RefreshButtonName = "characters-refresh-button";

        /// <summary>Element name of the "Log out" button.</summary>
        public const string LogoutButtonName = "characters-logout-button";

        /// <summary>Element name of the "Settings" button.</summary>
        public const string SettingsButtonName = "characters-settings-button";

        /// <summary>Element name of the status line.</summary>
        public const string StatusName = "characters-status";

        private const string SelectedClass = "selected";
        private const int MaxPortLength = 5;
        private const int MaxAddressLength = 253;
        private const int DoubleClick = 2;

        private readonly Label m_Subtitle;
        private readonly ScrollView m_List;
        private readonly Label m_Count;
        private readonly DeleteConfirmBox m_Confirm;
        private readonly TextField m_Address;
        private readonly TextField m_Port;
        private readonly Button m_EnterButton;
        private readonly Button m_NewButton;
        private readonly Button m_DeleteButton;
        private readonly Button m_RefreshButton;
        private readonly Button m_LogoutButton;
        private readonly Button m_SettingsButton;
        private readonly Label m_Status;
        private readonly Dictionary<long, VisualElement> m_Rows = new();
        private string m_RowSignature = string.Empty;

        /// <summary>Builds the screen.</summary>
        public CharacterListScreen()
        {
            Root = AccountWidgets.Panel(PanelName, "RIFTSTORM", string.Empty);
            m_Subtitle = Root.Q<Label>(PanelName + "-subtitle");

            m_List = new ScrollView(ScrollViewMode.Vertical) { name = ListName };
            m_List.AddToClassList("character-list");
            Root.Add(m_List);
            m_Count = AccountWidgets.Line(CountName, "list-hint");
            Root.Add(m_Count);

            m_Confirm = new DeleteConfirmBox();
            m_Confirm.Confirmed += typed => DeleteConfirmed?.Invoke(typed);
            m_Confirm.Cancelled += () => DeleteCancelled?.Invoke();
            Root.Add(m_Confirm.Root);

            m_NewButton = AccountWidgets.Secondary(NewButtonName, "NEW CHARACTER", () => NewRequested?.Invoke());
            m_DeleteButton = AccountWidgets.Secondary(DeleteButtonName, "DELETE", () => DeleteRequested?.Invoke());
            m_RefreshButton = AccountWidgets.Secondary(RefreshButtonName, "REFRESH", () => RefreshRequested?.Invoke());
            Root.Add(ButtonRow(m_NewButton, m_DeleteButton, m_RefreshButton));

            m_Address = AccountWidgets.TextInput(AddressFieldName, MaxAddressLength);
            m_Port = AccountWidgets.TextInput(PortFieldName, MaxPortLength);
            Root.Add(BuildServerSection());

            m_EnterButton = AccountWidgets.Primary(EnterButtonName, "ENTER WORLD", RequestEnter);
            Root.Add(m_EnterButton);
            m_LogoutButton = AccountWidgets.Secondary(LogoutButtonName, "LOG OUT", () => LogoutRequested?.Invoke());
            m_SettingsButton = AccountWidgets.Secondary(SettingsButtonName, "SETTINGS", () => SettingsRequested?.Invoke());
            Root.Add(ButtonRow(m_LogoutButton, m_SettingsButton));
            m_Status = AccountWidgets.Status(StatusName);
            Root.Add(m_Status);
        }

        /// <summary>Raised with the id of the row the player clicked.</summary>
        public event Action<long> Selected;

        /// <summary>Raised with the texts of the address and port field by "Enter world" or a double click on a row.</summary>
        public event Action<string, string> EnterRequested;

        /// <summary>Raised by "New character".</summary>
        public event Action NewRequested;

        /// <summary>Raised by "Delete".</summary>
        public event Action DeleteRequested;

        /// <summary>Raised with the typed name when the player confirms the deletion.</summary>
        public event Action<string> DeleteConfirmed;

        /// <summary>Raised when the player closes the delete confirmation.</summary>
        public event Action DeleteCancelled;

        /// <summary>Raised by "Refresh".</summary>
        public event Action RefreshRequested;

        /// <summary>Raised by "Log out".</summary>
        public event Action LogoutRequested;

        /// <summary>Raised by "Settings".</summary>
        public event Action SettingsRequested;

        /// <summary>The panel of the screen.</summary>
        public VisualElement Root { get; }

        /// <summary>Fills the game-server fields.</summary>
        public void SetServer(string address, ushort port)
        {
            m_Address.SetValueWithoutNotify(address ?? string.Empty);
            m_Port.SetValueWithoutNotify(port.ToString());
        }

        /// <summary>Element name of the row of a character.</summary>
        public static string RowName(long characterId) => RowNamePrefix + characterId;

        /// <summary>Shows the state.</summary>
        /// <param name="state">State of the account screens.</param>
        public void Render(AccountFlowState state)
        {
            CharacterRoster roster = state.Roster;
            m_Subtitle.text = CharacterListText.LoggedInAs(state.Session.Username);
            ShowRows(roster);
            m_Count.text = roster.Loaded ? CharacterListText.Count(roster.Characters.Count, roster.MaxCharacters) : string.Empty;
            m_Confirm.Render(state);
            AccountWidgets.SetStatus(m_Status, state.Notice);

            bool usable = !state.Busy;
            bool hasSelection = roster.Selected != null;
            m_List.SetEnabled(usable);
            m_Address.SetEnabled(usable);
            m_Port.SetEnabled(usable);
            m_EnterButton.SetEnabled(usable && hasSelection);
            m_NewButton.SetEnabled(usable && roster.CanCreate);
            m_DeleteButton.SetEnabled(usable && hasSelection && !state.ConfirmingDelete);
            m_RefreshButton.SetEnabled(usable);
            m_LogoutButton.SetEnabled(usable);
            m_SettingsButton.SetEnabled(usable);
        }

        private void ShowRows(CharacterRoster roster)
        {
            string signature = SignatureOf(roster.Characters);
            if (signature != m_RowSignature)
            {
                m_RowSignature = signature;
                RebuildRows(roster.Characters);
            }
            foreach (KeyValuePair<long, VisualElement> row in m_Rows)
            {
                row.Value.EnableInClassList(SelectedClass, row.Key == roster.SelectedId);
            }
        }

        // Rows are kept while the list is the same, so a double click hits the same element twice.
        private static string SignatureOf(IReadOnlyList<AccountCharacter> characters)
        {
            StringBuilder text = new();
            for (int index = 0; index < characters.Count; index++)
            {
                AccountCharacter character = characters[index];
                text.Append(character.Id).Append(':').Append(character.Name).Append(':')
                    .Append(character.Level).Append(':').Append(character.Map).Append('\n');
            }
            return text.ToString();
        }

        private void RebuildRows(IReadOnlyList<AccountCharacter> characters)
        {
            m_List.Clear();
            m_Rows.Clear();
            for (int index = 0; index < characters.Count; index++)
            {
                AccountCharacter character = characters[index];
                VisualElement row = BuildRow(character);
                m_Rows[character.Id] = row;
                m_List.Add(row);
            }
        }

        private VisualElement BuildRow(AccountCharacter character)
        {
            long characterId = character.Id;
            VisualElement row = new() { name = RowName(characterId) };
            row.AddToClassList("character-row");
            Label name = new(character.Name);
            name.AddToClassList("character-name");
            UIFonts.Apply(name, UIFonts.Body);
            Label details = new(CharacterListText.Details(character));
            details.AddToClassList("character-details");
            UIFonts.Apply(details, UIFonts.Small);
            row.Add(name);
            row.Add(details);
            row.RegisterCallback<ClickEvent>(evt => OnRowClicked(characterId, evt.clickCount));
            return row;
        }

        private void OnRowClicked(long characterId, int clickCount)
        {
            Selected?.Invoke(characterId);
            if (clickCount == DoubleClick)
            {
                RequestEnter();
            }
        }

        private void RequestEnter() => EnterRequested?.Invoke(m_Address.value, m_Port.value);

        private VisualElement BuildServerSection()
        {
            VisualElement section = new() { name = "characters-server-section" };
            section.AddToClassList("section");
            Label title = new("SERVER");
            title.AddToClassList("section-title");
            UIFonts.Apply(title, UIFonts.Small);
            section.Add(title);

            VisualElement row = new();
            row.AddToClassList("server-row");
            row.Add(Labelled("Address", m_Address, "server-address"));
            row.Add(Labelled("Port", m_Port, "server-port"));
            section.Add(row);
            return section;
        }

        private static VisualElement Labelled(string caption, TextField field, string className)
        {
            VisualElement box = new();
            box.AddToClassList(className);
            Label label = new(caption);
            label.AddToClassList("field-label");
            UIFonts.Apply(label, UIFonts.Small);
            box.Add(label);
            box.Add(field);
            return box;
        }

        private static VisualElement ButtonRow(params Button[] buttons)
        {
            VisualElement row = new();
            row.AddToClassList("button-row");
            for (int index = 0; index < buttons.Length; index++)
            {
                row.Add(buttons[index]);
            }
            return row;
        }
    }
}
