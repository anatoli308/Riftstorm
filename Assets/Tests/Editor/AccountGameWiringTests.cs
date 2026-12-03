using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Persistence;
using Riftstorm.Game.UI.Console.Commands;
using Riftstorm.Gameplay.Access;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the pure parts of the game-side account wiring: the access level of an account
    /// character, what a captured snapshot tells the account service and the <c>/saveall</c> command.
    /// </summary>
    public sealed class AccountGameWiringTests
    {
        private const string GmJson = "{\"default_level\":0,\"characters\":{\"Alva\":2,\"Mod\":1}}";

        private static string MapName(int mapId) => mapId == 2 ? "greenfields" : null;

        [TestCase("Alva", GmLevel.Player, GmLevel.GameMaster, Description = "listed name, plain account")]
        [TestCase("Alva", GmLevel.Administrator, GmLevel.Administrator, Description = "the account is higher")]
        [TestCase("Alva", GmLevel.Moderator, GmLevel.GameMaster, Description = "the list is higher")]
        [TestCase("Bjorn", GmLevel.Moderator, GmLevel.Moderator, Description = "only the account has a level")]
        [TestCase("Bjorn", GmLevel.Player, GmLevel.Player)]
        public void AccessLevel_OfAnAccountCharacterIsTheHigherOfListAndAccount(string name, GmLevel accountLevel, GmLevel expected)
        {
            GmAccessList list = GmAccessList.FromJson(GmJson, null);

            Assert.AreEqual(expected, list.LevelOf(name, accountLevel));
        }

        [Test]
        public void AccessLevel_OfAGuestIsUnchanged()
        {
            GmAccessList list = GmAccessList.FromJson(GmJson, null);

            Assert.AreEqual(list.LevelOf("Alva"), list.LevelOf("Alva", GmLevel.Player));
            Assert.AreEqual(list.LevelOf("Nobody"), list.LevelOf("Nobody", GmLevel.Player));
            Assert.AreEqual(GmLevel.Administrator,
                GmAccessList.WithoutFile(isDevelopmentEnvironment: true).LevelOf("Nobody", GmLevel.Player));
        }

        [Test]
        public void AccessLevel_WithoutAccountConnectionIsThatOfAPlayer()
        {
            Assert.AreEqual(GmLevel.Player, ServerAccountHost.AccessLevelOf(11));
        }

        [Test]
        public void Capture_TellsTheServiceStateLevelAndMapName()
        {
            CharacterSnapshot snapshot = new() { Level = 12, Gold = 99, Position = new SnapshotPosition { Map = 2, X = 4.5f, Y = 7f } };

            CharacterStateCapture capture = ServerAccountHost.ToCapture(snapshot, MapName);

            Assert.AreEqual(CharacterSnapshotCodec.ToJson(snapshot), capture.StateJson);
            Assert.AreEqual(12, capture.Level);
            Assert.AreEqual("greenfields", capture.MapName);
            Assert.IsTrue(CharacterSnapshotCodec.TryFromJson(capture.StateJson, out CharacterSnapshot loaded, out string error), error);
            Assert.AreEqual(99, loaded.Gold);
        }

        [Test]
        public void Capture_WithoutPositionOrWithAnUnknownMapHasAnEmptyMapName()
        {
            CharacterSnapshot nowhere = new() { Level = 3 };
            CharacterSnapshot unknownMap = new() { Level = 3, Position = new SnapshotPosition { Map = 99 } };

            Assert.AreEqual(string.Empty, ServerAccountHost.ToCapture(nowhere, MapName).MapName);
            Assert.AreEqual(string.Empty, ServerAccountHost.ToCapture(unknownMap, MapName).MapName);
        }

        [Test]
        public void SaveAll_NeedsAnAdministrator()
        {
            Assert.AreEqual(GmLevel.Administrator, CommandAccessRules.MinimumLevel(CommandAccessRules.SaveAll));
            Assert.IsFalse(CommandAccessRules.IsAllowed("saveall", GmLevel.GameMaster));
            Assert.IsTrue(CommandAccessRules.IsAllowed("SaveAll", GmLevel.Administrator));
        }

        [Test]
        public void SaveAll_CommandIsRegisteredWithTheLevelOfTheRuleTable()
        {
            ConsoleCommandRegistry registry = new();
            BuiltInConsoleCommands.RegisterAll(registry);

            Assert.IsTrue(registry.TryGet("saveall", out IConsoleCommand command));
            Assert.AreEqual(GmLevel.Administrator, command.MinimumLevel);
            Assert.AreEqual("/saveall", command.Usage);
            StringAssert.DoesNotContain("/saveall", CommandHelpText.List(registry.Commands, GmLevel.GameMaster));
            StringAssert.Contains("/saveall", CommandHelpText.List(registry.Commands, GmLevel.Administrator));
        }

        [Test]
        public void SaveAll_WithoutAccountConnectionSaysSo()
        {
            Assert.AreEqual(ServerAccountHost.NoAccountConnection, ServerAccountHost.ServerSaveAll());
            StringAssert.Contains("no account connection", SaveAllCommand.ResultText(ServerAccountHost.NoAccountConnection));
        }

        [TestCase(0, "/saveall: saving 0 account characters.")]
        [TestCase(1, "/saveall: saving 1 account character.")]
        [TestCase(12, "/saveall: saving 12 account characters.")]
        public void SaveAll_AnswerNamesTheNumberOfCharacters(int count, string expected)
        {
            Assert.AreEqual(expected, SaveAllCommand.ResultText(count));
        }
    }
}
