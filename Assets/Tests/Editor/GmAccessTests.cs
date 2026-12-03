using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Game.UI.Console;
using Riftstorm.Game.UI.Console.Commands;
using Riftstorm.Game.UI.Console.States;
using Riftstorm.Gameplay.Access;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Access levels for console commands (rule table, the server's name list) and the help text
    /// generated from the command registry.
    /// </summary>
    public sealed class GmAccessTests
    {
        private static readonly string[] s_GameMasterCommands = { "level", "xp", "learn", "points", "give", "weapon", "offhand" };
        private static readonly string[] s_PlayerCommands = { "help", "1", "2", "inventory", "equip", "unequip", "who" };

        private ConsoleActiveState m_Console;

        [SetUp]
        public void SetUp()
        {
            ConsoleLog.Clear();
            m_Console = new ConsoleActiveState();
            BuiltInConsoleCommands.RegisterAll(m_Console.Registry);
        }

        [TearDown]
        public void TearDown()
        {
            ConsoleLog.Clear();
        }

        // ---- rule: command -> minimum level ----

        [Test]
        public void CommandsThatChangeACharacter_NeedAGameMaster()
        {
            foreach (string command in s_GameMasterCommands)
            {
                Assert.That(CommandAccessRules.MinimumLevel(command), Is.EqualTo(GmLevel.GameMaster), command);
                Assert.That(CommandAccessRules.IsAllowed(command, GmLevel.Player), Is.False, command);
                Assert.That(CommandAccessRules.IsAllowed(command, GmLevel.Moderator), Is.False, command);
                Assert.That(CommandAccessRules.IsAllowed(command, GmLevel.GameMaster), Is.True, command);
                Assert.That(CommandAccessRules.IsAllowed(command, GmLevel.Administrator), Is.True, command);
            }
            Assert.That(CommandAccessRules.MinimumLevel("GIVE"), Is.EqualTo(GmLevel.GameMaster), "letter case is ignored");
        }

        [Test]
        public void CommandsThatOnlyDoWhatTheUiAllows_NeedNoLevel()
        {
            foreach (string command in s_PlayerCommands)
            {
                Assert.That(CommandAccessRules.IsAllowed(command, GmLevel.Player), Is.True, command);
            }
        }

        [Test]
        public void EveryRegisteredCommand_DeclaresTheLevelOfTheRuleTable()
        {
            List<string> names = new();
            foreach (IConsoleCommand command in m_Console.Registry.Commands)
            {
                names.Add(command.Name);
                Assert.That(command.MinimumLevel, Is.EqualTo(CommandAccessRules.MinimumLevel(command.Name)), command.Name);
            }
            Assert.That(names, Is.SupersetOf(s_GameMasterCommands));
            Assert.That(names, Is.SupersetOf(s_PlayerCommands));
        }

        [Test]
        public void EveryProgressionCommandOfTheServer_MapsToAGameMasterCommand()
        {
            foreach (ProgressionGmCommand command in System.Enum.GetValues(typeof(ProgressionGmCommand)))
            {
                string name = ProgressionGmCommands.ConsoleName(command);
                Assert.That(name, Is.Not.Null, command.ToString());
                Assert.That(CommandAccessRules.MinimumLevel(name), Is.EqualTo(GmLevel.GameMaster), command.ToString());
            }
            Assert.That(ProgressionGmCommands.ConsoleName((ProgressionGmCommand)200), Is.Null, "an unknown value runs nothing");
        }

        // ---- gm.json ----

        [Test]
        public void AccessList_FindsACharacterByNameIgnoringCase()
        {
            List<string> warnings = new();
            GmAccessList list = GmAccessList.FromJson(
                "{ \"_comment\": \"x\", \"default_level\": 0, \"characters\": { \"Tolik\": 3, \"\u00c4lva\": 2, \"Mod\": 1, \"_note\": 9 } }",
                warnings.Add);

            Assert.That(warnings, Is.Empty);
            Assert.That(list.CharacterCount, Is.EqualTo(3));
            Assert.That(list.LevelOf("tolik"), Is.EqualTo(GmLevel.Administrator));
            Assert.That(list.LevelOf(" TOLIK "), Is.EqualTo(GmLevel.Administrator));
            Assert.That(list.LevelOf("\u00e4lva"), Is.EqualTo(GmLevel.GameMaster));
            Assert.That(list.LevelOf("Mod"), Is.EqualTo(GmLevel.Moderator));
            Assert.That(list.LevelOf("Tolik2"), Is.EqualTo(GmLevel.Player));
            Assert.That(list.LevelOf(null), Is.EqualTo(GmLevel.Player));
        }

        [Test]
        public void AccessList_DefaultLevelAppliesToUnlistedCharacters()
        {
            GmAccessList list = GmAccessList.FromJson("{ \"default_level\": 1, \"characters\": { \"Guest\": 0 } }", Assert.Fail);

            Assert.That(list.DefaultLevel, Is.EqualTo(GmLevel.Moderator));
            Assert.That(list.LevelOf("Anyone"), Is.EqualTo(GmLevel.Moderator));
            Assert.That(list.LevelOf("guest"), Is.EqualTo(GmLevel.Player));
            Assert.That(GmAccessList.FromJson("{ }", Assert.Fail).DefaultLevel, Is.EqualTo(GmLevel.Player), "a missing default is 0");
        }

        [Test]
        public void AccessList_WithoutFile_IsOpenInDevelopmentAndClosedInRelease()
        {
            Assert.That(GmAccessList.WithoutFile(isDevelopmentEnvironment: true).LevelOf("Anyone"), Is.EqualTo(GmLevel.Administrator));
            Assert.That(GmAccessList.WithoutFile(isDevelopmentEnvironment: false).LevelOf("Anyone"), Is.EqualTo(GmLevel.Player));
        }

        [TestCase("not json")]
        [TestCase("[3]")]
        [TestCase("")]
        public void AccessList_BrokenFileGivesNobodyALevel(string json)
        {
            List<string> warnings = new();

            GmAccessList list = GmAccessList.FromJson(json, warnings.Add);

            Assert.That(list, Is.SameAs(GmAccessList.Closed));
            Assert.That(list.LevelOf("Tolik"), Is.EqualTo(GmLevel.Player));
            Assert.That(warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void AccessList_InvalidLevelsAreSkippedAndReported()
        {
            List<string> warnings = new();

            GmAccessList list = GmAccessList.FromJson(
                "{ \"default_level\": 7, \"characters\": { \"High\": 4, \"Text\": \"3\", \"Negative\": -1, \"Fine\": 2 } }", warnings.Add);

            Assert.That(list.DefaultLevel, Is.EqualTo(GmLevel.Player));
            Assert.That(list.CharacterCount, Is.EqualTo(1));
            Assert.That(list.LevelOf("High"), Is.EqualTo(GmLevel.Player));
            Assert.That(list.LevelOf("Fine"), Is.EqualTo(GmLevel.GameMaster));
            Assert.That(warnings.Count, Is.EqualTo(4));
        }

        // ---- /help and refusal in the console ----

        [Test]
        public void EveryRegisteredCommand_HasUsageAndDescription()
        {
            foreach (IConsoleCommand command in m_Console.Registry.Commands)
            {
                Assert.That(command.Usage, Does.StartWith("/" + command.Name), command.Name);
                Assert.That(command.Description, Is.Not.Empty, command.Name);
                Assert.That(command.Description, Does.Not.Contain("\n"), command.Name);
            }
        }

        [Test]
        public void Help_ForAPlayer_ListsOnlyWhatAPlayerMayUse()
        {
            string help = CommandHelpText.List(m_Console.Registry.Commands, GmLevel.Player);

            foreach (string command in s_PlayerCommands)
            {
                Assert.That(help, Does.Contain("\n  /" + command), command);
            }
            foreach (string command in s_GameMasterCommands)
            {
                Assert.That(help, Does.Not.Contain("/" + command + " "), command);
            }
            Assert.That(help, Does.Contain("/help [command]  -  List the commands you may use, or explain one command."));
        }

        [Test]
        public void Help_ForAGameMaster_ListsEveryCommandUpToItsLevel()
        {
            string help = CommandHelpText.List(m_Console.Registry.Commands, GmLevel.GameMaster);

            foreach (IConsoleCommand command in m_Console.Registry.Commands)
            {
                string line = "\n  " + command.Usage + "  -  " + command.Description;
                Assert.That(help.Contains(line), Is.EqualTo(command.MinimumLevel <= GmLevel.GameMaster), command.Name);
            }
        }

        [Test]
        public void Help_ForAnAdministrator_ListsEveryCommand()
        {
            string help = CommandHelpText.List(m_Console.Registry.Commands, GmLevel.Administrator);

            foreach (IConsoleCommand command in m_Console.Registry.Commands)
            {
                Assert.That(help, Does.Contain("\n  " + command.Usage + "  -  " + command.Description), command.Name);
            }
        }

        [Test]
        public void Help_ListsACommandRegisteredLater()
        {
            m_Console.Registry.Register(new ChatChannelCommand(Riftstorm.Game.Player.ChatChannel.Region, "Test", (_, _) => { }));
            int count = m_Console.Registry.Commands.Count;
            m_Console.Registry.Register(new ProbeCommand());

            Assert.That(m_Console.Registry.Commands.Count, Is.EqualTo(count + 1), "replacing /2 added nothing");
            Assert.That(CommandHelpText.List(m_Console.Registry.Commands, GmLevel.Player), Does.Contain("/probe <x>  -  Probe."));
        }

        [Test]
        public void Help_ExplainsOneCommand_AndHidesWhatThePlayerMayNotUse()
        {
            ConsoleCommandRegistry registry = m_Console.Registry;

            Assert.That(CommandHelpText.Explain(registry, "/equip", GmLevel.Player), Does.StartWith("/equip <inventory slot>\n  "));
            string give = CommandHelpText.Explain(registry, "GIVE", GmLevel.GameMaster);
            Assert.That(give, Does.StartWith("/give <entry|model> [count]\n  "));
            Assert.That(give, Does.EndWith("Needs access level 2 (Game Master)."));
            Assert.That(CommandHelpText.Explain(registry, "give", GmLevel.Player), Is.EqualTo(CommandAccessRules.RefusedMessage));
            Assert.That(CommandHelpText.Explain(registry, "nothing", GmLevel.Administrator), Is.EqualTo("Unknown command: /nothing"));
        }

        [Test]
        public void Console_WritesHelpToTheLog()
        {
            m_Console.HandleCommand("/help");
            m_Console.HandleCommand("/help inventory");

            List<ConsoleLine> lines = new(ConsoleLog.Snapshot());
            Assert.That(lines.Count, Is.EqualTo(2));
            Assert.That(lines[0].Text, Does.StartWith("Commands"));
            Assert.That(lines[0].Text, Does.Contain("/inventory"));
            Assert.That(lines[0].Text, Does.Not.Contain("/give"));
            Assert.That(lines[1].Text, Does.StartWith("/inventory\n"));
        }

        [TestCase("/level 10")]
        [TestCase("/give 6701")]
        [TestCase("/weapon shortsword")]
        [TestCase("/OFFHAND none")]
        public void Console_RefusesAGameMasterCommandWithoutTheLevel(string input)
        {
            m_Console.HandleCommand(input);

            List<ConsoleLine> lines = new(ConsoleLog.Snapshot());
            Assert.That(lines.Count, Is.EqualTo(1));
            Assert.That(lines[0].Text, Is.EqualTo("You do not have permission to use that command."));
        }

        private sealed class ProbeCommand : IConsoleCommand
        {
            public string Name => "probe";

            public string Usage => "/probe <x>";

            public string Description => "Probe.";

            public GmLevel MinimumLevel => GmLevel.Player;

            public void Execute(string[] args)
            {
            }
        }
    }
}
