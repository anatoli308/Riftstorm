using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Game.Input;
using Riftstorm.Game.Social;
using Riftstorm.Game.UI.Console.Commands;
using Riftstorm.Game.UI.Social;
using Riftstorm.Gameplay.Access;
using Riftstorm.Gameplay.Pvp;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Who is online: the roster the server builds, its rate limit and wire size, the texts of the
    /// social window and of <c>/who</c>, the window tree without a panel, the key and the count of
    /// all servers.
    /// </summary>
    public sealed class SocialTests
    {
        private const ulong Self = 7UL;
        private const int TransportPayloadLimit = 6144;
        private const string StatusJson = "{\"online\":7,\"servers\":[{\"name\":\"Riftstorm\",\"players\":7}],\"version\":\"1.0\"}";

        private static RosterPlayer Player(ulong clientId, string name, int level = 1, int mapId = 1,
            PvpMode mode = PvpMode.None, GmLevel access = GmLevel.Player)
        {
            return new RosterPlayer { ClientId = clientId, Name = name, Level = level, MapId = mapId, Mode = mode, Access = access };
        }

        private static List<RosterPlayer> SamplePlayers() => new()
        {
            Player(3UL, "zora", level: 12, mapId: 5, mode: PvpMode.Hardcore),
            Player(Self, "Milo", level: 4, mapId: 1),
            Player(9UL, "Alva", level: 30, mapId: 2, mode: PvpMode.Pvp, access: GmLevel.GameMaster),
            Player(1UL, "bert", level: 2, mapId: 0),
        };

        private static string MapName(int mapId) => mapId switch
        {
            1 => "fanadin",
            2 => "wolf_cave_1",
            5 => "stormrock_ruins",
            _ => null,
        };

        private static List<string> Names(RosterMessage roster)
        {
            List<string> names = new();
            foreach (RosterEntry entry in roster.Entries)
            {
                names.Add(entry.Name.ToString());
            }
            return names;
        }

        // ---- roster built by the server ----

        [Test]
        public void Roster_ListsTheRequesterFirstThenTheOthersByNameIgnoringCase()
        {
            RosterMessage roster = OnlineRoster.Build(SamplePlayers(), Self);

            Assert.AreEqual(4, roster.Total);
            CollectionAssert.AreEqual(new[] { "Milo", "Alva", "bert", "zora" }, Names(roster));
            Assert.IsTrue(roster.Entries[0].IsSelf);
            Assert.IsFalse(roster.Entries[1].IsSelf);
        }

        [Test]
        public void Roster_EntryCarriesLevelMapModeAndOnlyTheGmFlag()
        {
            RosterMessage roster = OnlineRoster.Build(SamplePlayers(), Self);
            RosterEntry alva = roster.Entries[1];
            RosterEntry zora = roster.Entries[3];

            Assert.AreEqual(30, alva.Level);
            Assert.AreEqual(2, alva.MapId);
            Assert.AreEqual(PvpMode.Pvp, alva.Mode);
            Assert.IsTrue(alva.IsGm);
            Assert.AreEqual(PvpMode.Hardcore, zora.Mode);
            Assert.IsFalse(zora.IsGm);
            Assert.AreEqual(PvpMode.None, roster.Entries[0].Mode);
        }

        [TestCase(GmLevel.Player, false)]
        [TestCase(GmLevel.Moderator, true)]
        [TestCase(GmLevel.GameMaster, true)]
        [TestCase(GmLevel.Administrator, true)]
        public void Roster_EveryAccessLevelAboveAPlayerIsMarkedTheSame(GmLevel access, bool expected)
        {
            RosterMessage roster = OnlineRoster.Build(new List<RosterPlayer> { Player(2UL, "Gm", access: access) }, Self);

            Assert.AreEqual(expected, roster.Entries[0].IsGm);
            Assert.AreEqual(expected ? 0x04 : 0x00, roster.Entries[0].Flags, "the level itself is not on the wire");
        }

        [Test]
        public void Roster_CapsTheEntriesAndStillCountsEverybody()
        {
            RosterMessage roster = OnlineRoster.Build(SamplePlayers(), Self, maxEntries: 2);

            Assert.AreEqual(4, roster.Total);
            CollectionAssert.AreEqual(new[] { "Milo", "Alva" }, Names(roster));
        }

        [Test]
        public void Roster_NeverListsMoreThanTheWireLimit()
        {
            List<RosterPlayer> players = new();
            for (int index = 0; index < 512; index++)
            {
                players.Add(Player((ulong)(100 + index), "Player" + index.ToString("000")));
            }

            RosterMessage roster = OnlineRoster.Build(players, 100UL, maxEntries: 1000);

            Assert.AreEqual(512, roster.Total);
            Assert.AreEqual(OnlineRoster.MaxEntriesPerAnswer, roster.Count);
            Assert.AreEqual("Player000", roster.Entries[0].Name.ToString());
        }

        [Test]
        public void Roster_WithoutPlayersIsEmptyAndWithoutTheRequesterStillSorted()
        {
            RosterMessage empty = OnlineRoster.Build(new List<RosterPlayer>(), Self);
            RosterMessage foreign = OnlineRoster.Build(SamplePlayers(), 999UL);

            Assert.AreEqual(0, empty.Total);
            Assert.AreEqual(0, empty.Count);
            Assert.IsNotNull(empty.Entries);
            CollectionAssert.AreEqual(new[] { "Alva", "bert", "Milo", "zora" }, Names(foreign));
        }

        [Test]
        public void Entry_ClampsValuesThatDoNotFitTheWire()
        {
            RosterEntry entry = RosterEntry.Create(null, level: 70000, mapId: -3, PvpMode.Hardcore, isGm: true, isSelf: true);

            Assert.AreEqual(string.Empty, entry.Name.ToString());
            Assert.AreEqual(ushort.MaxValue, entry.Level);
            Assert.AreEqual(0, entry.MapId);
            Assert.AreEqual(PvpMode.Hardcore, entry.Mode);
            Assert.IsTrue(entry.IsGm && entry.IsSelf);
        }

        [Test]
        public void Message_SurvivesTheWireAndAFullAnswerFitsOneTransportPayload()
        {
            string longestName = new string('\u00c4', 14) + "x";
            List<RosterPlayer> players = new();
            for (int index = 0; index < OnlineRoster.MaxEntriesPerAnswer + 5; index++)
            {
                players.Add(Player((ulong)index, longestName, level: 60, mapId: 40, mode: PvpMode.Hardcore, access: GmLevel.Administrator));
            }
            RosterMessage sent = OnlineRoster.Build(players, 0UL);

            using FastBufferWriter writer = new(256, Allocator.Temp, 4 * TransportPayloadLimit);
            writer.WriteNetworkSerializable(sent);
            int bytes = writer.Length;
            using FastBufferReader reader = new(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out RosterMessage read);

            Assert.Less(bytes, TransportPayloadLimit - 256, "room for the RPC header");
            Assert.AreEqual(sent.Total, read.Total);
            Assert.AreEqual(OnlineRoster.MaxEntriesPerAnswer, read.Count);
            Assert.AreEqual(longestName, read.Entries[0].Name.ToString());
            Assert.IsTrue(read.Entries[0].IsSelf);
            Assert.AreEqual(60, read.Entries[127].Level);
            Assert.AreEqual(40, read.Entries[127].MapId);
            Assert.AreEqual(PvpMode.Hardcore, read.Entries[127].Mode);
        }

        // ---- rate limit ----

        [Test]
        public void Gate_AnswersAClientAtMostOncePerInterval()
        {
            RosterRequestGate gate = new();
            double start = 100.0;

            Assert.IsTrue(gate.TryPass(start), "the first request is answered");
            Assert.IsFalse(gate.TryPass(start + 0.2));
            Assert.IsFalse(gate.TryPass(start + RosterRequestGate.MinIntervalSeconds - 0.01));
            Assert.IsTrue(gate.TryPass(start + RosterRequestGate.MinIntervalSeconds));
            Assert.IsFalse(gate.TryPass(start + RosterRequestGate.MinIntervalSeconds + 0.5), "a refused request does not shift the interval, an answered one starts it");
            Assert.IsTrue(gate.TryPass(start + 2.0 * RosterRequestGate.MinIntervalSeconds));
        }

        [Test]
        public void Gate_EveryClientHasItsOwnInterval()
        {
            RosterRequestGate first = new();
            RosterRequestGate second = new();

            Assert.IsTrue(first.TryPass(5.0));
            Assert.IsTrue(second.TryPass(5.1));
        }

        // ---- texts ----

        [TestCase(0, 0, "Players online: 0")]
        [TestCase(1, 1, "Players online: 1")]
        [TestCase(37, 37, "Players online: 37")]
        [TestCase(128, 512, "Players online: 512 (showing 128 of 512)")]
        public void Text_CountLineNamesTheTotalAndTheListedPart(int shown, int total, string expected)
        {
            Assert.AreEqual(expected, SocialHudText.CountLine(shown, total));
        }

        [Test]
        public void Text_GlobalLineCountsAllServers()
        {
            Assert.AreEqual("All servers: 1234", SocialHudText.GlobalLine(1234));
        }

        [Test]
        public void Text_RowMarksGmSelfAndThePvpMode()
        {
            RosterEntry plain = RosterEntry.Create("Bert", 2, 1, PvpMode.None, isGm: false, isSelf: false);
            RosterEntry gmSelf = RosterEntry.Create("Alva", 30, 5, PvpMode.Pvp, isGm: true, isSelf: true);
            RosterEntry hardcore = RosterEntry.Create("Zora", 12, 99, PvpMode.Hardcore, isGm: false, isSelf: false);

            Assert.AreEqual("Bert", SocialHudText.RowName(plain));
            Assert.AreEqual("Alva [GM] (you)", SocialHudText.RowName(gmSelf));
            Assert.AreEqual(string.Empty, SocialHudText.ModeMarker(plain));
            Assert.AreEqual("[PvP]", SocialHudText.ModeMarker(gmSelf));
            Assert.AreEqual("[Hardcore]", SocialHudText.ModeMarker(hardcore));
            Assert.AreEqual("Level 30", SocialHudText.RowLevel(gmSelf));
            Assert.AreEqual("Stormrock Ruins", SocialHudText.RowMap(gmSelf, MapName));
            Assert.AreEqual(SocialHudText.UnknownMap, SocialHudText.RowMap(hardcore, MapName), "a map the list does not know");
            Assert.AreEqual(SocialHudText.UnknownMap, SocialHudText.RowMap(gmSelf, null));
        }

        [TestCase("fanadin", "Fanadin")]
        [TestCase("stormrock_ruins", "Stormrock Ruins")]
        [TestCase("wolf_cave_1", "Wolf Cave 1")]
        [TestCase(" gmisland ", "Gmisland")]
        [TestCase("", "Unknown")]
        [TestCase(null, "Unknown")]
        public void Text_MapLabelTurnsADataNameIntoWords(string mapName, string expected)
        {
            Assert.AreEqual(expected, SocialHudText.MapLabel(mapName));
        }

        // ---- /who ----

        [Test]
        public void Who_PrintsTheCountAndOneLinePerPlayer()
        {
            RosterMessage roster = OnlineRoster.Build(SamplePlayers(), Self);

            string text = SocialHudText.Who(roster, MapName, maxNames: 20);

            Assert.AreEqual(
                "Players online: 4"
                + "\n  Milo (you)  -  Level 4  -  Fanadin"
                + "\n  Alva [GM]  -  Level 30  -  Wolf Cave 1 [PvP]"
                + "\n  bert  -  Level 2  -  Unknown"
                + "\n  zora  -  Level 12  -  Stormrock Ruins [Hardcore]",
                text);
        }

        [Test]
        public void Who_NamesOnlyTheFirstPlayersAndCountsTheRest()
        {
            RosterMessage listed = OnlineRoster.Build(SamplePlayers(), Self);
            RosterMessage cut = OnlineRoster.Build(SamplePlayers(), Self, maxEntries: 1);

            StringAssert.EndsWith("\n  Alva [GM]  -  Level 30  -  Wolf Cave 1 [PvP]\n  ... and 2 more", SocialHudText.Who(listed, MapName, maxNames: 2));
            Assert.AreEqual("Players online: 4\n  Milo (you)  -  Level 4  -  Fanadin\n  ... and 3 more", SocialHudText.Who(cut, MapName, maxNames: 20));
            Assert.AreEqual("Players online: 0", SocialHudText.Who(default, MapName, maxNames: 20));
        }

        [Test]
        public void Who_IsARegisteredCommandForEveryPlayer()
        {
            ConsoleCommandRegistry registry = new();
            BuiltInConsoleCommands.RegisterAll(registry);

            Assert.IsTrue(registry.TryGet("who", out IConsoleCommand command));
            Assert.IsInstanceOf<WhoCommand>(command);
            Assert.AreEqual(GmLevel.Player, command.MinimumLevel);
            Assert.AreEqual("/who", command.Usage);
            StringAssert.Contains("/who  -  ", CommandHelpText.List(registry.Commands, GmLevel.Player));
            Assert.AreEqual(20, WhoCommand.MaxNames);
        }

        // ---- key ----

        [Test]
        public void Action_ToggleSocialIsAnInterfaceActionOnO()
        {
            GameAction action = GameActions.ToggleSocial;

            Assert.AreEqual("ui.toggleSocial", action.Id);
            Assert.AreEqual("Social", action.DisplayName);
            Assert.AreEqual(InputCategory.Interface, action.Category);
            Assert.AreEqual(new InputChord(Key.O), action.DefaultPrimary);
            Assert.IsTrue(action.DefaultSecondary.IsNone);
            Assert.IsTrue(GameActions.TryFind("ui.toggleSocial", out GameAction found) && found == action);
            CollectionAssert.Contains(GameActions.All, action, "it appears in the key bindings list");
        }

        [Test]
        public void Action_NoOtherDefaultBindingUsesO()
        {
            InputChord chord = new(Key.O);
            foreach (GameAction action in GameActions.All)
            {
                if (action == GameActions.ToggleSocial)
                {
                    continue;
                }
                Assert.AreNotEqual(chord, action.DefaultPrimary, action.Id);
                Assert.AreNotEqual(chord, action.DefaultSecondary, action.Id);
            }
        }

        // ---- window tree without a panel ----

        [Test]
        public void Window_StartsInTheLoadingState()
        {
            VisualElement root = new();
            SocialWindowView view = new(root, new SocialWindowConfig());

            Assert.AreEqual(0, view.RowCount);
            Assert.AreEqual(SocialHudText.Loading, root.Q<Label>(SocialWindowView.StateName).text);
            Assert.AreEqual(DisplayStyle.Flex, root.Q<Label>(SocialWindowView.StateName).style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q<Label>(SocialWindowView.GlobalName).style.display.value);
            Assert.IsNotNull(root.Q<ScrollView>(SocialWindowView.ListName));
        }

        [Test]
        public void Window_ShowsOneRowPerPlayerWithNameLevelAndMap()
        {
            VisualElement root = new();
            SocialWindowView view = new(root, new SocialWindowConfig(), skullOf: null, mapNameOf: MapName);

            view.Show(OnlineRoster.Build(SamplePlayers(), Self));

            List<VisualElement> rows = VisibleRows(root);
            Assert.AreEqual(4, view.RowCount);
            Assert.AreEqual(4, rows.Count);
            Assert.AreEqual("Players online: 4", root.Q<Label>(SocialWindowView.CountName).text);
            Assert.AreEqual(DisplayStyle.None, root.Q<Label>(SocialWindowView.StateName).style.display.value);
            Assert.AreEqual("Milo (you)", rows[0].Q<Label>(SocialWindowView.RowNameLabel).text);
            Assert.AreEqual("Level 4", rows[0].Q<Label>(SocialWindowView.RowLevelLabel).text);
            Assert.AreEqual("Fanadin", rows[0].Q<Label>(SocialWindowView.RowMapLabel).text);
            Assert.AreEqual("Alva [GM] [PvP]", rows[1].Q<Label>(SocialWindowView.RowNameLabel).text, "without a skull texture the mode is text");
            Assert.AreEqual("zora [Hardcore]", rows[3].Q<Label>(SocialWindowView.RowNameLabel).text);
        }

        [Test]
        public void Window_ASkullReplacesTheTextMarker()
        {
            VisualElement root = new();
            Texture2D skull = new(2, 2);
            try
            {
                SocialWindowView view = new(root, new SocialWindowConfig(), mode => mode == PvpMode.None ? null : skull, MapName);

                view.Show(OnlineRoster.Build(SamplePlayers(), Self));

                List<VisualElement> rows = VisibleRows(root);
                Assert.AreEqual("Alva [GM]", rows[1].Q<Label>(SocialWindowView.RowNameLabel).text);
                Assert.AreEqual("zora", rows[3].Q<Label>(SocialWindowView.RowNameLabel).text);
            }
            finally
            {
                Object.DestroyImmediate(skull);
            }
        }

        [Test]
        public void Window_ASmallerRosterHidesTheSurplusRowsAndAnEmptyOneSaysSo()
        {
            VisualElement root = new();
            SocialWindowView view = new(root, new SocialWindowConfig());
            view.Show(OnlineRoster.Build(SamplePlayers(), Self));

            view.Show(OnlineRoster.Build(new List<RosterPlayer> { Player(Self, "Milo") }, Self));
            Assert.AreEqual(1, view.RowCount);
            Assert.AreEqual(1, VisibleRows(root).Count);
            Assert.AreEqual(4, root.Query<VisualElement>(SocialWindowView.RowName).ToList().Count, "rows are reused, not rebuilt");

            view.Show(OnlineRoster.Build(new List<RosterPlayer>(), Self));
            Assert.AreEqual(0, VisibleRows(root).Count);
            Assert.AreEqual(SocialHudText.Empty, root.Q<Label>(SocialWindowView.StateName).text);
            Assert.AreEqual(DisplayStyle.Flex, root.Q<Label>(SocialWindowView.StateName).style.display.value);

            view.ShowLoading();
            Assert.AreEqual(SocialHudText.Loading, root.Q<Label>(SocialWindowView.StateName).text);
        }

        [Test]
        public void Window_TheSelectionFollowsThePlayerThroughARefresh()
        {
            VisualElement root = new();
            SocialWindowConfig config = new();
            SocialWindowView view = new(root, config);
            view.Show(OnlineRoster.Build(SamplePlayers(), Self));

            view.Select(3);
            Assert.AreEqual("zora", view.SelectedName);
            Assert.AreEqual(config.SelectedRow, VisibleRows(root)[3].style.backgroundColor.value);

            List<RosterPlayer> fewer = SamplePlayers();
            fewer.RemoveAt(2);
            view.Show(OnlineRoster.Build(fewer, Self));

            List<VisualElement> rows = VisibleRows(root);
            Assert.AreEqual("zora", view.SelectedName);
            Assert.AreEqual(config.SelectedRow, rows[2].style.backgroundColor.value, "zora moved up one row");
            Assert.AreEqual(Color.clear, rows[1].style.backgroundColor.value);

            view.Select(-1);
            Assert.IsNull(view.SelectedName);
            Assert.AreEqual(Color.clear, rows[2].style.backgroundColor.value);
        }

        [Test]
        public void Window_TheGlobalCountAppearsAndGoesAway()
        {
            VisualElement root = new();
            SocialWindowView view = new(root, new SocialWindowConfig());
            Label global = root.Q<Label>(SocialWindowView.GlobalName);

            view.SetGlobalCount(42);
            Assert.AreEqual("All servers: 42", global.text);
            Assert.AreEqual(DisplayStyle.Flex, global.style.display.value);

            view.ClearGlobalCount();
            Assert.AreEqual(DisplayStyle.None, global.style.display.value);
        }

        [Test]
        public void ShippedSocialWindowConfig_EqualsTheDefaults()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "interface", SocialWindowConfigLoader.FileName);
            SocialWindowConfig shipped = JsonUtility.FromJson<SocialWindowConfig>(File.ReadAllText(path));

            Assert.AreEqual(JsonUtility.ToJson(new SocialWindowConfig()), JsonUtility.ToJson(shipped));
        }

        // ---- count of all servers ----

        [Test]
        public void GlobalPopulation_HasACountOnlyAfterTheServiceAnswered()
        {
            FakeAccountService service = new() { OtherAnswer = new AccountHttpResponse(200, StatusJson) };
            GlobalPopulation population = Population(service);
            int changes = 0;
            population.Changed += () => changes++;

            Assert.IsFalse(population.HasCount);
            population.Refresh();

            Assert.IsTrue(population.HasCount);
            Assert.AreEqual(7, population.Online);
            Assert.AreEqual(1, changes);
            Assert.AreEqual("/api/status", service.Paths()[0]);
            Assert.IsNull(service.Requests[0].BearerToken, "the status needs no login");

            population.Refresh();
            Assert.AreEqual(1, changes, "the same count is not reported again");
        }

        [Test]
        public void GlobalPopulation_AnUnreachableOrBrokenServiceRemovesTheCount()
        {
            FakeAccountService service = new() { OtherAnswer = new AccountHttpResponse(200, StatusJson) };
            GlobalPopulation population = Population(service);
            population.Refresh();

            service.OtherAnswer = AccountHttpResponse.NoAnswer;
            population.Refresh();
            Assert.IsFalse(population.HasCount);

            service.OtherAnswer = new AccountHttpResponse(200, StatusJson);
            population.Refresh();
            Assert.IsTrue(population.HasCount);

            service.OtherAnswer = new AccountHttpResponse(200, "{\"online\":\"many\"}");
            population.Refresh();
            Assert.IsFalse(population.HasCount);
        }

        [Test]
        public void GlobalPopulation_AnAnswerAfterClearIsIgnored()
        {
            FakeAccountService service = new() { HoldWhen = _ => true };
            GlobalPopulation population = Population(service);

            population.Refresh();
            population.Clear();
            service.ReleaseHeld(new AccountHttpResponse(200, StatusJson));

            Assert.IsFalse(population.HasCount);
        }

        private static GlobalPopulation Population(FakeAccountService service)
        {
            AccountServiceClient client = new(AccountSamples.BaseUrl, 5, service);
            return new GlobalPopulation(client.StatusAsync);
        }

        private static List<VisualElement> VisibleRows(VisualElement root)
        {
            List<VisualElement> rows = root.Query<VisualElement>(SocialWindowView.RowName).ToList();
            rows.RemoveAll(row => row.style.display.value == DisplayStyle.None);
            return rows;
        }
    }
}
