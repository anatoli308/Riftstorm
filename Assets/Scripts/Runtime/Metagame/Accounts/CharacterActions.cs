using System;
using System.Threading.Tasks;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// What a logged-in player does with the characters of the account: load the list, select,
    /// create and delete. Works on the shared <see cref="AccountFlowState"/>; no method throws
    /// for a failed request and a stale answer is ignored.
    /// </summary>
    public sealed class CharacterActions
    {
        private readonly AccountFlowState m_State;
        private readonly AccountServiceClient m_Service;

        /// <summary>Creates the actions.</summary>
        /// <param name="state">State of the account screens.</param>
        /// <param name="service">Client of the account service.</param>
        public CharacterActions(AccountFlowState state, AccountServiceClient service)
        {
            m_State = state ?? throw new ArgumentNullException(nameof(state));
            m_Service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>Loads the character list again.</summary>
        public async Task RefreshAsync()
        {
            if (m_State.Busy || !m_State.Session.IsLoggedIn)
            {
                return;
            }
            m_State.ConfirmingDelete = false;
            await LoadAsync(FlowNotice.None, m_State.Roster.SelectedId);
        }

        /// <summary>Selects a character of the list and remembers it for this account.</summary>
        /// <param name="characterId">Id of a character of the list.</param>
        public void Select(long characterId)
        {
            if (m_State.Busy || !m_State.Roster.Select(characterId))
            {
                return;
            }
            m_State.ConfirmingDelete = false;
            m_State.Errors.Clear();
            m_State.Notify();
        }

        /// <summary>Shows the character creation, or says why the account cannot get another character.</summary>
        public void ShowCreate()
        {
            CharacterRoster roster = m_State.Roster;
            if (m_State.Busy || !m_State.Session.IsLoggedIn)
            {
                return;
            }
            if (roster.Loaded && !roster.CanCreate)
            {
                m_State.Show(FlowNotice.Error(CharacterListText.LimitReached(roster.MaxCharacters)));
                return;
            }
            m_State.Go(AccountScreen.CreateCharacter, roster.Loaded);
        }

        /// <summary>Returns from the creation to the list; an account without characters stays on the creation.</summary>
        public void ShowList()
        {
            m_State.Go(AccountScreen.Characters, m_State.Session.IsLoggedIn && m_State.Roster.Characters.Count > 0);
        }

        /// <summary>Creates a character and returns to the list with it selected.</summary>
        /// <param name="name">Text of the name field.</param>
        /// <param name="gender">Chosen gender.</param>
        /// <param name="head">Chosen head.</param>
        public async Task CreateAsync(string name, int gender, int head)
        {
            if (m_State.Busy || !m_State.Session.IsLoggedIn)
            {
                return;
            }
            string characterName = AccountInputRules.NormalizeCharacterName(name);
            AccountFormErrors errors = m_State.Errors;
            errors.Clear();
            errors.CharacterName = AccountInputRules.CharacterNameProblem(characterName);
            errors.Appearance = AccountInputRules.AppearanceProblem(gender, head, CharacterOptions.Current);
            if (errors.Any)
            {
                m_State.Show(FlowNotice.None);
                return;
            }
            string token = m_State.Session.Token;
            int ticket = m_State.BeginCall();
            AccountResult<AccountCharacter> result = await AccountCalls.SendAsync(
                () => m_Service.CreateCharacterAsync(token, characterName, gender, head));
            if (!m_State.EndCall(ticket))
            {
                return;
            }
            if (!result.IsOk)
            {
                m_State.Fail(result);
                return;
            }
            m_State.Roster.Add(result.Value);
            m_State.Screen = AccountScreen.Characters;
            m_State.Show(FlowNotice.Success(AccountFlowTexts.CharacterCreated(result.Value.Name)));
        }

        /// <summary>Opens the confirmation that deletes the selected character.</summary>
        public void AskDelete()
        {
            if (m_State.Busy || m_State.Screen != AccountScreen.Characters)
            {
                return;
            }
            m_State.Errors.Clear();
            m_State.ConfirmingDelete = m_State.Roster.Selected != null;
            m_State.Show(m_State.ConfirmingDelete ? FlowNotice.None : FlowNotice.Error(AccountFlowTexts.SelectCharacter));
        }

        /// <summary>Closes the delete confirmation without deleting.</summary>
        public void CancelDelete()
        {
            if (m_State.Busy || !m_State.ConfirmingDelete)
            {
                return;
            }
            m_State.ConfirmingDelete = false;
            m_State.Errors.Clear();
            m_State.Show(FlowNotice.None);
        }

        /// <summary>Deletes the selected character when <paramref name="typedName"/> is its name.</summary>
        /// <param name="typedName">Text of the confirmation field.</param>
        public async Task DeleteSelectedAsync(string typedName)
        {
            AccountCharacter character = m_State.Roster.Selected;
            if (m_State.Busy || !m_State.ConfirmingDelete || character == null)
            {
                return;
            }
            m_State.Errors.Clear();
            m_State.Errors.Delete = AccountInputRules.DeleteConfirmationProblem(typedName, character.Name);
            if (m_State.Errors.Any)
            {
                m_State.Show(FlowNotice.None);
                return;
            }
            string token = m_State.Session.Token;
            int ticket = m_State.BeginCall();
            AccountResult result = await AccountCalls.SendPlainAsync(() => m_Service.DeleteCharacterAsync(token, character.Id));
            if (!m_State.EndCall(ticket))
            {
                return;
            }
            m_State.ConfirmingDelete = false;
            // A character the service no longer knows is gone as well.
            if (!result.IsOk && !result.IsRefusedWith(AccountErrorCodes.CharacterNotFound))
            {
                m_State.Fail(result);
                return;
            }
            m_State.Roster.Remove(character.Id);
            m_State.ShowListOrCreation(FlowNotice.Success(AccountFlowTexts.CharacterDeleted(character.Name)));
        }

        /// <summary>
        /// Loads the list and shows it, or the creation for an account without characters.
        /// </summary>
        /// <param name="afterwards">Status line once the list is there.</param>
        /// <param name="wantedId">Character to keep selected; 0 selects the remembered one.</param>
        internal async Task LoadAsync(FlowNotice afterwards, long wantedId)
        {
            string token = m_State.Session.Token;
            int ticket = m_State.BeginCall();
            AccountResult<CharacterListResponse> result = await AccountCalls.SendAsync(() => m_Service.ListCharactersAsync(token));
            if (!m_State.EndCall(ticket))
            {
                return;
            }
            if (!result.IsOk)
            {
                m_State.Fail(result);
                return;
            }
            m_State.Roster.Replace(m_State.Session.Username, result.Value, wantedId);
            m_State.ShowListOrCreation(afterwards);
        }
    }
}
