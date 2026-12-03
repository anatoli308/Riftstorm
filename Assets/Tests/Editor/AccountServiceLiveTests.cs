using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using UnityEditor;
using UnityEngine.TestTools;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Round trip of the real client (<see cref="UnityWebRequestAccountTransport"/>) against a
    /// running account service. Not part of the normal run: start the service in development
    /// mode first (<c>authserver-riftstorm</c>, <c>RIFTSTORM_AUTH_DEV=1</c>, port 8010), then run
    /// this test by name.
    /// </summary>
    public sealed class AccountServiceLiveTests
    {
        private const double TimeoutSeconds = 90d;
        private const string Password = "live-test-password";
        private const ulong ClientId = 77UL;

        [UnityTest]
        [Explicit("Needs the account service in development mode on http://127.0.0.1:8010.")]
        public IEnumerator Live_RealClientRoundTripsAgainstTheAccountService()
        {
            Task task = RoundTripAsync();
            double deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            while (!task.IsCompleted)
            {
                Assert.Less(EditorApplication.timeSinceStartup, deadline, "the round trip did not finish in time");
                yield return null;
            }
            if (task.IsFaulted)
            {
                ExceptionDispatchInfo.Capture(task.Exception.InnerException).Throw();
            }
        }

        private static async Task RoundTripAsync()
        {
            AccountSettings settings = AccountSettings.Default;
            AccountServiceClient players = AccountServiceClient.ForPlayers(settings);
            AccountServiceClient server = AccountServiceClient.ForServer(settings, ServerKey.Resolve(null, null, isDevelopment: true));
            long stamp = DateTime.UtcNow.Ticks;
            string username = "live_" + Letters(stamp, 10);
            string characterName = "Live" + Letters(stamp, 10);

            AccountResult<StatusResponse> statusBefore = await players.StatusAsync();
            Assert.IsTrue(statusBefore.IsOk, $"the account service does not answer at {settings.AuthUrl}: {statusBefore.Status}, {statusBefore.Message}");
            Assert.IsNotEmpty(statusBefore.Value.Version);

            // Register, login.
            AccountResult<RegisterResponse> registered = await players.RegisterAsync(username, Password);
            Assert.IsTrue(registered.IsOk, Describe(registered));
            Assert.AreEqual(201, registered.HttpStatus);
            Assert.AreEqual(username, registered.Value.Username);
            Assert.IsTrue((await players.RegisterAsync(username, Password)).IsRefusedWith(AccountErrorCodes.UsernameTaken));
            Assert.IsTrue((await players.LoginAsync(username, "wrong-password")).IsRefusedWith(AccountErrorCodes.InvalidCredentials));
            AccountResult<LoginResponse> login = await players.LoginAsync(username, Password);
            Assert.IsTrue(login.IsOk, Describe(login));
            Assert.AreEqual(registered.Value.AccountId, login.Value.AccountId);
            Assert.Greater(login.Value.ExpiresInSeconds, 0);
            string token = login.Value.Token;
            Assert.AreEqual(43, token.Length, "token length the connection payload was sized for");

            // Characters.
            AccountResult<CharacterListResponse> emptyList = await players.ListCharactersAsync(token);
            Assert.IsTrue(emptyList.IsOk, Describe(emptyList));
            Assert.IsEmpty(emptyList.Value.Characters);
            Assert.Greater(emptyList.Value.MaxCharacters, 0);
            AccountResult<AccountCharacter> created = await players.CreateCharacterAsync(token, characterName, 1, 2);
            Assert.IsTrue(created.IsOk, Describe(created));
            Assert.AreEqual(201, created.HttpStatus);
            StringAssert.AreEqualIgnoringCase(characterName, created.Value.Name);
            Assert.AreEqual(1, created.Value.Gender);
            Assert.AreEqual(2, created.Value.Head);
            Assert.AreEqual(1, created.Value.Level);
            Assert.AreEqual(string.Empty, created.Value.Map);
            long characterId = created.Value.Id;
            Assert.IsTrue((await players.CreateCharacterAsync(token, characterName, 0, 0)).IsRefusedWith(AccountErrorCodes.CharacterNameTaken));
            Assert.IsTrue((await players.ListCharactersAsync("not-a-token")).IsRefusedWith(AccountErrorCodes.InvalidToken));

            // Join with the development key.
            AccountServiceClient wrongKey = new(settings.AuthUrl, settings.RequestTimeoutSeconds, new UnityWebRequestAccountTransport(),
                settings.ServerName, "not-the-server-key");
            Assert.IsTrue((await wrongKey.JoinAsync(token, characterId)).IsRefusedWith(AccountErrorCodes.InvalidServerKey));
            Assert.IsTrue((await server.JoinAsync("not-a-token", characterId)).IsRefusedWith(AccountErrorCodes.InvalidToken));
            Assert.IsTrue((await server.JoinAsync(token, long.MaxValue)).IsRefusedWith(AccountErrorCodes.CharacterNotOwned));
            AccountResult<JoinResponse> firstJoin = await server.JoinAsync(token, characterId);
            Assert.IsTrue(firstJoin.IsOk, Describe(firstJoin));
            Assert.AreEqual(registered.Value.AccountId, firstJoin.Value.AccountId);
            Assert.AreEqual(username, firstJoin.Value.Username);
            Assert.AreEqual(0, firstJoin.Value.GmLevel);
            Assert.AreEqual(characterId, firstJoin.Value.Character.Id);
            Assert.IsNull(firstJoin.Value.Character.StateJson, "a new character has no state");
            AccountJoinResult firstDecision = AccountJoinRules.Decide(firstJoin, characterId, new CharacterOptions(new[] { 3, 3 }));
            Assert.IsTrue(firstDecision.Approved);
            Assert.IsNull(firstDecision.Snapshot);
            Assert.AreEqual(new CharacterChoice(created.Value.Name, 1, 2), firstDecision.Character);
            Assert.IsTrue((await server.JoinAsync(token, characterId)).IsRefusedWith(AccountErrorCodes.AlreadyOnline));
            Assert.IsTrue((await players.DeleteCharacterAsync(token, characterId)).IsRefusedWith(AccountErrorCodes.CharacterOnline));

            // Presence and status.
            List<PresencePlayer> online = new() { new PresencePlayer { CharacterId = characterId, Name = created.Value.Name, Level = 1, Map = string.Empty } };
            AccountResult presence = await server.PresenceAsync(online);
            Assert.IsTrue(presence.IsOk, Describe(presence));
            AccountResult<StatusResponse> statusOnline = await players.StatusAsync();
            Assert.IsTrue(statusOnline.IsOk, Describe(statusOnline));
            Assert.AreEqual(1, PlayersOf(statusOnline.Value, settings.ServerName));
            Assert.GreaterOrEqual(statusOnline.Value.Online, 1);

            // Save a real snapshot, leave, join again.
            CharacterSnapshot saved = SampleSnapshot();
            string savedJson = CharacterSnapshotCodec.ToJson(saved);
            AccountResult save = await server.SaveStateAsync(characterId, savedJson, saved.Level, "greenfields");
            Assert.IsTrue(save.IsOk, Describe(save));
            Assert.AreEqual(204, save.HttpStatus);
            Assert.IsTrue((await server.SaveStateAsync(long.MaxValue, savedJson, saved.Level, "greenfields")).IsRefusedWith("character_not_found"));
            Assert.IsTrue((await server.LeaveAsync(characterId)).IsOk);
            Assert.IsTrue((await server.LeaveAsync(characterId)).IsOk, "leaving twice is allowed");
            AccountResult<JoinResponse> secondJoin = await server.JoinAsync(token, characterId);
            Assert.IsTrue(secondJoin.IsOk, Describe(secondJoin));
            Assert.AreEqual(saved.Level, secondJoin.Value.Character.Level);
            AccountJoinResult secondDecision = AccountJoinRules.Decide(secondJoin, characterId, new CharacterOptions(new[] { 3, 3 }));
            Assert.IsTrue(secondDecision.Approved, secondDecision.Detail);
            Assert.AreEqual(savedJson, CharacterSnapshotCodec.ToJson(secondDecision.Snapshot), "the state comes back as it was saved");
            Assert.IsTrue((await server.LeaveAsync(characterId)).IsOk);

            // The server-side flow with the real transport: join, start, leave saves and reports.
            await ServerFlowAsync(settings, server, token, characterId);
            AccountResult<JoinResponse> thirdJoin = await server.JoinAsync(token, characterId);
            Assert.IsTrue(thirdJoin.IsOk, Describe(thirdJoin));
            Assert.AreEqual(FlowLevel, thirdJoin.Value.Character.Level);
            StringAssert.Contains("\"gold\":4242", thirdJoin.Value.Character.StateJson);
            Assert.IsTrue((await server.LeaveAsync(characterId)).IsOk);

            // Empty report, character list, cleanup.
            Assert.IsTrue((await server.PresenceAsync(new List<PresencePlayer>())).IsOk);
            AccountResult<StatusResponse> statusAfter = await players.StatusAsync();
            Assert.AreEqual(0, PlayersOf(statusAfter.Value, settings.ServerName));
            AccountResult<CharacterListResponse> list = await players.ListCharactersAsync(token);
            Assert.AreEqual(1, list.Value.Characters.Count);
            Assert.AreEqual(FlowLevel, list.Value.Characters[0].Level);
            Assert.AreEqual("darkwood", list.Value.Characters[0].Map);
            AccountResult deleted = await players.DeleteCharacterAsync(token, characterId);
            Assert.IsTrue(deleted.IsOk, Describe(deleted));
            Assert.IsTrue((await players.LogoutAsync(token)).IsOk);
            Assert.IsTrue((await players.ListCharactersAsync(token)).IsRefusedWith(AccountErrorCodes.InvalidToken));
        }

        private const int FlowLevel = 9;

        private static async Task ServerFlowAsync(AccountSettings settings, AccountServiceClient server, string token, long characterId)
        {
            RecordedAccountLog log = new();
            CharacterSnapshot played = SampleSnapshot();
            played.Level = FlowLevel;
            played.Gold = 4242;
            ServerAccounts accounts = new(settings, server, () => EditorApplication.timeSinceStartup, log.Log)
            {
                CharacterSource = new FixedPlayer(new CharacterStateCapture(CharacterSnapshotCodec.ToJson(played), played.Level, "darkwood")),
            };

            AccountJoinResult join = await accounts.JoinAsync(ClientId, token, characterId, new CharacterOptions(new[] { 3, 3 }));
            Assert.IsTrue(join.Approved, $"{join.Refusal}: {join.Detail}");
            Assert.AreEqual(SampleSnapshot().Level, join.Snapshot.Level);
            accounts.PlayerStarted(ClientId, maySave: true);
            accounts.Tick();
            await UntilIdleAsync(accounts);
            AccountResult<StatusResponse> status = await AccountServiceClient.ForPlayers(settings).StatusAsync();
            Assert.AreEqual(1, PlayersOf(status.Value, settings.ServerName), "the presence report of ServerAccounts arrived");

            accounts.PlayerLeaving(ClientId);
            accounts.ClientDisconnected(ClientId);
            await UntilIdleAsync(accounts);
            accounts.Stop();
            await UntilIdleAsync(accounts);

            Assert.IsEmpty(log.Errors, string.Join(" | ", log.Errors));
            Assert.IsEmpty(log.Warnings, string.Join(" | ", log.Warnings));
        }

        private static async Task UntilIdleAsync(ServerAccounts accounts)
        {
            while (accounts.HasPendingWork)
            {
                accounts.Tick();
                await Task.Delay(20);
            }
        }

        private static CharacterSnapshot SampleSnapshot()
        {
            CharacterSnapshot snapshot = new()
            {
                Level = 7,
                Experience = 1234,
                StatPoints = 2,
                Gold = 150,
                Health = 80,
                Mana = 40,
                PvpEnabled = true,
                Position = new SnapshotPosition { Map = 2, X = 12.5f, Y = 30.25f },
            };
            snapshot.SpentStats["strength"] = 5;
            snapshot.Spells.Add(new SnapshotSpell { Entry = 41, Rank = 2 });
            snapshot.Inventory.Add(new SnapshotStack { Bag = -1, Slot = 0, Count = 3, Item = new SnapshotItem { Template = 6701 } });
            snapshot.Equipment.Add(new SnapshotSlotItem { Slot = 9, Item = new SnapshotItem { Template = 6702, Rarity = 2 } });
            return snapshot;
        }

        private static int PlayersOf(StatusResponse status, string serverName)
        {
            foreach (ServerPopulation server in status.Servers)
            {
                if (server.Name == serverName)
                {
                    return server.Players;
                }
            }
            return -1;
        }

        private static string Describe(AccountResult result)
        {
            return $"{result.Status}, HTTP {result.HttpStatus}, {result.ErrorCode}: {result.Message}";
        }

        /// <summary><paramref name="count"/> lowercase letters derived from <paramref name="value"/>.</summary>
        private static string Letters(long value, int count)
        {
            StringBuilder text = new(count);
            for (int index = 0; index < count; index++)
            {
                text.Append((char)('a' + (int)(value % 26)));
                value /= 26;
            }
            return text.ToString();
        }

        /// <summary>One spawned player whose capture never changes.</summary>
        private sealed class FixedPlayer : IServerCharacterSource
        {
            private readonly CharacterStateCapture m_Capture;

            public FixedPlayer(CharacterStateCapture capture)
            {
                m_Capture = capture;
            }

            public bool TryCapture(ulong clientId, out CharacterStateCapture capture)
            {
                capture = m_Capture;
                return true;
            }

            public bool TryDescribe(ulong clientId, out int level, out string mapName)
            {
                level = m_Capture.Level;
                mapName = m_Capture.MapName;
                return true;
            }
        }
    }
}
