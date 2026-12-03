using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;
using UnityEditor;
using UnityEngine.TestTools;

namespace Riftstorm.Tests
{
    /// <summary>
    /// The account flow of the login screens over the real transport against a running account
    /// service. Not part of the normal run: start the service in development mode first
    /// (<c>authserver-riftstorm</c>, <c>RIFTSTORM_AUTH_DEV=1</c>, port 8010), then run this test by name.
    /// </summary>
    public sealed class AccountFlowLiveTests
    {
        private const double TimeoutSeconds = 90d;
        private const string Password = "live-test-password";

        [UnityTest]
        [Explicit("Needs the account service in development mode on http://127.0.0.1:8010.")]
        public IEnumerator Live_FlowRunsAgainstTheAccountService()
        {
            CharacterOptions optionsBefore = CharacterOptions.Current;
            CharacterOptions.Current = new CharacterOptions(new[] { 2, 1 });
            Task task = RunFlowAsync();
            double deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            while (!task.IsCompleted && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            CharacterOptions.Current = optionsBefore;
            Assert.IsTrue(task.IsCompleted, "the flow did not finish in time");
            if (task.IsFaulted)
            {
                ExceptionDispatchInfo.Capture(task.Exception.InnerException).Throw();
            }
        }

        private static async Task RunFlowAsync()
        {
            AccountServiceClient players = AccountServiceClient.ForPlayers(AccountSettings.Default);
            Dictionary<string, string> stored = new();
            List<string> entered = new();
            AccountMemory memory = new(key => stored.TryGetValue(key, out string value) ? value : string.Empty, (key, value) => stored[key] = value);
            AccountFlow flow = new(players, memory, () => EditorApplication.timeSinceStartup,
                (address, port, token, characterId) => entered.Add(address + ":" + port + ":" + token + ":" + characterId), true, "live");
            AccountFlowState state = flow.State;
            long stamp = DateTime.UtcNow.Ticks;
            string username = "flow_" + Letters(stamp, 10);
            string characterName = "Flow" + Letters(stamp, 10);

            await flow.RefreshStatusAsync();
            StringAssert.EndsWith("online", state.ServiceStatus, "the account service does not answer at " + AccountSettings.Default.AuthUrl);

            // Account creation logs in and leads to the creation of the first character.
            flow.ShowRegister();
            await flow.RegisterAsync(username, Password, Password);
            Assert.IsTrue(state.Session.IsLoggedIn, state.Notice.Text + " / " + state.Errors.Username);
            Assert.AreEqual(AccountScreen.CreateCharacter, state.Screen);
            Assert.AreEqual(AccountFlowTexts.FirstCharacterHint, state.Notice.Text);
            Assert.AreEqual(username, stored[AccountMemory.UsernameKey]);
            string firstToken = state.Session.Token;

            await flow.Characters.CreateAsync(characterName.ToLowerInvariant(), 0, 1);
            Assert.AreEqual(AccountScreen.Characters, state.Screen, state.Notice.Text + " / " + state.Errors.CharacterName);
            Assert.AreEqual(1, state.Roster.Characters.Count);
            Assert.AreEqual(AccountInputRules.NormalizeCharacterName(characterName), state.Roster.Selected.Name, "stored capitalised");
            Assert.Greater(state.Roster.MaxCharacters, 0);
            long characterId = state.Roster.SelectedId;

            flow.Characters.ShowCreate();
            await flow.Characters.CreateAsync(characterName, 0, 0);
            Assert.AreEqual("This character name is already taken.", state.Errors.CharacterName);
            flow.Characters.ShowList();

            // Entering hands token and id to the connection; a refusal returns to the list, a reload refreshes it.
            flow.EnterWorld("127.0.0.1", "7777");
            Assert.AreEqual("127.0.0.1:7777:" + firstToken + ":" + characterId, entered[0]);
            flow.ConnectionChanged(ConnectStatus.AccountRejected, "That character is already online.");
            await flow.ResumeAsync();
            Assert.AreEqual(AccountScreen.Characters, state.Screen);
            Assert.AreEqual("That character is already online.", state.Notice.Text);
            Assert.AreEqual(characterId, state.Roster.SelectedId);
            Assert.AreEqual("Level 1", CharacterListText.Details(state.Roster.Selected));

            flow.Characters.AskDelete();
            await flow.Characters.DeleteSelectedAsync(characterName);
            Assert.AreEqual(AccountScreen.CreateCharacter, state.Screen, state.Notice.Text);
            Assert.IsEmpty(state.Roster.Characters);

            await flow.LogoutAsync();
            Assert.AreEqual(AccountScreen.Login, state.Screen);
            Assert.IsFalse(state.Session.IsLoggedIn);
            Assert.IsTrue((await players.ListCharactersAsync(firstToken)).IsRefusedWith(AccountErrorCodes.InvalidToken), "logout ended the token at the service");

            // Login: wrong password, right password, then a token the service no longer accepts.
            await flow.LoginAsync(username, "wrong-password");
            Assert.AreEqual("Wrong account name or password.", state.Notice.Text);
            await flow.LoginAsync(username, Password);
            Assert.IsTrue(state.Session.IsLoggedIn, state.Notice.Text);
            Assert.AreEqual(AccountScreen.CreateCharacter, state.Screen);
            Assert.IsTrue((await players.LogoutAsync(state.Session.Token)).IsOk);
            await flow.Characters.CreateAsync(characterName, 0, 0);
            Assert.AreEqual(AccountScreen.Login, state.Screen);
            Assert.AreEqual("Login expired. Please log in again.", state.Notice.Text);
            Assert.IsFalse(state.Session.IsLoggedIn);

            flow.ShowRegister();
            await flow.RegisterAsync(username, Password, Password);
            Assert.AreEqual("This account name is already taken.", state.Errors.Username);
            Assert.IsFalse(state.Busy);
        }

        /// <summary>Letters a..z from a number, so the names pass the service rules.</summary>
        private static string Letters(long value, int count)
        {
            StringBuilder text = new(count);
            ulong rest = (ulong)value;
            for (int index = 0; index < count; index++)
            {
                text.Append((char)('a' + (int)(rest % 26UL)));
                rest /= 26UL;
            }
            return text.ToString();
        }
    }
}
