using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the wire format of the account service: request bodies, answer bodies, the mapping
    /// of HTTP answers to results and the requests the typed client builds.
    /// </summary>
    public sealed class AccountJsonTests
    {
        // ---- Request bodies ----

        [Test]
        public void Request_CredentialsBody()
        {
            string json = AccountJson.Write(new CredentialsRequest { Username = "alva_acc", Password = "secret-12" });

            Assert.AreEqual("{\"username\":\"alva_acc\",\"password\":\"secret-12\"}", json);
        }

        [Test]
        public void Request_CreateCharacterBody()
        {
            string json = AccountJson.Write(new CreateCharacterRequest { Name = "Alva", Gender = 1, Head = 2 });

            Assert.AreEqual("{\"name\":\"Alva\",\"gender\":1,\"head\":2}", json);
        }

        [Test]
        public void Request_JoinBody()
        {
            string json = AccountJson.Write(new JoinRequest { Token = "tok", CharacterId = 7, ServerName = "Riftstorm" });

            Assert.AreEqual("{\"token\":\"tok\",\"character_id\":7,\"server_name\":\"Riftstorm\"}", json);
        }

        [Test]
        public void Request_SaveStateBodyCarriesTheSnapshotAsAnObject()
        {
            string json = AccountJson.Write(new SaveStateRequest { StateJson = AccountSamples.State, Level = 4, Map = "greenfields" });

            Assert.AreEqual("{\"state\":" + AccountSamples.State + ",\"level\":4,\"map\":\"greenfields\"}", json);
        }

        [Test]
        public void Request_SaveStateBodyOfARealSnapshotHoldsItUnquoted()
        {
            CharacterSnapshot snapshot = new() { Level = 12, Gold = 99, Position = new SnapshotPosition { Map = 2, X = 10.5f, Y = 3f } };
            string state = CharacterSnapshotCodec.ToJson(snapshot);

            string json = AccountJson.Write(new SaveStateRequest { StateJson = state, Level = 12, Map = "greenfields" });

            StringAssert.StartsWith("{\"state\":{\"version\":1,\"level\":12,", json);
            Assert.AreEqual("{\"state\":" + state + ",\"level\":12,\"map\":\"greenfields\"}", json);
        }

        [Test]
        public void Request_LeaveBody()
        {
            string json = AccountJson.Write(new LeaveRequest { CharacterId = 7, ServerName = "Riftstorm" });

            Assert.AreEqual("{\"character_id\":7,\"server_name\":\"Riftstorm\"}", json);
        }

        [Test]
        public void Request_PresenceBody()
        {
            PresenceRequest request = new() { ServerName = "Riftstorm" };
            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[]}", AccountJson.Write(request));

            request.Players.Add(new PresencePlayer { CharacterId = 7, Name = "Alva", Level = 4, Map = "greenfields" });
            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[{\"character_id\":7,\"name\":\"Alva\",\"level\":4,\"map\":\"greenfields\"}]}",
                AccountJson.Write(request));
        }

        [Test]
        public void Request_TextIsEscaped()
        {
            string json = AccountJson.Write(new CredentialsRequest { Username = "a\"b", Password = "p\\w\n" });

            Assert.AreEqual("{\"username\":\"a\\\"b\",\"password\":\"p\\\\w\\n\"}", json);
        }

        // ---- Answer bodies ----

        [Test]
        public void Answer_Register()
        {
            Assert.IsTrue(AccountJson.TryRead("{\"account_id\":3,\"username\":\"alva_acc\"}", out RegisterResponse answer));
            Assert.AreEqual(3, answer.AccountId);
            Assert.AreEqual("alva_acc", answer.Username);
        }

        [Test]
        public void Answer_Login()
        {
            string json = "{\"token\":\"" + AccountSamples.Token + "\",\"expires_in_seconds\":43200,\"account_id\":3,\"username\":\"alva_acc\"}";

            Assert.IsTrue(AccountJson.TryRead(json, out LoginResponse answer));
            Assert.AreEqual(AccountSamples.Token, answer.Token);
            Assert.AreEqual(43200, answer.ExpiresInSeconds);
            Assert.AreEqual(3, answer.AccountId);
            Assert.AreEqual("alva_acc", answer.Username);
        }

        [Test]
        public void Answer_CharacterList()
        {
            string json = "{\"characters\":[{\"id\":7,\"name\":\"Alva\",\"gender\":1,\"head\":2,\"level\":4,\"map\":\"greenfields\",\"updated_at\":1764760000},"
                + "{\"id\":9,\"name\":\"Bjorn\",\"gender\":0,\"head\":0,\"level\":1,\"map\":\"\",\"updated_at\":1764760100}],\"max_characters\":8}";

            Assert.IsTrue(AccountJson.TryRead(json, out CharacterListResponse answer));
            Assert.AreEqual(8, answer.MaxCharacters);
            Assert.AreEqual(2, answer.Characters.Count);
            AccountCharacter first = answer.Characters[0];
            Assert.AreEqual(7, first.Id);
            Assert.AreEqual("Alva", first.Name);
            Assert.AreEqual(1, first.Gender);
            Assert.AreEqual(2, first.Head);
            Assert.AreEqual(4, first.Level);
            Assert.AreEqual("greenfields", first.Map);
            Assert.AreEqual(1764760000L, first.UpdatedAt);
            Assert.AreEqual(string.Empty, answer.Characters[1].Map, "a character that never played has an empty map");
        }

        [Test]
        public void Answer_EmptyCharacterList()
        {
            Assert.IsTrue(AccountJson.TryRead("{\"characters\":[],\"max_characters\":8}", out CharacterListResponse answer));
            Assert.IsEmpty(answer.Characters);
        }

        [Test]
        public void Answer_CreatedCharacter()
        {
            string json = "{\"id\":7,\"name\":\"Alva\",\"gender\":1,\"head\":2,\"level\":1,\"map\":\"\",\"updated_at\":1764760000}";

            Assert.IsTrue(AccountJson.TryRead(json, out AccountCharacter answer));
            Assert.AreEqual(7, answer.Id);
            Assert.AreEqual(1, answer.Level);
        }

        [Test]
        public void Answer_JoinOfACharacterThatNeverPlayedHasNoState()
        {
            Assert.IsTrue(AccountJson.TryRead(AccountSamples.Join(7, "Alva", null, gmLevel: 2), out JoinResponse answer));

            Assert.AreEqual(3, answer.AccountId);
            Assert.AreEqual("alva_acc", answer.Username);
            Assert.AreEqual(2, answer.GmLevel);
            Assert.AreEqual(7, answer.Character.Id);
            Assert.AreEqual("Alva", answer.Character.Name);
            Assert.AreEqual(1, answer.Character.Gender);
            Assert.AreEqual(2, answer.Character.Head);
            Assert.AreEqual(4, answer.Character.Level);
            Assert.IsNull(answer.Character.StateJson);
        }

        [Test]
        public void Answer_JoinKeepsTheStateAsTextTheSnapshotCodecReads()
        {
            CharacterSnapshot saved = new() { Level = 12, Experience = 340, Gold = 99, Position = new SnapshotPosition { Map = 2, X = 10.5f, Y = 3.25f } };
            saved.Spells.Add(new SnapshotSpell { Entry = 41, Rank = 3 });
            string state = CharacterSnapshotCodec.ToJson(saved);

            Assert.IsTrue(AccountJson.TryRead(AccountSamples.Join(7, "Alva", state), out JoinResponse answer));

            Assert.AreEqual(state, answer.Character.StateJson, "the state comes back exactly as it was written");
            Assert.IsTrue(CharacterSnapshotCodec.TryFromJson(answer.Character.StateJson, out CharacterSnapshot loaded, out string error), error);
            Assert.AreEqual(12, loaded.Level);
            Assert.AreEqual(340, loaded.Experience);
            Assert.AreEqual(99, loaded.Gold);
            Assert.AreEqual(10.5f, loaded.Position.X);
            Assert.AreEqual(3, loaded.Spells[0].Rank);
        }

        [Test]
        public void Answer_Status()
        {
            string json = "{\"online\":3,\"servers\":[{\"name\":\"Riftstorm\",\"players\":3},{\"name\":\"Test\",\"players\":0}],\"version\":\"1.0.0\"}";

            Assert.IsTrue(AccountJson.TryRead(json, out StatusResponse answer));
            Assert.AreEqual(3, answer.Online);
            Assert.AreEqual(2, answer.Servers.Count);
            Assert.AreEqual("Riftstorm", answer.Servers[0].Name);
            Assert.AreEqual(3, answer.Servers[0].Players);
            Assert.AreEqual("1.0.0", answer.Version);
        }

        [Test]
        public void Answer_ErrorBody()
        {
            Assert.IsTrue(AccountJson.TryRead("{\"error\":\"already_online\",\"message\":\"This character is already in the game.\"}", out ErrorResponse answer));
            Assert.AreEqual("already_online", answer.Error);
            Assert.AreEqual("This character is already in the game.", answer.Message);
        }

        [Test]
        public void Answer_UnknownKeysAreIgnored()
        {
            Assert.IsTrue(AccountJson.TryRead("{\"account_id\":3,\"username\":\"alva_acc\",\"created_at\":1}", out RegisterResponse answer));
            Assert.AreEqual(3, answer.AccountId);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("null")]
        [TestCase("<html>Bad Gateway</html>")]
        [TestCase("{\"account_id\":3")]
        [TestCase("[]")]
        [TestCase("{\"username\":\"alva_acc\"}")]
        [TestCase("{\"account_id\":\"three\",\"username\":\"alva_acc\"}")]
        [TestCase("{\"account_id\":99999999999999999999999,\"username\":\"alva_acc\"}")]
        [TestCase("{\"account_id\":3,\"username\":null}")]
        public void Answer_ThatIsNotWhatTheServiceDocumentsIsRefused(string json)
        {
            Assert.IsFalse(AccountJson.TryRead(json, out RegisterResponse answer));
            Assert.IsNull(answer);
        }

        [Test]
        public void Answer_JoinWithoutAStateFieldIsRefused()
        {
            string json = "{\"account_id\":3,\"username\":\"alva_acc\",\"gm_level\":0,\"character\":{\"id\":7,\"name\":\"Alva\",\"gender\":1,\"head\":2,\"level\":4}}";

            Assert.IsFalse(AccountJson.TryRead(json, out JoinResponse _));
        }

        [Test]
        public void Answer_JoinWithoutACharacterIsRefused()
        {
            Assert.IsFalse(AccountJson.TryRead("{\"account_id\":3,\"username\":\"alva_acc\",\"gm_level\":0}", out JoinResponse _));
            Assert.IsFalse(AccountJson.TryRead("{\"account_id\":3,\"username\":\"alva_acc\",\"gm_level\":0,\"character\":null}", out JoinResponse _));
        }

        // ---- HTTP answer -> result ----

        [Test]
        public void Result_SuccessWithBodyIsOk()
        {
            AccountResult<RegisterResponse> result = AccountResponses.Read<RegisterResponse>(
                new AccountHttpResponse(201, "{\"account_id\":3,\"username\":\"alva_acc\"}"));

            Assert.IsTrue(result.IsOk);
            Assert.AreEqual(AccountResultStatus.Ok, result.Status);
            Assert.AreEqual(201, result.HttpStatus);
            Assert.AreEqual(3, result.Value.AccountId);
            Assert.IsNull(result.ErrorCode);
            Assert.IsNull(result.Message);
        }

        [Test]
        public void Result_SuccessWithoutBodyIsOk()
        {
            AccountResult result = AccountResponses.Read(new AccountHttpResponse(204, null));

            Assert.IsTrue(result.IsOk);
            Assert.AreEqual(204, result.HttpStatus);
        }

        [Test]
        public void Result_RefusalCarriesCodeAndMessageOfTheService()
        {
            AccountResult<JoinResponse> result = AccountResponses.Read<JoinResponse>(
                new AccountHttpResponse(409, AccountSamples.Error("already_online", "This character is already in the game.")));

            Assert.IsFalse(result.IsOk);
            Assert.AreEqual(AccountResultStatus.Refused, result.Status);
            Assert.AreEqual(409, result.HttpStatus);
            Assert.AreEqual(AccountErrorCodes.AlreadyOnline, result.ErrorCode);
            Assert.AreEqual("This character is already in the game.", result.Message);
            Assert.IsNull(result.Value);
            Assert.IsTrue(result.IsRefusedWith(AccountErrorCodes.AlreadyOnline));
            Assert.IsFalse(result.IsRefusedWith(AccountErrorCodes.InvalidToken));
        }

        [Test]
        public void Result_RefusalWithoutMessageShowsTheCode()
        {
            AccountResult result = AccountResponses.Read(new AccountHttpResponse(401, "{\"error\":\"invalid_token\"}"));

            Assert.AreEqual(AccountResultStatus.Refused, result.Status);
            Assert.AreEqual("invalid_token", result.Message);
        }

        [Test]
        public void Result_ServerErrorOfTheServiceIsARefusalWithItsCode()
        {
            AccountResult result = AccountResponses.Read(new AccountHttpResponse(500, AccountSamples.Error("internal_error", "Internal error.")));

            Assert.AreEqual(AccountResultStatus.Refused, result.Status);
            Assert.AreEqual(500, result.HttpStatus);
            Assert.AreEqual("internal_error", result.ErrorCode);
        }

        [Test]
        public void Result_NoAnswerIsUnreachable()
        {
            AccountResult<LoginResponse> result = AccountResponses.Read<LoginResponse>(AccountHttpResponse.NoAnswer);

            Assert.AreEqual(AccountResultStatus.Unreachable, result.Status);
            Assert.AreEqual(0, result.HttpStatus);
            Assert.AreEqual(AccountResult.UnreachableMessage, result.Message);
            Assert.IsNull(result.ErrorCode);
            Assert.IsFalse(result.IsRefusedWith(null));
        }

        [Test]
        public void Result_GatewayErrorWithoutTheServiceBodyIsUnreachable()
        {
            AccountResult result = AccountResponses.Read(new AccountHttpResponse(502, "<html>Bad Gateway</html>"));

            Assert.AreEqual(AccountResultStatus.Unreachable, result.Status);
            Assert.AreEqual(502, result.HttpStatus);
        }

        [TestCase(404, "<html>Not Found</html>")]
        [TestCase(400, "")]
        [TestCase(403, "{\"detail\":\"Forbidden\"}")]
        [TestCase(301, "")]
        public void Result_FailureWithoutTheServiceBodyIsMalformed(int status, string body)
        {
            AccountResult result = AccountResponses.Read(new AccountHttpResponse(status, body));

            Assert.AreEqual(AccountResultStatus.Malformed, result.Status);
            Assert.AreEqual(status, result.HttpStatus);
            Assert.AreEqual(AccountResult.MalformedMessage, result.Message);
        }

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{\"username\":\"alva_acc\"}")]
        public void Result_SuccessStatusWithAnUnreadableBodyIsMalformed(string body)
        {
            AccountResult<RegisterResponse> result = AccountResponses.Read<RegisterResponse>(new AccountHttpResponse(200, body));

            Assert.AreEqual(AccountResultStatus.Malformed, result.Status);
            Assert.IsNull(result.Value);
        }

        // ---- Typed client ----

        [Test]
        public void Client_LoginSendsTheCredentialsWithoutAnyKey()
        {
            FakeAccountService service = new()
            {
                OtherAnswer = new AccountHttpResponse(200,
                    "{\"token\":\"" + AccountSamples.Token + "\",\"expires_in_seconds\":43200,\"account_id\":3,\"username\":\"alva_acc\"}"),
            };
            AccountServiceClient client = new(AccountSamples.BaseUrl + "/", 7, service);

            AccountResult<LoginResponse> result = client.LoginAsync("alva_acc", "secret-12").Result;

            Assert.IsTrue(result.IsOk);
            Assert.AreEqual(AccountSamples.Token, result.Value.Token);
            AccountHttpRequest request = service.Requests[0];
            Assert.AreEqual("POST", request.Method);
            Assert.AreEqual(AccountSamples.BaseUrl + "/api/login", request.Url);
            Assert.AreEqual("{\"username\":\"alva_acc\",\"password\":\"secret-12\"}", request.Body);
            Assert.IsNull(request.BearerToken);
            Assert.IsNull(request.ServerKey);
            Assert.AreEqual(7, request.TimeoutSeconds);
        }

        [Test]
        public void Client_PlayerRoutesUseTheDocumentedMethodsAndTheBearerToken()
        {
            FakeAccountService service = new();
            AccountServiceClient client = new(AccountSamples.BaseUrl, 10, service);

            _ = client.RegisterAsync("alva_acc", "secret-12").Result;
            _ = client.LogoutAsync("tok").Result;
            _ = client.ListCharactersAsync("tok").Result;
            _ = client.CreateCharacterAsync("tok", "Alva", 1, 2).Result;
            _ = client.DeleteCharacterAsync("tok", 7).Result;
            _ = client.StatusAsync().Result;

            Assert.AreEqual(new List<string>
            {
                "/api/register", "/api/logout", "/api/characters", "/api/characters", "/api/characters/7", "/api/status",
            }, service.Paths());
            Assert.AreEqual("POST", service.Requests[0].Method);
            Assert.IsNull(service.Requests[0].BearerToken);
            Assert.AreEqual("POST", service.Requests[1].Method);
            Assert.IsNull(service.Requests[1].Body);
            Assert.AreEqual("tok", service.Requests[1].BearerToken);
            Assert.AreEqual("GET", service.Requests[2].Method);
            Assert.IsNull(service.Requests[2].Body);
            Assert.AreEqual("tok", service.Requests[2].BearerToken);
            Assert.AreEqual("POST", service.Requests[3].Method);
            Assert.AreEqual("{\"name\":\"Alva\",\"gender\":1,\"head\":2}", service.Requests[3].Body);
            Assert.AreEqual("tok", service.Requests[3].BearerToken);
            Assert.AreEqual("DELETE", service.Requests[4].Method);
            Assert.AreEqual("tok", service.Requests[4].BearerToken);
            Assert.AreEqual("GET", service.Requests[5].Method);
            Assert.IsNull(service.Requests[5].BearerToken);
            foreach (AccountHttpRequest request in service.Requests)
            {
                Assert.IsNull(request.ServerKey, request.Url);
            }
        }

        [Test]
        public void Client_JoinShowsTheServerKeyAndNamesTheServer()
        {
            FakeAccountService service = new();
            AccountServiceClient client = AccountSamples.ServerClient(service);

            AccountResult<JoinResponse> result = client.JoinAsync(AccountSamples.Token, 7).Result;

            Assert.IsTrue(result.IsOk);
            AccountHttpRequest request = service.Requests[0];
            Assert.AreEqual("POST", request.Method);
            Assert.AreEqual(AccountSamples.BaseUrl + "/api/server/join", request.Url);
            Assert.AreEqual("{\"token\":\"" + AccountSamples.Token + "\",\"character_id\":7,\"server_name\":\"Riftstorm\"}", request.Body);
            Assert.AreEqual(AccountSamples.ServerKeyValue, request.ServerKey);
            Assert.IsNull(request.BearerToken);
            Assert.AreEqual(10, request.TimeoutSeconds);
        }

        [TestCase(4, 4)]
        [TestCase(30, 10)]
        [TestCase(0, 10)]
        public void Client_JoinTimeoutNeverExceedsTheRequestTimeout(int asked, int expected)
        {
            FakeAccountService service = new();

            _ = AccountSamples.ServerClient(service, timeoutSeconds: 10).JoinAsync("tok", 7, asked).Result;

            Assert.AreEqual(expected, service.Requests[0].TimeoutSeconds);
        }

        [Test]
        public void Client_SaveStatePutsTheSnapshotToTheCharacter()
        {
            FakeAccountService service = new();

            AccountResult result = AccountSamples.ServerClient(service).SaveStateAsync(7, AccountSamples.State, 4, "greenfields").Result;

            Assert.IsTrue(result.IsOk);
            AccountHttpRequest request = service.Requests[0];
            Assert.AreEqual("PUT", request.Method);
            Assert.AreEqual(AccountSamples.BaseUrl + "/api/server/characters/7/state", request.Url);
            Assert.AreEqual("{\"state\":" + AccountSamples.State + ",\"level\":4,\"map\":\"greenfields\"}", request.Body);
            Assert.AreEqual(AccountSamples.ServerKeyValue, request.ServerKey);
        }

        [Test]
        public void Client_SaveStateKeepsLevelAndMapInsideTheLimitsOfTheService()
        {
            FakeAccountService service = new();
            AccountServiceClient client = AccountSamples.ServerClient(service);

            _ = client.SaveStateAsync(7, AccountSamples.State, 0, null).Result;
            _ = client.SaveStateAsync(7, AccountSamples.State, 70000, new string('m', 80)).Result;

            StringAssert.EndsWith(",\"level\":1,\"map\":\"\"}", service.Requests[0].Body);
            StringAssert.EndsWith(",\"level\":65535,\"map\":\"" + new string('m', 64) + "\"}", service.Requests[1].Body);
        }

        [Test]
        public void Client_LeaveAndPresenceNameTheServer()
        {
            FakeAccountService service = new();
            AccountServiceClient client = AccountSamples.ServerClient(service);
            List<PresencePlayer> players = new()
            {
                new PresencePlayer { CharacterId = 7, Name = "Alva", Level = 4, Map = "greenfields" },
                new PresencePlayer { CharacterId = 9, Name = new string('n', 40), Level = 0, Map = null },
            };

            _ = client.LeaveAsync(7).Result;
            _ = client.PresenceAsync(players).Result;

            Assert.AreEqual("POST", service.Requests[0].Method);
            Assert.AreEqual(AccountSamples.BaseUrl + "/api/server/leave", service.Requests[0].Url);
            Assert.AreEqual("{\"character_id\":7,\"server_name\":\"Riftstorm\"}", service.Requests[0].Body);
            Assert.AreEqual("POST", service.Requests[1].Method);
            Assert.AreEqual(AccountSamples.BaseUrl + "/api/server/presence", service.Requests[1].Url);
            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[{\"character_id\":7,\"name\":\"Alva\",\"level\":4,\"map\":\"greenfields\"},"
                + "{\"character_id\":9,\"name\":\"" + new string('n', 32) + "\",\"level\":1,\"map\":\"\"}]}", service.Requests[1].Body);
            Assert.AreEqual(AccountSamples.ServerKeyValue, service.Requests[1].ServerKey);
            Assert.AreEqual(40, players[1].Name.Length, "the caller's list is not changed");
        }

        [Test]
        public void Client_WithoutServerKeySendsNoServerRequest()
        {
            FakeAccountService service = new();
            AccountServiceClient client = new(AccountSamples.BaseUrl, 10, service, AccountSamples.ServerName, serverKey: "");

            AccountResult<JoinResponse> join = client.JoinAsync("tok", 7).Result;
            AccountResult save = client.SaveStateAsync(7, AccountSamples.State, 4, "greenfields").Result;
            AccountResult leave = client.LeaveAsync(7).Result;
            AccountResult presence = client.PresenceAsync(new List<PresencePlayer>()).Result;

            Assert.IsFalse(client.HasServerKey);
            Assert.IsEmpty(service.Requests);
            foreach (AccountResult result in new[] { join, save, leave, presence })
            {
                Assert.AreEqual(AccountResultStatus.Unreachable, result.Status);
                Assert.AreEqual(AccountServiceClient.NoServerKeyMessage, result.Message);
            }
        }

        [Test]
        public void Client_FactoriesTakeUrlTimeoutAndNameFromTheSettings()
        {
            AccountSettings settings = AccountSettings.Default;

            Assert.IsFalse(AccountServiceClient.ForPlayers(settings).HasServerKey);
            Assert.IsTrue(AccountServiceClient.ForServer(settings, ServerKey.Resolve("some-key", null, false)).HasServerKey);
            Assert.IsFalse(AccountServiceClient.ForServer(settings, ServerKey.Resolve(null, null, false)).HasServerKey);
        }
    }
}
