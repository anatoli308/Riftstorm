using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Unity.Netcode;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the connection approval of the server: guests under the guest rule, account
    /// characters through the account service, refusal reasons and clients that leave early.
    /// </summary>
    public sealed class AccountApprovalTests
    {
        private const string Version = "0.1.0";
        private const int MaxPlayers = 3;

        private FakeAccountService m_Service;
        private ApprovedCharacters m_Approved;
        private List<ulong> m_Connected;
        private List<KeyValuePair<ulong, string>> m_Kicked;
        private List<string> m_Log;
        private ServerAccounts m_Accounts;
        private ServerConnectionApproval m_Approval;
        private CharacterOptions m_OptionsBefore;
        private AccountSettings m_SettingsBefore;

        [SetUp]
        public void SetUp()
        {
            m_OptionsBefore = CharacterOptions.Current;
            m_SettingsBefore = AccountSettings.Current;
            CharacterOptions.Current = new CharacterOptions(new[] { 3, 3 });
            PendingCharacterSnapshots.Clear();

            m_Service = new FakeAccountService();
            m_Approved = new ApprovedCharacters();
            m_Connected = new List<ulong>();
            m_Kicked = new List<KeyValuePair<ulong, string>>();
            m_Log = new List<string>();
            m_Accounts = CreateAccounts(guestLogins: true);
            m_Approval = new ServerConnectionApproval(m_Approved, () => m_Connected, MaxPlayers, Version, () => 100d,
                (clientId, reason) => m_Kicked.Add(new KeyValuePair<ulong, string>(clientId, reason)), m_Log.Add)
            {
                Accounts = m_Accounts,
            };
        }

        [TearDown]
        public void TearDown()
        {
            PendingCharacterSnapshots.Clear();
            CharacterOptions.Current = ReferenceEquals(m_OptionsBefore, CharacterOptions.Empty) ? null : m_OptionsBefore;
            AccountSettings.Current = ReferenceEquals(m_SettingsBefore, AccountSettings.Default) ? null : m_SettingsBefore;
        }

        private ServerAccounts CreateAccounts(bool guestLogins)
        {
            return new ServerAccounts(Settings(guestLogins), AccountSamples.ServerClient(m_Service), () => 100d, new RecordedAccountLog().Log);
        }

        private static AccountSettings Settings(bool guestLogins)
        {
            return AccountSettings.FromJson("{\"guest_logins\":" + (guestLogins ? "true" : "false") + "}", null);
        }

        private NetworkManager.ConnectionApprovalResponse CheckGuest(ulong clientId, string name, int gender = 0, int head = 0)
        {
            NetworkManager.ConnectionApprovalResponse response = new();
            m_Approval.Check(clientId, ConnectionPayload.Encode(Version, new CharacterChoice(name, gender, head)), response);
            return response;
        }

        private NetworkManager.ConnectionApprovalResponse CheckAccount(ulong clientId, long characterId, string name = "Alva", string stateJson = null)
        {
            m_Service.JoinAnswer = new AccountHttpResponse(200, AccountSamples.Join(characterId, name, stateJson, gmLevel: 2));
            NetworkManager.ConnectionApprovalResponse response = new();
            m_Approval.Check(clientId, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, characterId), response);
            return response;
        }

        private static void AssertRefused(NetworkManager.ConnectionApprovalResponse response, ConnectStatus status, string detail)
        {
            Assert.IsFalse(response.Approved);
            Assert.IsFalse(response.Pending);
            Assert.IsFalse(response.CreatePlayerObject);
            Assert.AreEqual(status, ConnectionRejection.ToStatus(response.Reason, out string shown));
            Assert.AreEqual(detail, shown);
        }

        private static bool IsJoin(AccountHttpRequest request) => request.Url.EndsWith(FakeAccountService.JoinPath, StringComparison.Ordinal);

        // ---- Guests ----

        [Test]
        public void Guest_IsApprovedWhileGuestsAreAllowed()
        {
            NetworkManager.ConnectionApprovalResponse response = CheckGuest(5, "Gast", gender: 1, head: 2);

            Assert.IsTrue(response.Approved);
            Assert.IsTrue(response.CreatePlayerObject);
            Assert.IsFalse(response.Pending);
            Assert.IsTrue(m_Approved.TryGet(5, out CharacterChoice character));
            Assert.AreEqual(new CharacterChoice("Gast", 1, 2), character);
            Assert.IsEmpty(m_Service.Requests, "a guest never touches the account service");
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
        }

        [Test]
        public void Guest_IsRefusedWhenTheServerRequiresAnAccount()
        {
            m_Approval.Accounts = CreateAccounts(guestLogins: false);

            NetworkManager.ConnectionApprovalResponse response = CheckGuest(5, "Gast");

            AssertRefused(response, ConnectStatus.AccountRejected, "This server requires an account.");
            Assert.AreEqual(0, m_Approved.Count);
        }

        [Test]
        public void Guest_RuleComesFromTheLoadedSettingsWithoutAnAccountConnection()
        {
            m_Approval.Accounts = null;

            AccountSettings.Current = Settings(guestLogins: false);
            AssertRefused(CheckGuest(5, "Gast"), ConnectStatus.AccountRejected, ServerConnectionApproval.GuestsRefusedMessage);

            AccountSettings.Current = Settings(guestLogins: true);
            Assert.IsTrue(CheckGuest(5, "Gast").Approved);
        }

        [Test]
        public void Guest_WithAnInvalidCharacterIsRefused()
        {
            AssertRefused(CheckGuest(5, "G"), ConnectStatus.CharacterRejected, CharacterChoiceRules.Message(CharacterChoiceError.NameTooShort));
            AssertRefused(CheckGuest(5, "Gast", gender: 9), ConnectStatus.CharacterRejected, CharacterChoiceRules.Message(CharacterChoiceError.UnknownGender));
        }

        [Test]
        public void Guest_WithANameThatIsInUseIsRefused()
        {
            CheckGuest(5, "Gast");
            m_Connected.Add(5);

            AssertRefused(CheckGuest(6, "gast"), ConnectStatus.CharacterRejected, CharacterChoiceRules.NameInUseMessage);
        }

        [Test]
        public void Guest_CannotTakeTheNameOfAnAccountCharacterThatIsHere()
        {
            Assert.IsTrue(CheckAccount(11, 7, "Alva").Approved);
            m_Connected.Add(11);

            AssertRefused(CheckGuest(5, "ALVA"), ConnectStatus.CharacterRejected, CharacterChoiceRules.NameInUseMessage);
            Assert.IsEmpty(m_Kicked);
        }

        // ---- Requests that never reach a login ----

        [Test]
        public void Request_OfAnotherVersionIsRefusedForBothKinds()
        {
            NetworkManager.ConnectionApprovalResponse guest = new();
            NetworkManager.ConnectionApprovalResponse account = new();

            m_Approval.Check(5, ConnectionPayload.Encode("0.0.9", new CharacterChoice("Gast", 0, 0)), guest);
            m_Approval.Check(11, ConnectionPayload.EncodeAccount("0.0.9", AccountSamples.Token, 7), account);

            AssertRefused(guest, ConnectStatus.VersionMismatch, Version);
            AssertRefused(account, ConnectStatus.VersionMismatch, Version);
            Assert.IsEmpty(m_Service.Requests);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("0.1.0\nacct1\n\n7")]
        [TestCase("0.1.0\nacct1\ntoken\nseven")]
        [TestCase("0.1.0\nchar1\nAlva\n0\n0")]
        public void Request_ThatIsMalformedIsRefusedWithoutAskingTheService(string payload)
        {
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, payload == null ? null : System.Text.Encoding.UTF8.GetBytes(payload), response);

            Assert.IsFalse(response.Approved);
            Assert.IsFalse(response.Pending);
            Assert.AreEqual(ConnectionRejection.InvalidRequest, response.Reason);
            Assert.IsEmpty(m_Service.Requests);
        }

        [Test]
        public void Request_OnAFullServerIsRefusedAndRunningJoinsCount()
        {
            m_Connected.Add(1);
            m_Connected.Add(2);
            m_Service.HoldWhen = IsJoin;
            NetworkManager.ConnectionApprovalResponse joining = new();
            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), joining);
            Assert.IsTrue(joining.Pending);

            AssertRefused(CheckGuest(5, "Gast"), ConnectStatus.ServerFull, null);

            m_Service.ReleaseHeld(AccountSamples.Refusal(401, AccountErrorCodes.InvalidToken));
            Assert.IsTrue(CheckGuest(5, "Gast").Approved, "the refused join freed its place");
        }

        // ---- Account characters ----

        [Test]
        public void Account_ApprovedStartsWithIdentityAndStateOfTheService()
        {
            NetworkManager.ConnectionApprovalResponse response = CheckAccount(11, 7, "Alva", AccountSamples.State);

            Assert.IsTrue(response.Approved);
            Assert.IsTrue(response.CreatePlayerObject);
            Assert.IsFalse(response.Pending);
            Assert.IsTrue(m_Approved.TryGet(11, out CharacterChoice character));
            Assert.AreEqual(new CharacterChoice("Alva", 1, 2), character, "name, gender and head come from the service, not from the client");
            Assert.IsTrue(m_Accounts.Sessions.TryGet(11, out AccountSession session));
            Assert.AreEqual(7, session.CharacterId);
            Assert.AreEqual(2, session.GmLevel);
            Assert.IsTrue(PendingCharacterSnapshots.TryTake(11, out CharacterSnapshot snapshot), "set before the player spawns");
            Assert.AreEqual(4, snapshot.Level);
            Assert.AreEqual(35, snapshot.Gold);
        }

        [Test]
        public void Account_CharacterThatNeverPlayedStartsWithoutSnapshot()
        {
            Assert.IsTrue(CheckAccount(11, 7).Approved);

            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
        }

        [Test]
        public void Account_StaysPendingUntilTheServiceAnswered()
        {
            m_Service.HoldWhen = IsJoin;
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), response);

            Assert.IsTrue(response.Pending);
            Assert.IsFalse(response.Approved);
            Assert.IsFalse(m_Approved.TryGet(11, out _));

            m_Service.ReleaseHeld(new AccountHttpResponse(200, AccountSamples.Join(7, "Alva", AccountSamples.State)));

            Assert.IsFalse(response.Pending);
            Assert.IsTrue(response.Approved);
            Assert.AreEqual(1, PendingCharacterSnapshots.Count);
        }

        [Test]
        public void Account_JoinUsesTheTimeoutBelowTheApprovalTimeout()
        {
            m_Approval.JoinTimeoutSeconds = 8;

            CheckAccount(11, 7);

            Assert.AreEqual(8, m_Service.Last(FakeAccountService.JoinPath).TimeoutSeconds);
        }

        [TestCase(401, AccountErrorCodes.InvalidToken, "Login expired. Please log in again.")]
        [TestCase(409, AccountErrorCodes.AlreadyOnline, "That character is already online.")]
        [TestCase(403, AccountErrorCodes.CharacterNotOwned, "That character does not belong to your account.")]
        [TestCase(401, AccountErrorCodes.InvalidServerKey, "Account service unavailable.")]
        public void Account_RefusalReachesTheClientAsASentence(int status, string code, string sentence)
        {
            m_Service.JoinAnswer = AccountSamples.Refusal(status, code);
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), response);

            AssertRefused(response, ConnectStatus.AccountRejected, sentence);
            Assert.AreEqual(0, m_Approved.Count);
            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
        }

        [Test]
        public void Account_WithoutAnAnswerOfTheServiceIsRefused()
        {
            m_Service.JoinAnswer = AccountHttpResponse.NoAnswer;
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), response);

            AssertRefused(response, ConnectStatus.AccountRejected, "Account service unavailable.");
        }

        [Test]
        public void Account_WithAStateThatCannotBeLoadedIsRefused()
        {
            NetworkManager.ConnectionApprovalResponse response = CheckAccount(11, 7, "Alva", "{\"version\":99}");

            AssertRefused(response, ConnectStatus.AccountRejected, "That character cannot be loaded. Please contact the server operator.");
            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
        }

        [Test]
        public void Account_LoginWithoutAnAccountConnectionIsRefused()
        {
            m_Approval.Accounts = null;
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), response);

            AssertRefused(response, ConnectStatus.AccountRejected, "Account service unavailable.");
            Assert.IsEmpty(m_Service.Requests);
        }

        [Test]
        public void Account_LoginIsCheckedEvenWhenGuestsAreAllowed()
        {
            m_Service.JoinAnswer = AccountSamples.Refusal(401, AccountErrorCodes.InvalidToken);
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, "stolen-or-expired", 7), response);

            Assert.IsFalse(response.Approved);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.JoinPath));
        }

        [Test]
        public void Account_TokenNeverAppearsInTheLogOrTheReason()
        {
            m_Service.JoinAnswer = AccountSamples.Refusal(401, AccountErrorCodes.InvalidToken);
            NetworkManager.ConnectionApprovalResponse response = new();

            m_Approval.Check(11, ConnectionPayload.EncodeAccount("0.0.9", AccountSamples.Token, 7), response);
            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), response);

            StringAssert.DoesNotContain(AccountSamples.Token, response.Reason);
            foreach (string message in m_Log)
            {
                StringAssert.DoesNotContain(AccountSamples.Token, message);
            }
        }

        [Test]
        public void Account_CharacterTakesItsNameBackFromAGuest()
        {
            Assert.IsTrue(CheckGuest(5, "alva").Approved);
            m_Connected.Add(5);

            NetworkManager.ConnectionApprovalResponse response = CheckAccount(11, 7, "Alva");

            Assert.IsTrue(response.Approved);
            Assert.AreEqual(1, m_Kicked.Count);
            Assert.AreEqual(5UL, m_Kicked[0].Key);
            Assert.AreEqual(ServerConnectionApproval.GuestNameReclaimedMessage, m_Kicked[0].Value);
            Assert.IsFalse(m_Approved.TryGet(5, out _));
            Assert.IsTrue(m_Approved.TryFindByName("Alva", out ulong holder));
            Assert.AreEqual(11UL, holder);
        }

        // ---- Clients that leave early, server stop ----

        [Test]
        public void Disconnect_DuringTheJoinEndsTheRequestWithoutApprovingAnybody()
        {
            m_Service.HoldWhen = IsJoin;
            NetworkManager.ConnectionApprovalResponse response = new();
            m_Approval.Check(11, ConnectionPayload.EncodeAccount(Version, AccountSamples.Token, 7), response);

            m_Approval.ClientDisconnected(11);
            m_Service.ReleaseHeld(new AccountHttpResponse(200, AccountSamples.Join(7, "Alva", AccountSamples.State)));

            Assert.IsFalse(response.Pending);
            Assert.IsFalse(response.Approved);
            Assert.IsTrue(string.IsNullOrEmpty(response.Reason), "nobody is there to read a reason");
            Assert.AreEqual(0, m_Approved.Count);
            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath), "the service had marked the character online");
        }

        [Test]
        public void Disconnect_OfAnApprovedClientBeforeItSpawnedDropsItsSnapshot()
        {
            Assert.IsTrue(CheckAccount(11, 7, "Alva", AccountSamples.State).Approved);
            Assert.AreEqual(1, PendingCharacterSnapshots.Count);

            m_Approval.ClientDisconnected(11);

            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
            Assert.IsFalse(m_Approved.IsNameTaken("Alva"));
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix), "it never played: nothing to save");
        }

        [Test]
        public void Disconnect_OfAGuestFreesItsName()
        {
            CheckGuest(5, "Gast");

            m_Approval.ClientDisconnected(5);

            Assert.IsFalse(m_Approved.IsNameTaken("Gast"));
            Assert.IsEmpty(m_Service.Requests);
        }

        [Test]
        public void Stop_ForgetsApprovalsAndSnapshotsAndStopsTheAccountConnection()
        {
            CheckGuest(5, "Gast");
            CheckAccount(11, 7, "Alva", AccountSamples.State);

            m_Approval.ServerStopped();

            Assert.AreEqual(0, m_Approved.Count);
            Assert.AreEqual(0, PendingCharacterSnapshots.Count);
            Assert.IsTrue(m_Accounts.IsStopped);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
        }

        [Test]
        public void Stop_WithoutAnAccountConnectionOnlyForgets()
        {
            m_Approval.Accounts = null;
            CheckGuest(5, "Gast");

            m_Approval.ServerStopped();

            Assert.AreEqual(0, m_Approved.Count);
        }

        [Test]
        public void Rejection_AccountReasonCarriesTheSentence()
        {
            string reason = ConnectionRejection.Account("Login expired. Please log in again.");

            Assert.AreEqual(ConnectStatus.AccountRejected, ConnectionRejection.ToStatus(reason, out string detail));
            Assert.AreEqual("Login expired. Please log in again.", detail);
        }
    }
}
