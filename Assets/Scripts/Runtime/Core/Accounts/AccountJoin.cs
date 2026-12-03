using System;
using Riftstorm.Core.Characters;

namespace Riftstorm.Core.Accounts
{
    /// <summary>Why the server refuses a client that connects with an account character.</summary>
    public enum AccountJoinRefusal
    {
        /// <summary>Not refused.</summary>
        None = 0,
        /// <summary>The login token is unknown or expired: the player has to log in again.</summary>
        LoginExpired,
        /// <summary>The character is already in the game, here or on another server.</summary>
        AlreadyOnline,
        /// <summary>The last state of the character from its previous visit is not stored yet.</summary>
        StillSaving,
        /// <summary>The character does not belong to the account of the token.</summary>
        NotOwned,
        /// <summary>The account service did not answer, answered nonsense or does not trust this server.</summary>
        ServiceUnavailable,
        /// <summary>The stored character cannot be read by this build; it is left untouched.</summary>
        CannotLoad,
        /// <summary>The client left while the account service was asked; nobody is there to be told.</summary>
        ClientGone,
    }

    /// <summary>Texts of <see cref="AccountJoinRefusal"/> for the player.</summary>
    public static class AccountJoinMessages
    {
        /// <summary>Sentence the client shows for <paramref name="refusal"/>.</summary>
        public static string For(AccountJoinRefusal refusal)
        {
            switch (refusal)
            {
                case AccountJoinRefusal.LoginExpired: return "Login expired. Please log in again.";
                case AccountJoinRefusal.AlreadyOnline: return "That character is already online.";
                case AccountJoinRefusal.StillSaving: return "That character is still being saved. Try again in a moment.";
                case AccountJoinRefusal.NotOwned: return "That character does not belong to your account.";
                case AccountJoinRefusal.CannotLoad: return "That character cannot be loaded. Please contact the server operator.";
                case AccountJoinRefusal.None: return string.Empty;
                default: return "Account service unavailable.";
            }
        }
    }

    /// <summary>Outcome of a join: the character to start, or the reason of the refusal.</summary>
    public sealed class AccountJoinResult
    {
        private AccountJoinResult(AccountJoinRefusal refusal, string detail)
        {
            Refusal = refusal;
            Detail = detail;
        }

        /// <summary>True when the client may enter the game.</summary>
        public bool Approved => Refusal == AccountJoinRefusal.None;

        /// <summary>Reason of a refusal; <see cref="AccountJoinRefusal.None"/> when approved.</summary>
        public AccountJoinRefusal Refusal { get; }

        /// <summary>Operator detail of a refusal (never shown to the player); may be <c>null</c>.</summary>
        public string Detail { get; }

        /// <summary>Name, gender and head from the account service.</summary>
        public CharacterChoice Character { get; private set; }

        /// <summary>The saved state; <c>null</c> for a character that never played.</summary>
        public CharacterSnapshot Snapshot { get; private set; }

        /// <summary>The session record; set once the join is complete.</summary>
        public AccountSession Session { get; internal set; }

        /// <summary>Access level of the account, 0..3.</summary>
        public int GmLevel { get; private set; }

        /// <summary>Id of the account.</summary>
        public long AccountId { get; private set; }

        /// <summary>Level the account service stored.</summary>
        public int Level { get; private set; }

        /// <summary>A refusal.</summary>
        public static AccountJoinResult Refuse(AccountJoinRefusal refusal, string detail = null)
        {
            return new AccountJoinResult(refusal, detail);
        }

        /// <summary>An approval.</summary>
        public static AccountJoinResult Approve(in CharacterChoice character, CharacterSnapshot snapshot, long accountId, int gmLevel, int level)
        {
            return new AccountJoinResult(AccountJoinRefusal.None, null)
            {
                Character = character,
                Snapshot = snapshot,
                AccountId = accountId,
                GmLevel = gmLevel,
                Level = level,
            };
        }
    }

    /// <summary>
    /// The decision about a join: the account service's answer plus the rules of this server.
    /// Pure; the caller talks to the service and keeps the sessions.
    /// </summary>
    public static class AccountJoinRules
    {
        private const int HighestGmLevel = 3;

        /// <summary>
        /// Decides what the answer of <c>POST /api/server/join</c> means. A stored state that this
        /// build cannot read (broken or of a newer format) refuses the join, so it is never
        /// overwritten by a fresh character. A gender or head that no longer exists falls back to
        /// the first one instead of locking the character out.
        /// </summary>
        /// <param name="answer">Result of <see cref="AccountServiceClient.JoinAsync"/>.</param>
        /// <param name="requestedCharacterId">Character id of the connection request.</param>
        /// <param name="options">Genders and heads that exist; may be <c>null</c>.</param>
        public static AccountJoinResult Decide(AccountResult<JoinResponse> answer, long requestedCharacterId, CharacterOptions options)
        {
            if (!answer.IsOk)
            {
                return AccountJoinResult.Refuse(RefusalOf(answer), Describe(answer));
            }
            JoinCharacter stored = answer.Value.Character;
            if (stored == null || stored.Id != requestedCharacterId)
            {
                return AccountJoinResult.Refuse(AccountJoinRefusal.ServiceUnavailable, "the account service answered for another character");
            }
            string name = CharacterChoiceRules.NormalizeName(stored.Name);
            CharacterChoiceError nameError = CharacterChoiceRules.ValidateName(name);
            if (nameError != CharacterChoiceError.None)
            {
                return AccountJoinResult.Refuse(AccountJoinRefusal.CannotLoad, $"the character name is not usable here ({nameError})");
            }
            CharacterSnapshot snapshot = null;
            if (stored.StateJson != null && !CharacterSnapshotCodec.TryFromJson(stored.StateJson, out snapshot, out string error))
            {
                return AccountJoinResult.Refuse(AccountJoinRefusal.CannotLoad, error);
            }
            CharacterChoice character = WithExistingAppearance(new CharacterChoice(name, stored.Gender, stored.Head), options);
            int gmLevel = Math.Min(HighestGmLevel, Math.Max(0, answer.Value.GmLevel));
            return AccountJoinResult.Approve(character, snapshot, answer.Value.AccountId, gmLevel, stored.Level);
        }

        /// <summary>True when a join that ended with <paramref name="answer"/> may have marked the character online at the service.</summary>
        /// <param name="answer">Result of <see cref="AccountServiceClient.JoinAsync"/>.</param>
        public static bool MayHaveGoneOnline(AccountResult<JoinResponse> answer)
        {
            return answer.Status != AccountResultStatus.Refused;
        }

        private static AccountJoinRefusal RefusalOf(AccountResult answer)
        {
            if (answer.IsRefusedWith(AccountErrorCodes.InvalidToken))
            {
                return AccountJoinRefusal.LoginExpired;
            }
            if (answer.IsRefusedWith(AccountErrorCodes.AlreadyOnline))
            {
                return AccountJoinRefusal.AlreadyOnline;
            }
            return answer.IsRefusedWith(AccountErrorCodes.CharacterNotOwned)
                ? AccountJoinRefusal.NotOwned
                : AccountJoinRefusal.ServiceUnavailable;
        }

        private static string Describe(AccountResult answer)
        {
            return answer.Status == AccountResultStatus.Refused
                ? $"refused: {answer.ErrorCode}, HTTP {answer.HttpStatus}"
                : $"{answer.Status}: {answer.Message}";
        }

        private static CharacterChoice WithExistingAppearance(CharacterChoice character, CharacterOptions options)
        {
            if (options == null || !options.HasGender(character.Gender))
            {
                character.Gender = 0;
                character.Head = 0;
            }
            else if (character.Head < 0 || character.Head >= options.HeadCount(character.Gender))
            {
                character.Head = 0;
            }
            return character;
        }
    }
}
