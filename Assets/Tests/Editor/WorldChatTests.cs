using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Player;
using Riftstorm.Game.UI.Console;
using Riftstorm.Game.UI.Console.States;
using Riftstorm.Game.World;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.Tests
{
    /// <summary>Focused checks for world-chat submission and payload limits.</summary>
    public sealed class WorldChatTests
    {
        [SetUp]
        public void SetUp()
        {
            ConsoleLog.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            ConsoleLog.Clear();
        }

        [Test]
        public void PlainChatIsNotEchoedBeforeServerAcceptance()
        {
            ConsoleLog.SubmitCommand("hello");
            Assert.That(ConsoleLog.Count, Is.Zero);
        }

        [Test]
        public void SlashCommandStillReceivesLocalEcho()
        {
            ConsoleLog.SubmitCommand(" /unknown");
            Assert.That(ConsoleLog.Count, Is.EqualTo(1));
        }

        [TestCase("/1")]
        [TestCase("/2 hello")]
        public void ChannelCommandsAreNotEchoedBeforeServerAcceptance(string text)
        {
            ConsoleLog.SubmitCommand(text);
            Assert.That(ConsoleLog.Count, Is.Zero);
        }

        [Test]
        public void ChannelSwitchAndUnknownSlashCommandRemainDistinct()
        {
            ConsoleActiveState state = new();
            state.HandleCommand("/2");
            state.HandleCommand("/10");
            List<ConsoleLine> lines = new(ConsoleLog.Snapshot());
            Assert.That(lines[0].Text, Does.Contain("2. Falkenfurt"));
            Assert.That(lines[1].Text, Is.EqualTo("Unknown command: /10"));
        }

        [Test]
        public void RegionContainsOnlyCellsWithGround()
        {
            GameObject grid = new("Grid", typeof(Grid));
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                GameObject world = new("World", typeof(Tilemap), typeof(TilemapRenderer));
                world.transform.SetParent(grid.transform, false);
                Tilemap ground = world.GetComponent<Tilemap>();
                ground.SetTile(Vector3Int.zero, tile);
                GameObject spawn = new("Player Spawns");
                spawn.transform.SetParent(grid.transform, false);
                IsometricMapSpawn map = spawn.AddComponent<IsometricMapSpawn>();
                Assert.That(map.ContainsPosition(ground.GetCellCenterWorld(Vector3Int.zero)), Is.True);
                Assert.That(map.ContainsPosition(ground.GetCellCenterWorld(Vector3Int.right)), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(grid);
                Object.DestroyImmediate(tile);
            }
        }

        [TestCase("hello", true)]
        [TestCase(" ", false)]
        [TestCase("hello\nworld", false)]
        public void ValidatesMessageText(string text, bool expected)
        {
            Assert.That(IsValid(text), Is.EqualTo(expected));
        }

        [Test]
        public void EnforcesCharacterAndUtf8ByteLimits()
        {
            Assert.That(IsValid(new string('a', 200)), Is.True);
            Assert.That(IsValid(new string('a', 201)), Is.False);
            Assert.That(IsValid(new string('\u4f60', 170)), Is.False);
        }

        private static bool IsValid(string message)
        {
            MethodInfo method = typeof(PlayerIdentity).GetMethod(
                "IsValidChatMessage", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (bool)method.Invoke(null, new object[] { message });
        }
    }
}
