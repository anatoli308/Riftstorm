using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Player;
using Riftstorm.Game.UI.Console;
using Riftstorm.Game.UI.Console.States;
using Riftstorm.Game.World;
using UnityEngine;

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
        public void RegionContainsOnlyCellsInsideTheMapBounds()
        {
            GameObject grid = new("Map", typeof(Grid));
            try
            {
                grid.transform.position = new Vector3(40f, -7f, 0f);
                WorldMap map = grid.AddComponent<WorldMap>();
                UnityEditor.SerializedObject serialized = new(map);
                serialized.FindProperty("m_Size").intValue = 4;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(map.Contains(map.CellToWorld(0.5f, 0.5f)), Is.True);
                Assert.That(map.Contains(map.CellToWorld(3.5f, 3.5f)), Is.True);
                Assert.That(map.Contains(map.CellToWorld(4.5f, 0.5f)), Is.False);
                Assert.That(map.Contains(map.CellToWorld(0.5f, -0.5f)), Is.False);
                Assert.That(Vector2.Distance(map.WorldToCell(map.CellToWorld(2.25f, 1.75f)), new Vector2(2.25f, 1.75f)), Is.LessThan(1e-4f));
            }
            finally
            {
                Object.DestroyImmediate(grid);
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
