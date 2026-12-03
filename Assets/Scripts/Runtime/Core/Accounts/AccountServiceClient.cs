using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace Riftstorm.Core.Accounts
{
    /// <summary>
    /// Typed access to the account service (authserver-riftstorm). The player methods need only
    /// the base URL; the game-server methods also need the server key and the server name. Every
    /// method answers with an <see cref="AccountResult"/> and does not throw for a refusal, a lost
    /// connection or a broken answer.
    /// </summary>
    public sealed class AccountServiceClient
    {
        /// <summary>Message of a server request that was not sent because this process has no server key.</summary>
        public const string NoServerKeyMessage = "This game server has no server key.";

        private const string Get = "GET";
        private const string Post = "POST";
        private const string Put = "PUT";
        private const string Delete = "DELETE";
        private const int MinLevel = 1;
        private const int MaxLevel = 65535;
        private const int MaxMapNameLength = 64;
        private const int MaxPresenceNameLength = 32;

        private readonly string m_BaseUrl;
        private readonly int m_TimeoutSeconds;
        private readonly IAccountTransport m_Transport;
        private readonly string m_ServerName;
        private readonly string m_ServerKey;

        /// <summary>Creates a client.</summary>
        /// <param name="baseUrl">Base URL of the service without a trailing slash.</param>
        /// <param name="timeoutSeconds">Seconds after which a request counts as failed.</param>
        /// <param name="transport">Sends the requests.</param>
        /// <param name="serverName">Name of this game server; only for the game-server methods.</param>
        /// <param name="serverKey">Server key; <c>null</c> makes the game-server methods fail without sending.</param>
        public AccountServiceClient(string baseUrl, int timeoutSeconds, IAccountTransport transport,
            string serverName = null, string serverKey = null)
        {
            m_BaseUrl = (baseUrl ?? throw new ArgumentNullException(nameof(baseUrl))).TrimEnd('/');
            m_TimeoutSeconds = Math.Max(1, timeoutSeconds);
            m_Transport = transport ?? throw new ArgumentNullException(nameof(transport));
            m_ServerName = serverName;
            m_ServerKey = string.IsNullOrEmpty(serverKey) ? null : serverKey;
        }

        /// <summary>True when the game-server methods can be used (a server key exists).</summary>
        public bool HasServerKey => m_ServerKey != null;

        /// <summary>Client for the login screen and the character selection.</summary>
        /// <param name="settings">Account settings, usually <see cref="AccountSettings.Current"/>.</param>
        public static AccountServiceClient ForPlayers(AccountSettings settings)
        {
            return new AccountServiceClient(settings.AuthUrl, settings.RequestTimeoutSeconds, new UnityWebRequestAccountTransport());
        }

        /// <summary>Client of a game server.</summary>
        /// <param name="settings">Account settings, usually <see cref="AccountSettings.Current"/>.</param>
        /// <param name="serverKey">Key of this process.</param>
        /// <param name="serviceUrl">Address the server uses (<see cref="ServerAuthUrl"/>); <c>null</c> = the address of the settings.</param>
        public static AccountServiceClient ForServer(AccountSettings settings, ServerKey serverKey, string serviceUrl = null)
        {
            return new AccountServiceClient(serviceUrl ?? settings.AuthUrl, settings.RequestTimeoutSeconds,
                new UnityWebRequestAccountTransport(), settings.ServerName, serverKey.Value);
        }

        // ---- Player side ----

        /// <summary>Creates an account. Refusals: <c>invalid_username</c>, <c>invalid_password</c>, <c>username_taken</c>.</summary>
        public Task<AccountResult<RegisterResponse>> RegisterAsync(string username, string password)
        {
            return SendAsync<RegisterResponse>(Post, "/api/register",
                new CredentialsRequest { Username = username, Password = password });
        }

        /// <summary>Logs in. Refusals: <c>invalid_credentials</c>, <c>too_many_attempts</c>.</summary>
        public Task<AccountResult<LoginResponse>> LoginAsync(string username, string password)
        {
            return SendAsync<LoginResponse>(Post, "/api/login",
                new CredentialsRequest { Username = username, Password = password });
        }

        /// <summary>Ends the login session of <paramref name="token"/>.</summary>
        public Task<AccountResult> LogoutAsync(string token)
        {
            return SendAsync(Post, "/api/logout", null, token);
        }

        /// <summary>Lists the characters of the logged-in account. Refusal: <c>invalid_token</c>.</summary>
        public Task<AccountResult<CharacterListResponse>> ListCharactersAsync(string token)
        {
            return SendAsync<CharacterListResponse>(Get, "/api/characters", null, token);
        }

        /// <summary>
        /// Creates a character. Refusals: <c>invalid_character_name</c>, <c>character_name_taken</c>,
        /// <c>character_limit_reached</c>, <c>invalid_token</c>.
        /// </summary>
        public Task<AccountResult<AccountCharacter>> CreateCharacterAsync(string token, string name, int gender, int head)
        {
            return SendAsync<AccountCharacter>(Post, "/api/characters",
                new CreateCharacterRequest { Name = name, Gender = gender, Head = head }, token);
        }

        /// <summary>Deletes a character. Refusals: <c>character_not_found</c>, <c>character_online</c>, <c>invalid_token</c>.</summary>
        public Task<AccountResult> DeleteCharacterAsync(string token, long characterId)
        {
            return SendAsync(Delete, "/api/characters/" + Id(characterId), null, token);
        }

        /// <summary>Population of the game servers; needs no login.</summary>
        public Task<AccountResult<StatusResponse>> StatusAsync()
        {
            return SendAsync<StatusResponse>(Get, "/api/status", null);
        }

        // ---- Game server side ----

        /// <summary>
        /// Checks a login token and marks the character online. Refusals: <c>invalid_token</c>,
        /// <c>character_not_owned</c>, <c>already_online</c>, <c>invalid_server_key</c>.
        /// </summary>
        /// <param name="token">Login token from the connection request.</param>
        /// <param name="characterId">Character the client wants to play.</param>
        /// <param name="timeoutSeconds">Shorter timeout for this request; 0 uses the client's.</param>
        public Task<AccountResult<JoinResponse>> JoinAsync(string token, long characterId, int timeoutSeconds = 0)
        {
            if (!HasServerKey)
            {
                return Task.FromResult(AccountResult<JoinResponse>.From(NoServerKey()));
            }
            JoinRequest body = new() { Token = token, CharacterId = characterId, ServerName = m_ServerName };
            return SendAsync<JoinResponse>(Post, "/api/server/join", body, null, m_ServerKey, timeoutSeconds);
        }

        /// <summary>Stores the state of a character. Refusals: <c>character_not_found</c>, <c>state_too_large</c>, <c>invalid_state</c>.</summary>
        /// <param name="characterId">Id of the character.</param>
        /// <param name="snapshotJson">Text of <see cref="Riftstorm.Core.Characters.CharacterSnapshotCodec.ToJson"/>.</param>
        /// <param name="level">Level for the character list.</param>
        /// <param name="mapName">Map for the character list; <c>null</c> when unknown.</param>
        public Task<AccountResult> SaveStateAsync(long characterId, string snapshotJson, int level, string mapName)
        {
            if (!HasServerKey)
            {
                return Task.FromResult(NoServerKey());
            }
            SaveStateRequest body = new() { StateJson = snapshotJson, Level = ClampLevel(level), Map = Limit(mapName, MaxMapNameLength) };
            return SendAsync(Put, "/api/server/characters/" + Id(characterId) + "/state", body, null, m_ServerKey);
        }

        /// <summary>Marks a character offline; safe to repeat.</summary>
        public Task<AccountResult> LeaveAsync(long characterId)
        {
            if (!HasServerKey)
            {
                return Task.FromResult(NoServerKey());
            }
            LeaveRequest body = new() { CharacterId = characterId, ServerName = m_ServerName };
            return SendAsync(Post, "/api/server/leave", body, null, m_ServerKey);
        }

        /// <summary>Replaces the service's list of characters online at this server.</summary>
        /// <param name="players">Every account character that is online here; may be empty.</param>
        public Task<AccountResult> PresenceAsync(IReadOnlyList<PresencePlayer> players)
        {
            if (!HasServerKey)
            {
                return Task.FromResult(NoServerKey());
            }
            PresenceRequest body = new() { ServerName = m_ServerName };
            for (int index = 0; index < players.Count; index++)
            {
                PresencePlayer player = players[index];
                body.Players.Add(new PresencePlayer
                {
                    CharacterId = player.CharacterId,
                    Name = Limit(player.Name, MaxPresenceNameLength),
                    Level = ClampLevel(player.Level),
                    Map = Limit(player.Map, MaxMapNameLength),
                });
            }
            return SendAsync(Post, "/api/server/presence", body, null, m_ServerKey);
        }

        // ---- Plumbing ----

        private async Task<AccountResult<T>> SendAsync<T>(string method, string path, object body,
            string token = null, string serverKey = null, int timeoutSeconds = 0) where T : class
        {
            AccountHttpResponse response = await m_Transport.SendAsync(BuildRequest(method, path, body, token, serverKey, timeoutSeconds));
            return AccountResponses.Read<T>(response);
        }

        private async Task<AccountResult> SendAsync(string method, string path, object body,
            string token = null, string serverKey = null)
        {
            AccountHttpResponse response = await m_Transport.SendAsync(BuildRequest(method, path, body, token, serverKey, 0));
            return AccountResponses.Read(response);
        }

        private AccountHttpRequest BuildRequest(string method, string path, object body, string token, string serverKey, int timeoutSeconds)
        {
            return new AccountHttpRequest
            {
                Method = method,
                Url = m_BaseUrl + path,
                Body = body != null ? AccountJson.Write(body) : null,
                BearerToken = token,
                ServerKey = serverKey,
                TimeoutSeconds = timeoutSeconds > 0 ? Math.Min(timeoutSeconds, m_TimeoutSeconds) : m_TimeoutSeconds,
            };
        }

        private static AccountResult NoServerKey()
        {
            return AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, NoServerKeyMessage);
        }

        private static string Id(long characterId) => characterId.ToString(CultureInfo.InvariantCulture);

        private static int ClampLevel(int level) => Math.Min(MaxLevel, Math.Max(MinLevel, level));

        private static string Limit(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            return text.Length > maxLength ? text.Substring(0, maxLength) : text;
        }
    }

    /// <summary>Turns the HTTP answers of the account service into <see cref="AccountResult"/>s.</summary>
    public static class AccountResponses
    {
        private const int FirstSuccessStatus = 200;
        private const int FirstRedirectStatus = 300;
        private const int FirstServerErrorStatus = 500;

        /// <summary>Result of a request whose success answer has a body of <typeparamref name="T"/>.</summary>
        /// <param name="response">What the transport got back.</param>
        public static AccountResult<T> Read<T>(AccountHttpResponse response) where T : class
        {
            AccountResult failure = ReadFailure(response);
            if (failure != null)
            {
                return AccountResult<T>.From(failure);
            }
            return AccountJson.TryRead(response.Body, out T value)
                ? AccountResult<T>.Ok(response.StatusCode, value)
                : AccountResult<T>.From(Malformed(response.StatusCode));
        }

        /// <summary>Result of a request whose success answer has no body.</summary>
        /// <param name="response">What the transport got back.</param>
        public static AccountResult Read(AccountHttpResponse response)
        {
            return ReadFailure(response) ?? AccountResult.Ok(response.StatusCode);
        }

        /// <summary>The failure <paramref name="response"/> stands for; <c>null</c> for a success status.</summary>
        private static AccountResult ReadFailure(AccountHttpResponse response)
        {
            if (!response.Received)
            {
                return AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, AccountResult.UnreachableMessage);
            }
            int status = response.StatusCode;
            if (status >= FirstSuccessStatus && status < FirstRedirectStatus)
            {
                return null;
            }
            if (AccountJson.TryRead(response.Body, out ErrorResponse error) && !string.IsNullOrEmpty(error.Error))
            {
                string message = string.IsNullOrWhiteSpace(error.Message) ? error.Error : error.Message;
                return AccountResult.Failed(AccountResultStatus.Refused, status, error.Error, message);
            }
            // A failure without the service's error body comes from something in front of it, e.g. a proxy.
            return status >= FirstServerErrorStatus
                ? AccountResult.Failed(AccountResultStatus.Unreachable, status, null, AccountResult.UnreachableMessage)
                : Malformed(status);
        }

        private static AccountResult Malformed(int status)
        {
            return AccountResult.Failed(AccountResultStatus.Malformed, status, null, AccountResult.MalformedMessage);
        }
    }
}
