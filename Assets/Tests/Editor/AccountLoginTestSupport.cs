using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// The player side of the account service in memory: accounts, login tokens and characters
    /// with the status codes, error codes and sentences of authserver-riftstorm. It can lose the
    /// connection, answer nonsense, throw, and hold requests until <see cref="ReleaseHeld"/>.
    /// </summary>
    internal sealed class FakePlayerService : IAccountTransport
    {
        public const string StatusPath = "/api/status";
        public const string RegisterPath = "/api/register";
        public const string LoginPath = "/api/login";
        public const string LogoutPath = "/api/logout";
        public const string CharactersPath = "/api/characters";

        private readonly Dictionary<string, FakeAccount> m_Accounts = new();
        private readonly Dictionary<string, long> m_Tokens = new();
        private readonly List<FakeCharacter> m_Characters = new();
        private readonly List<KeyValuePair<AccountHttpRequest, TaskCompletionSource<AccountHttpResponse>>> m_Held = new();
        private long m_NextId = 1;

        /// <summary>Every request in the order it was sent.</summary>
        public List<AccountHttpRequest> Requests { get; } = new();

        /// <summary>Limit of characters per account.</summary>
        public int MaxCharacters { get; set; } = 8;

        /// <summary>Players the status route reports.</summary>
        public int Online { get; set; } = 3;

        /// <summary>True: no request gets an answer.</summary>
        public bool Unreachable { get; set; }

        /// <summary>When set, a request whose path holds it gets a body that is not JSON.</summary>
        public string GarbageFor { get; set; }

        /// <summary>When set, sending throws it.</summary>
        public Exception ThrowOnSend { get; set; }

        /// <summary>Requests that stay under way; <c>null</c> answers everything at once.</summary>
        public Func<AccountHttpRequest, bool> HoldWhen { get; set; }

        /// <summary>Characters the service counts as online (they cannot be deleted).</summary>
        public HashSet<long> OnlineCharacters { get; } = new();

        /// <summary>Number of login tokens the service accepts.</summary>
        public int TokenCount => m_Tokens.Count;

        /// <summary>Number of requests that wait for <see cref="ReleaseHeld"/>.</summary>
        public int HeldCount => m_Held.Count;

        /// <inheritdoc/>
        public Task<AccountHttpResponse> SendAsync(AccountHttpRequest request)
        {
            Requests.Add(request);
            if (ThrowOnSend != null)
            {
                throw ThrowOnSend;
            }
            if (HoldWhen != null && HoldWhen(request))
            {
                TaskCompletionSource<AccountHttpResponse> pending = new();
                m_Held.Add(new KeyValuePair<AccountHttpRequest, TaskCompletionSource<AccountHttpResponse>>(request, pending));
                return pending.Task;
            }
            return Task.FromResult(Answer(request));
        }

        /// <summary>Answers the oldest held request now.</summary>
        public void ReleaseHeld()
        {
            KeyValuePair<AccountHttpRequest, TaskCompletionSource<AccountHttpResponse>> held = m_Held[0];
            m_Held.RemoveAt(0);
            held.Value.SetResult(Answer(held.Key));
        }

        /// <summary>Makes every login token invalid, as after the session lifetime.</summary>
        public void ExpireTokens() => m_Tokens.Clear();

        /// <summary>Creates an account with characters without going through the routes; returns the ids of the characters.</summary>
        public long[] Seed(string username, string password, params string[] characterNames)
        {
            FakeAccount account = new() { Id = m_NextId++, Username = username, Password = password };
            m_Accounts[username.ToLowerInvariant()] = account;
            long[] ids = new long[characterNames.Length];
            for (int index = 0; index < characterNames.Length; index++)
            {
                FakeCharacter character = new() { Id = m_NextId++, AccountId = account.Id, Name = characterNames[index], Level = 1, Map = string.Empty };
                m_Characters.Add(character);
                ids[index] = character.Id;
            }
            return ids;
        }

        /// <summary>Sets what the game server saved for a character.</summary>
        public void SetProgress(long characterId, int level, string map)
        {
            FakeCharacter character = m_Characters.Find(candidate => candidate.Id == characterId);
            character.Level = level;
            character.Map = map;
        }

        /// <summary>Number of recorded requests with <paramref name="method"/> whose path starts with <paramref name="path"/>.</summary>
        public int Count(string method, string path)
        {
            int count = 0;
            for (int index = 0; index < Requests.Count; index++)
            {
                if (Requests[index].Method == method && PathOf(Requests[index]).StartsWith(path, StringComparison.Ordinal))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>The newest recorded request.</summary>
        public AccountHttpRequest Last => Requests[Requests.Count - 1];

        /// <summary>Path of a request after the base URL.</summary>
        public static string PathOf(AccountHttpRequest request) => request.Url.Substring(AccountSamples.BaseUrl.Length);

        private AccountHttpResponse Answer(AccountHttpRequest request)
        {
            string path = PathOf(request);
            if (Unreachable)
            {
                return AccountHttpResponse.NoAnswer;
            }
            if (GarbageFor != null && path.Contains(GarbageFor))
            {
                return new AccountHttpResponse(200, "<html>proxy</html>");
            }
            switch (request.Method + " " + path)
            {
                case "GET " + StatusPath:
                    return new AccountHttpResponse(200, "{\"online\":" + Online + ",\"servers\":[],\"version\":\"1.0\"}");
                case "POST " + RegisterPath:
                    return Register(request);
                case "POST " + LoginPath:
                    return Login(request);
            }
            if (request.BearerToken == null || !m_Tokens.TryGetValue(request.BearerToken, out long accountId))
            {
                return Refuse(401, AccountErrorCodes.InvalidToken, "The login session is invalid or has expired.");
            }
            if (request.Method == "POST" && path == LogoutPath)
            {
                m_Tokens.Remove(request.BearerToken);
                return new AccountHttpResponse(204, string.Empty);
            }
            if (request.Method == "GET" && path == CharactersPath)
            {
                return new AccountHttpResponse(200, ListJson(accountId));
            }
            if (request.Method == "POST" && path == CharactersPath)
            {
                return Create(request, accountId);
            }
            if (request.Method == "DELETE" && path.StartsWith(CharactersPath + "/", StringComparison.Ordinal))
            {
                return Delete(path.Substring(CharactersPath.Length + 1), accountId);
            }
            return Refuse(404, "not_found", "Not found.");
        }

        private AccountHttpResponse Register(AccountHttpRequest request)
        {
            AccountJson.TryRead(request.Body, out CredentialsRequest body);
            if (AccountInputRules.UsernameProblem(body.Username) != null)
            {
                return Refuse(400, AccountErrorCodes.InvalidUsername, "The account name must have 3 to 16 characters: letters, digits or underscore.");
            }
            if (AccountInputRules.PasswordProblem(body.Password) != null)
            {
                return Refuse(400, AccountErrorCodes.InvalidPassword, "The password must have 8 to 128 characters.");
            }
            if (m_Accounts.ContainsKey(body.Username.ToLowerInvariant()))
            {
                return Refuse(409, AccountErrorCodes.UsernameTaken, "This account name is already taken.");
            }
            Seed(body.Username, body.Password);
            FakeAccount account = m_Accounts[body.Username.ToLowerInvariant()];
            return new AccountHttpResponse(201, "{\"account_id\":" + account.Id + ",\"username\":\"" + account.Username + "\"}");
        }

        private AccountHttpResponse Login(AccountHttpRequest request)
        {
            AccountJson.TryRead(request.Body, out CredentialsRequest body);
            if (!m_Accounts.TryGetValue(body.Username.ToLowerInvariant(), out FakeAccount account) || account.Password != body.Password)
            {
                return Refuse(401, AccountErrorCodes.InvalidCredentials, "Wrong account name or password.");
            }
            string token = "token-" + (m_NextId++).ToString(CultureInfo.InvariantCulture) + "-q3J8mZ0Yt1c5nB7vK9xD2fH4sL6pR8wA";
            m_Tokens[token] = account.Id;
            return new AccountHttpResponse(200, "{\"token\":\"" + token + "\",\"expires_in_seconds\":43200,\"account_id\":"
                + account.Id + ",\"username\":\"" + account.Username + "\"}");
        }

        private AccountHttpResponse Create(AccountHttpRequest request, long accountId)
        {
            AccountJson.TryRead(request.Body, out CreateCharacterRequest body);
            if (AccountInputRules.CharacterNameProblem(body.Name) != null)
            {
                return Refuse(400, AccountErrorCodes.InvalidCharacterName, "The character name must have 3 to 16 letters (A-Z).");
            }
            string name = AccountInputRules.NormalizeCharacterName(body.Name);
            if (m_Characters.Exists(character => character.Name == name))
            {
                return Refuse(409, AccountErrorCodes.CharacterNameTaken, "This character name is already taken.");
            }
            if (m_Characters.FindAll(character => character.AccountId == accountId).Count >= MaxCharacters)
            {
                return Refuse(409, AccountErrorCodes.CharacterLimitReached, "An account can have at most " + MaxCharacters + " characters.");
            }
            FakeCharacter created = new() { Id = m_NextId++, AccountId = accountId, Name = name, Gender = body.Gender, Head = body.Head, Level = 1, Map = string.Empty };
            m_Characters.Add(created);
            return new AccountHttpResponse(201, created.ToJson());
        }

        private AccountHttpResponse Delete(string idText, long accountId)
        {
            long id = long.Parse(idText, CultureInfo.InvariantCulture);
            FakeCharacter character = m_Characters.Find(candidate => candidate.Id == id && candidate.AccountId == accountId);
            if (character == null)
            {
                return Refuse(404, AccountErrorCodes.CharacterNotFound, "This character does not exist.");
            }
            if (OnlineCharacters.Contains(id))
            {
                return Refuse(409, AccountErrorCodes.CharacterOnline, "This character is in the game. Log it out first.");
            }
            m_Characters.Remove(character);
            return new AccountHttpResponse(204, string.Empty);
        }

        private string ListJson(long accountId)
        {
            List<string> rows = new();
            foreach (FakeCharacter character in m_Characters)
            {
                if (character.AccountId == accountId)
                {
                    rows.Add(character.ToJson());
                }
            }
            return "{\"characters\":[" + string.Join(",", rows) + "],\"max_characters\":" + MaxCharacters + "}";
        }

        private static AccountHttpResponse Refuse(int status, string code, string message)
        {
            return new AccountHttpResponse(status, AccountSamples.Error(code, message));
        }

        private sealed class FakeAccount
        {
            public long Id;
            public string Username;
            public string Password;
        }

        private sealed class FakeCharacter
        {
            public long Id;
            public long AccountId;
            public string Name;
            public int Gender;
            public int Head;
            public int Level;
            public string Map;

            public string ToJson()
            {
                return "{\"id\":" + Id + ",\"name\":\"" + Name + "\",\"gender\":" + Gender + ",\"head\":" + Head
                    + ",\"level\":" + Level + ",\"map\":\"" + Map + "\",\"updated_at\":1764760000}";
            }
        }
    }

    /// <summary>An <see cref="AccountFlow"/> over a <see cref="FakePlayerService"/> with a memory, a clock and the recorded "enter world" calls.</summary>
    internal sealed class LoginFlowHarness
    {
        public const string Version = "0.9.1";

        /// <summary>The fake account service.</summary>
        public FakePlayerService Service { get; } = new();

        /// <summary>What the memory stored, by key.</summary>
        public Dictionary<string, string> Stored { get; } = new();

        /// <summary>Every call of the "enter world" delegate as <c>address:port:token:characterId</c>.</summary>
        public List<string> Entered { get; } = new();

        /// <summary>Seconds of the injected clock.</summary>
        public double Now { get; set; } = 1000d;

        /// <summary>Number of <see cref="AccountFlowState.Changed"/> events.</summary>
        public int Changes { get; private set; }

        /// <summary>The flow under test.</summary>
        public AccountFlow Flow { get; }

        /// <summary>Shortcut for the state of the flow.</summary>
        public AccountFlowState State => Flow.State;

        public LoginFlowHarness(bool guestsAllowed = true)
        {
            AccountMemory memory = new(
                key => Stored.TryGetValue(key, out string value) ? value : string.Empty,
                (key, value) => Stored[key] = value);
            AccountServiceClient client = new(AccountSamples.BaseUrl, 10, Service);
            Flow = new AccountFlow(client, memory, () => Now,
                (address, port, token, characterId) => Entered.Add(address + ":" + port + ":" + token + ":" + characterId),
                guestsAllowed, Version);
            Flow.State.Changed += () => Changes++;
        }

        /// <summary>Runs a flow call that must finish at once (nothing is held) and rethrows what it threw.</summary>
        public static void Run(Task call)
        {
            Assert.IsTrue(call.IsCompleted, "the call is still waiting for an answer");
            call.GetAwaiter().GetResult();
        }

        /// <summary>Seeds an account with characters and logs in; returns the character ids.</summary>
        public long[] LogInWith(params string[] characterNames)
        {
            long[] ids = Service.Seed("alva_acc", "secret-123", characterNames);
            Run(Flow.LoginAsync("alva_acc", "secret-123"));
            Assert.IsTrue(State.Session.IsLoggedIn, "login failed: " + State.Notice.Text);
            return ids;
        }
    }

    /// <summary>Base of the account flow tests: a fresh harness and fixed character options (two bodies, 2 and 1 heads) for every test.</summary>
    public abstract class AccountFlowFixture
    {
        private protected const string Password = "secret-123";
        private protected const string Address = "127.0.0.1";
        private protected const string Port = "7777";

        private CharacterOptions m_OptionsBefore;

        private protected LoginFlowHarness Harness { get; private set; }

        private protected AccountFlow Flow => Harness.Flow;

        private protected AccountFlowState State => Harness.State;

        private protected FakePlayerService Service => Harness.Service;

        [SetUp]
        public void CreateHarness()
        {
            m_OptionsBefore = CharacterOptions.Current;
            CharacterOptions.Current = new CharacterOptions(new[] { 2, 1 });
            Harness = new LoginFlowHarness();
        }

        [TearDown]
        public void RestoreOptions()
        {
            CharacterOptions.Current = m_OptionsBefore;
        }
    }
}
