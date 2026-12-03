using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>Covers the queue that sends character states and leave notices to the account service.</summary>
    public sealed class CharacterSaveQueueTests
    {
        private const string StatePath = "/api/server/characters/7/state";

        private FakeAccountService m_Service;
        private RecordedAccountLog m_Log;
        private CharacterSaveQueue m_Queue;
        private double m_Now;

        [SetUp]
        public void SetUp()
        {
            m_Service = new FakeAccountService();
            m_Log = new RecordedAccountLog();
            m_Now = 1000d;
            m_Queue = new CharacterSaveQueue(AccountSamples.ServerClient(m_Service), () => m_Now, m_Log.Log);
        }

        private static CharacterSave Save(string stateJson = AccountSamples.State, bool leaveAfter = false, long characterId = 7,
            string name = "Alva", int level = 4)
        {
            return new CharacterSave
            {
                CharacterId = characterId,
                Name = name,
                StateJson = stateJson,
                Level = level,
                MapName = "greenfields",
                LeaveAfter = leaveAfter,
            };
        }

        private void Advance(double seconds)
        {
            m_Now += seconds;
            m_Queue.Update();
        }

        private static bool IsState(AccountHttpRequest request) => request.Url.EndsWith(FakeAccountService.StateSuffix, StringComparison.Ordinal);

        [Test]
        public void Save_IsSentAtOnceAndForgottenWhenStored()
        {
            m_Queue.Enqueue(Save());

            Assert.AreEqual(new List<string> { StatePath }, m_Service.Paths());
            Assert.AreEqual("PUT", m_Service.Requests[0].Method);
            Assert.AreEqual("{\"state\":" + AccountSamples.State + ",\"level\":4,\"map\":\"greenfields\"}", m_Service.Requests[0].Body);
            Assert.IsFalse(m_Queue.IsPending(7));
            Assert.AreEqual(0, m_Queue.Count);
            Assert.IsEmpty(m_Log.Warnings);
            Assert.IsEmpty(m_Log.Errors);
        }

        [Test]
        public void Save_OfALeavingCharacterIsFollowedByTheLeaveNotice()
        {
            m_Queue.Enqueue(Save(leaveAfter: true));

            Assert.AreEqual(new List<string> { StatePath, FakeAccountService.LeavePath }, m_Service.Paths());
            Assert.AreEqual("{\"character_id\":7,\"server_name\":\"Riftstorm\"}", m_Service.Requests[1].Body);
            Assert.AreEqual(0, m_Queue.Count);
        }

        [Test]
        public void Save_WithoutStateSendsOnlyTheLeaveNotice()
        {
            m_Queue.Enqueue(Save(stateJson: null, leaveAfter: true));

            Assert.AreEqual(new List<string> { FakeAccountService.LeavePath }, m_Service.Paths());
            Assert.AreEqual(0, m_Queue.Count);
        }

        [Test]
        public void Save_WithoutStateAndWithoutLeaveSendsNothing()
        {
            m_Queue.Enqueue(Save(stateJson: null));

            Assert.IsEmpty(m_Service.Requests);
            Assert.AreEqual(0, m_Queue.Count);
        }

        [Test]
        public void Save_OnlyOneRequestPerCharacterIsUnderWay()
        {
            m_Service.HoldWhen = IsState;

            m_Queue.Enqueue(Save());
            m_Queue.Enqueue(Save(level: 5));
            m_Queue.Enqueue(Save(level: 6));
            m_Queue.Update();

            Assert.AreEqual(1, m_Service.Requests.Count);
            Assert.IsTrue(m_Queue.IsPending(7));
        }

        [Test]
        public void Save_NewerStateReplacesTheOneThatWaits()
        {
            m_Service.HoldWhen = IsState;
            m_Queue.Enqueue(Save(level: 4));
            m_Queue.Enqueue(Save(level: 5));
            m_Queue.Enqueue(Save(level: 6));
            m_Service.HoldWhen = null;

            m_Service.ReleaseHeld(new AccountHttpResponse(204, string.Empty));

            Assert.AreEqual(2, m_Service.Requests.Count, "the state of level 5 was never sent");
            StringAssert.Contains("\"level\":6,\"map\"", m_Service.Requests[1].Body);
            Assert.AreEqual(0, m_Queue.Count);
        }

        [Test]
        public void Save_OfAnotherCharacterDoesNotWait()
        {
            m_Service.HoldWhen = IsState;

            m_Queue.Enqueue(Save(characterId: 7));
            m_Queue.Enqueue(Save(characterId: 8));

            Assert.AreEqual(2, m_Service.Requests.Count);
            Assert.AreEqual(2, m_Queue.Count);
        }

        [Test]
        public void Retry_PausesGrow()
        {
            Assert.AreEqual(5d, CharacterSaveQueue.RetryPauseSeconds(1));
            Assert.AreEqual(15d, CharacterSaveQueue.RetryPauseSeconds(2));
            Assert.AreEqual(45d, CharacterSaveQueue.RetryPauseSeconds(3));
            Assert.AreEqual(120d, CharacterSaveQueue.RetryPauseSeconds(4));
            Assert.AreEqual(300d, CharacterSaveQueue.RetryPauseSeconds(5));
            Assert.AreEqual(300d, CharacterSaveQueue.RetryPauseSeconds(50), "the longest pause repeats");
            Assert.AreEqual(5d, CharacterSaveQueue.RetryPauseSeconds(0));
        }

        [Test]
        public void Retry_FailedSaveIsRepeatedOnlyWhenItsPauseIsOver()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save());
            Assert.AreEqual(1, m_Service.Requests.Count);
            Assert.IsTrue(m_Queue.IsPending(7));

            Advance(4.9d);
            Assert.AreEqual(1, m_Service.Requests.Count, "not due yet");

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            Advance(0.2d);

            Assert.AreEqual(2, m_Service.Requests.Count);
            Assert.IsFalse(m_Queue.IsPending(7));
            Assert.AreEqual(1, m_Log.Warnings.Count);
            Assert.IsEmpty(m_Log.Errors);
        }

        [Test]
        public void Retry_AutosaveIsGivenUpAfterTheLastRetryAndReported()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save());

            for (int retry = 1; retry <= CharacterSaveQueue.MaxRetries; retry++)
            {
                Assert.IsTrue(m_Queue.IsPending(7), $"before retry {retry}");
                Advance(CharacterSaveQueue.RetryPauseSeconds(retry));
                Assert.AreEqual(1 + retry, m_Service.Requests.Count);
            }

            Assert.IsFalse(m_Queue.IsPending(7), "given up");
            Assert.AreEqual(CharacterSaveQueue.MaxRetries, m_Log.Warnings.Count);
            Assert.AreEqual(1, m_Log.Errors.Count);
            StringAssert.Contains("NOT saved", m_Log.Errors[0]);
            Advance(1000d);
            Assert.AreEqual(1 + CharacterSaveQueue.MaxRetries, m_Service.Requests.Count);
        }

        [Test]
        public void Retry_LastStateOfALeavingCharacterIsNeverGivenUp()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save(leaveAfter: true));

            for (int retry = 1; retry <= CharacterSaveQueue.MaxRetries + 3; retry++)
            {
                Advance(CharacterSaveQueue.RetryPauseSeconds(retry));
            }

            Assert.AreEqual(1 + CharacterSaveQueue.MaxRetries + 3, m_Service.Requests.Count);
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.LeavePath), "online until its state is stored");
            Assert.IsTrue(m_Queue.IsPending(7));
            Assert.IsEmpty(m_Log.Errors);

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            Advance(300d);

            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
            Assert.IsFalse(m_Queue.IsPending(7));
        }

        [TestCase(404, "character_not_found")]
        [TestCase(413, "state_too_large")]
        [TestCase(400, "invalid_state")]
        [TestCase(422, "invalid_request")]
        public void Retry_RefusalAboutTheRequestIsFinal(int status, string code)
        {
            m_Service.StateAnswer = AccountSamples.Refusal(status, code);

            m_Queue.Enqueue(Save(leaveAfter: true));
            Advance(1000d);

            Assert.AreEqual(1, m_Service.Count(FakeAccountService.StateSuffix));
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath), "the character still leaves");
            Assert.AreEqual(1, m_Log.Errors.Count);
            StringAssert.Contains(code, m_Log.Errors[0]);
            Assert.AreEqual(0, m_Queue.Count);
        }

        [TestCase(500, "internal_error")]
        [TestCase(429, "too_many_attempts")]
        [TestCase(401, "invalid_server_key")]
        public void Retry_RefusalThatMayPassLaterIsRepeated(int status, string code)
        {
            m_Service.StateAnswer = AccountSamples.Refusal(status, code);
            m_Queue.Enqueue(Save());

            Advance(5d);

            Assert.AreEqual(2, m_Service.Requests.Count);
            Assert.IsTrue(m_Queue.IsPending(7));
        }

        [Test]
        public void Retry_GatewayErrorIsRepeated()
        {
            m_Service.StateAnswer = new AccountHttpResponse(502, "<html>Bad Gateway</html>");
            m_Queue.Enqueue(Save());

            Advance(5d);

            Assert.AreEqual(2, m_Service.Requests.Count);
        }

        [Test]
        public void Retry_NewerStateStartsWithoutPauseAndWithAllRetries()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save(level: 4));
            Advance(5d);
            Advance(15d);
            Assert.AreEqual(3, m_Service.Requests.Count);

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            m_Queue.Enqueue(Save(level: 5));

            Assert.AreEqual(4, m_Service.Requests.Count, "sent at once");
            StringAssert.Contains("\"level\":5,\"map\"", m_Service.Requests[3].Body);
            Assert.IsFalse(m_Queue.IsPending(7));
        }

        [Test]
        public void Retry_NowSkipsThePause()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save(leaveAfter: true));
            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);

            m_Queue.RetryNow(7);
            m_Queue.RetryNow(99);

            Assert.AreEqual(new List<string> { StatePath, StatePath, FakeAccountService.LeavePath }, m_Service.Paths());
            Assert.IsFalse(m_Queue.IsPending(7));
        }

        [Test]
        public void Retry_ExceptionOfTheTransportCountsAsNoAnswer()
        {
            m_Service.ThrowOnSend = new InvalidOperationException("boom");
            m_Queue.Enqueue(Save());
            Assert.IsTrue(m_Queue.IsPending(7));
            Assert.AreEqual(1, m_Log.Errors.Count);

            m_Service.ThrowOnSend = null;
            Advance(5d);

            Assert.IsFalse(m_Queue.IsPending(7));
            Assert.AreEqual(2, m_Service.Requests.Count);
        }

        [Test]
        public void Leave_NoticeIsRepeatedAndThenGivenUpWithAWarning()
        {
            m_Service.LeaveAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save(leaveAfter: true));
            Assert.AreEqual(new List<string> { StatePath, FakeAccountService.LeavePath }, m_Service.Paths());

            for (int retry = 1; retry <= CharacterSaveQueue.MaxRetries; retry++)
            {
                Assert.IsTrue(m_Queue.IsPending(7));
                Advance(CharacterSaveQueue.RetryPauseSeconds(retry));
            }

            Assert.AreEqual(1, m_Service.Count(FakeAccountService.StateSuffix), "the stored state is not sent again");
            Assert.AreEqual(1 + CharacterSaveQueue.MaxRetries, m_Service.Count(FakeAccountService.LeavePath));
            Assert.IsFalse(m_Queue.IsPending(7));
            Assert.AreEqual(CharacterSaveQueue.MaxRetries + 1, m_Log.Warnings.Count);
            Assert.IsEmpty(m_Log.Errors);
        }

        [Test]
        public void Leave_CharactersStayInThePresenceListUntilTheirLeaveIsThrough()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save(leaveAfter: true, characterId: 7, name: "Alva", level: 4));
            m_Queue.Enqueue(Save(leaveAfter: false, characterId: 8, name: "Bjorn"));
            m_Queue.Enqueue(Save(stateJson: null, leaveAfter: true, characterId: 9, name: null));
            List<PresencePlayer> leaving = new();

            m_Queue.CopyLeaving(leaving);

            Assert.AreEqual(1, leaving.Count, "autosaves and nameless leave notices are not listed");
            Assert.AreEqual(7, leaving[0].CharacterId);
            Assert.AreEqual("Alva", leaving[0].Name);
            Assert.AreEqual(4, leaving[0].Level);
            Assert.AreEqual("greenfields", leaving[0].Map);

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            m_Queue.RetryNow(7);
            leaving.Clear();
            m_Queue.CopyLeaving(leaving);
            Assert.IsEmpty(leaving);
        }

        [Test]
        public void Leave_NamelessNoticeIsNotListedWhileItWaits()
        {
            m_Service.LeaveAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(new CharacterSave { CharacterId = 9, LeaveAfter = true });
            List<PresencePlayer> leaving = new();

            m_Queue.CopyLeaving(leaving);

            Assert.IsTrue(m_Queue.IsPending(9));
            Assert.IsEmpty(leaving, "an empty name would make the service refuse the whole report");
        }

        [Test]
        public void Log_NeverHoldsTheStateOrTheServerKey()
        {
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Queue.Enqueue(Save());
            for (int retry = 1; retry <= CharacterSaveQueue.MaxRetries; retry++)
            {
                Advance(CharacterSaveQueue.RetryPauseSeconds(retry));
            }

            List<string> all = new(m_Log.Warnings);
            all.AddRange(m_Log.Errors);
            Assert.IsNotEmpty(all);
            foreach (string message in all)
            {
                StringAssert.DoesNotContain("experience", message);
                StringAssert.DoesNotContain(AccountSamples.ServerKeyValue, message);
            }
        }
    }
}
