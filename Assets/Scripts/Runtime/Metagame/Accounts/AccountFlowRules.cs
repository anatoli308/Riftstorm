using System;
using System.Collections.Generic;
using Riftstorm.Core.Accounts;
using Tolik.Riftstorm.Runtime.ConnectionManagement;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>The screens of the start screen.</summary>
    public enum AccountScreen
    {
        /// <summary>Account name and password.</summary>
        Login = 0,
        /// <summary>Create an account.</summary>
        Register,
        /// <summary>The characters of the account.</summary>
        Characters,
        /// <summary>Create a character of the account.</summary>
        CreateCharacter,
        /// <summary>The guest form (character without an account).</summary>
        Guest,
    }

    /// <summary>The input field a refusal of the account service belongs to.</summary>
    public enum AccountField
    {
        /// <summary>No single field: the message goes to the status line.</summary>
        None = 0,
        /// <summary>The account name.</summary>
        Username,
        /// <summary>The password.</summary>
        Password,
        /// <summary>The character name.</summary>
        CharacterName,
    }

    /// <summary>What a connection event means for a player who enters the world with an account character.</summary>
    public enum ConnectionStep
    {
        /// <summary>Nothing to show.</summary>
        Ignore = 0,
        /// <summary>Still connecting; only the status line changes.</summary>
        Progress,
        /// <summary>Connected; the game scene takes over.</summary>
        Entered,
        /// <summary>The attempt or session ended; back to the character list with the message.</summary>
        BackToCharacters,
        /// <summary>The login is no longer accepted; back to the login screen with the message.</summary>
        BackToLogin,
    }

    /// <summary>
    /// The decisions of the account screens: which screen follows which answer and what the
    /// player is told. Pure; <see cref="AccountFlow"/> carries them out.
    /// </summary>
    public static class AccountFlowRules
    {
        /// <summary>Screen after the character list was loaded: an account without characters starts with the creation.</summary>
        /// <param name="characterCount">Characters of the account.</param>
        public static AccountScreen AfterCharacterList(int characterCount)
        {
            return characterCount > 0 ? AccountScreen.Characters : AccountScreen.CreateCharacter;
        }

        /// <summary>True when <paramref name="failure"/> says that the login token is no longer accepted.</summary>
        /// <param name="failure">Result of a request that is not ok.</param>
        public static bool EndsSession(AccountResult failure)
        {
            return failure.IsRefusedWith(AccountErrorCodes.InvalidToken);
        }

        /// <summary>The sentence for a request that failed.</summary>
        /// <param name="failure">Result of a request that is not ok.</param>
        public static string MessageFor(AccountResult failure)
        {
            switch (failure.Status)
            {
                case AccountResultStatus.Refused:
                    if (EndsSession(failure))
                    {
                        return AccountFlowTexts.LoginExpired;
                    }
                    return string.IsNullOrWhiteSpace(failure.Message) ? AccountFlowTexts.Refused : failure.Message;
                case AccountResultStatus.Malformed:
                    return AccountFlowTexts.UnreadableAnswer;
                default:
                    return AccountFlowTexts.ServiceUnavailable;
            }
        }

        /// <summary>The field under which the message of <paramref name="failure"/> is shown.</summary>
        /// <param name="failure">Result of a request that is not ok.</param>
        public static AccountField FieldOf(AccountResult failure)
        {
            if (failure.Status != AccountResultStatus.Refused)
            {
                return AccountField.None;
            }
            switch (failure.ErrorCode)
            {
                case AccountErrorCodes.InvalidUsername:
                case AccountErrorCodes.UsernameTaken:
                    return AccountField.Username;
                case AccountErrorCodes.InvalidPassword:
                    return AccountField.Password;
                case AccountErrorCodes.InvalidCharacterName:
                case AccountErrorCodes.CharacterNameTaken:
                    return AccountField.CharacterName;
                default:
                    return AccountField.None;
            }
        }

        /// <summary>Status line of the login screen for the answer of the status request.</summary>
        /// <param name="status">Result of <see cref="AccountServiceClient.StatusAsync"/>.</param>
        public static string ServiceStatus(AccountResult<StatusResponse> status)
        {
            return status.IsOk
                ? AccountFlowTexts.PlayersOnline(Math.Max(0, status.Value.Online))
                : AccountFlowTexts.ServiceUnavailableStatus;
        }

        /// <summary>True when the game server refused the connection because the login token is no longer accepted.</summary>
        /// <param name="status">Status of the connection event.</param>
        /// <param name="detail">Detail of the connection event.</param>
        public static bool IsLoginExpired(ConnectStatus status, string detail)
        {
            return status == ConnectStatus.AccountRejected
                && string.Equals(detail, AccountFlowTexts.LoginExpired, StringComparison.Ordinal);
        }

        /// <summary>Where a connection event leads a player who entered with an account character.</summary>
        /// <param name="status">Status of the connection event.</param>
        /// <param name="detail">Detail of the connection event; may be <c>null</c>.</param>
        /// <param name="clientVersion">Version of this build.</param>
        /// <param name="notice">The message for the status line.</param>
        public static ConnectionStep ForConnection(ConnectStatus status, string detail, string clientVersion, out FlowNotice notice)
        {
            if (!ConnectionNotices.TryFor(status, detail, clientVersion, out ConnectionNotice shown))
            {
                notice = FlowNotice.None;
                return ConnectionStep.Ignore;
            }
            notice = shown.Notice;
            if (status == ConnectStatus.Success)
            {
                return ConnectionStep.Entered;
            }
            if (!shown.Ended)
            {
                return ConnectionStep.Progress;
            }
            return IsLoginExpired(status, detail) ? ConnectionStep.BackToLogin : ConnectionStep.BackToCharacters;
        }

        /// <summary>
        /// The character to select in a list: the wanted one when it exists, else the remembered
        /// one, else the first; 0 for an empty list.
        /// </summary>
        /// <param name="characters">The list.</param>
        /// <param name="wantedId">Character to keep selected; 0 for none.</param>
        /// <param name="rememberedId">Character of the last run; 0 for none.</param>
        public static long PickCharacter(IReadOnlyList<AccountCharacter> characters, long wantedId, long rememberedId)
        {
            if (characters == null || characters.Count == 0)
            {
                return 0;
            }
            if (Contains(characters, wantedId))
            {
                return wantedId;
            }
            return Contains(characters, rememberedId) ? rememberedId : characters[0].Id;
        }

        private static bool Contains(IReadOnlyList<AccountCharacter> characters, long characterId)
        {
            if (characterId <= 0)
            {
                return false;
            }
            for (int index = 0; index < characters.Count; index++)
            {
                if (characters[index].Id == characterId)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
