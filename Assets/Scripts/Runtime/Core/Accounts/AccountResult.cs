namespace Riftstorm.Core.Accounts
{
    /// <summary>How a request to the account service ended.</summary>
    public enum AccountResultStatus
    {
        /// <summary>The service did what was asked.</summary>
        Ok = 0,
        /// <summary>The service answered with a failure; <see cref="AccountResult.ErrorCode"/> and <see cref="AccountResult.Message"/> are its own.</summary>
        Refused,
        /// <summary>No answer: connection failure or timeout.</summary>
        Unreachable,
        /// <summary>An answer that is not what the service documents (not JSON, missing fields).</summary>
        Malformed,
    }

    /// <summary>The <c>error</c> codes of the account service this project reacts to.</summary>
    public static class AccountErrorCodes
    {
        /// <summary>The login token is unknown or expired.</summary>
        public const string InvalidToken = "invalid_token";

        /// <summary>The character is already in the game.</summary>
        public const string AlreadyOnline = "already_online";

        /// <summary>The character does not belong to the account of the token (or does not exist).</summary>
        public const string CharacterNotOwned = "character_not_owned";

        /// <summary>The game server showed a wrong server key.</summary>
        public const string InvalidServerKey = "invalid_server_key";

        /// <summary>Wrong account name or password.</summary>
        public const string InvalidCredentials = "invalid_credentials";

        /// <summary>Too many failed logins; wait and try again.</summary>
        public const string TooManyAttempts = "too_many_attempts";

        /// <summary>The account name is taken.</summary>
        public const string UsernameTaken = "username_taken";

        /// <summary>The character name is taken.</summary>
        public const string CharacterNameTaken = "character_name_taken";

        /// <summary>The account has its maximum of characters.</summary>
        public const string CharacterLimitReached = "character_limit_reached";

        /// <summary>The character cannot be deleted while it is in the game.</summary>
        public const string CharacterOnline = "character_online";

        /// <summary>The account name breaks the naming rule.</summary>
        public const string InvalidUsername = "invalid_username";

        /// <summary>The password breaks the length rule.</summary>
        public const string InvalidPassword = "invalid_password";

        /// <summary>The character name breaks the naming rule.</summary>
        public const string InvalidCharacterName = "invalid_character_name";

        /// <summary>The character does not exist (any more) or belongs to another account.</summary>
        public const string CharacterNotFound = "character_not_found";
    }

    /// <summary>
    /// Outcome of a request to the account service. Expected failures (refusal, no connection,
    /// broken answer) are values of this type, never exceptions.
    /// </summary>
    public class AccountResult
    {
        /// <summary>Message of a request that got no answer.</summary>
        public const string UnreachableMessage = "The account service cannot be reached.";

        /// <summary>Message of an answer that could not be understood.</summary>
        public const string MalformedMessage = "The account service sent an answer that cannot be read.";

        /// <summary>Creates a result.</summary>
        protected AccountResult(AccountResultStatus status, int httpStatus, string errorCode, string message)
        {
            Status = status;
            HttpStatus = httpStatus;
            ErrorCode = errorCode;
            Message = message;
        }

        /// <summary>How the request ended.</summary>
        public AccountResultStatus Status { get; }

        /// <summary>True when the service did what was asked.</summary>
        public bool IsOk => Status == AccountResultStatus.Ok;

        /// <summary>HTTP status of the answer; 0 without an answer.</summary>
        public int HttpStatus { get; }

        /// <summary>The service's <c>error</c> code of a refusal (<see cref="AccountErrorCodes"/>); else <c>null</c>.</summary>
        public string ErrorCode { get; }

        /// <summary>English sentence that may be shown to the player; <c>null</c> on success.</summary>
        public string Message { get; }

        /// <summary>True when the service refused with <paramref name="errorCode"/>.</summary>
        /// <param name="errorCode">One of <see cref="AccountErrorCodes"/>.</param>
        public bool IsRefusedWith(string errorCode)
        {
            return Status == AccountResultStatus.Refused && ErrorCode == errorCode;
        }

        /// <summary>Result of a request the service fulfilled without a body.</summary>
        /// <param name="httpStatus">HTTP status of the answer.</param>
        public static AccountResult Ok(int httpStatus) => new(AccountResultStatus.Ok, httpStatus, null, null);

        /// <summary>Result of a failed request.</summary>
        /// <param name="status">Any status except <see cref="AccountResultStatus.Ok"/>.</param>
        /// <param name="httpStatus">HTTP status of the answer; 0 without one.</param>
        /// <param name="errorCode">The service's code of a refusal, else <c>null</c>.</param>
        /// <param name="message">Sentence for the player.</param>
        public static AccountResult Failed(AccountResultStatus status, int httpStatus, string errorCode, string message)
        {
            return new AccountResult(status, httpStatus, errorCode, message);
        }
    }

    /// <summary>Outcome of a request that answers with a body.</summary>
    /// <typeparam name="T">Response DTO.</typeparam>
    public sealed class AccountResult<T> : AccountResult where T : class
    {
        private AccountResult(AccountResultStatus status, int httpStatus, string errorCode, string message, T value)
            : base(status, httpStatus, errorCode, message)
        {
            Value = value;
        }

        /// <summary>The answer; <c>null</c> unless <see cref="AccountResult.IsOk"/>.</summary>
        public T Value { get; }

        /// <summary>Result of a fulfilled request.</summary>
        /// <param name="httpStatus">HTTP status of the answer.</param>
        /// <param name="value">The answer.</param>
        public static AccountResult<T> Ok(int httpStatus, T value)
        {
            return new AccountResult<T>(AccountResultStatus.Ok, httpStatus, null, null, value);
        }

        /// <summary>The failure <paramref name="failure"/> as a result of this type.</summary>
        /// <param name="failure">A result that is not ok.</param>
        public static AccountResult<T> From(AccountResult failure)
        {
            return new AccountResult<T>(failure.Status, failure.HttpStatus, failure.ErrorCode, failure.Message, null);
        }
    }
}
