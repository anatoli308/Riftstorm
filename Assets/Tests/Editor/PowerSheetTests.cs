using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Sprites;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Checks the FLARE power sheets: shipped data, kit syntax, direction and frame sequence rules.</summary>
    public sealed class PowerSheetTests
    {
        private const int ShippedSheetCount = 42;
        private const string SettingsPrefix = "_";

        private static string SheetFolder => Path.Combine(Application.streamingAssetsPath, PowerSheetDefinition.Folder);

        private static PowerSheetDefinition LoadShipped(string name)
        {
            string json = File.ReadAllText(Path.Combine(SheetFolder, name + ".json"));
            return PowerSheetDefinition.FromJson(name, json);
        }

        private static string[] ShippedSheetNames()
        {
            string[] files = Directory.GetFiles(SheetFolder, "*.json");
            System.Collections.Generic.List<string> names = new(files.Length);
            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (!name.StartsWith(SettingsPrefix, System.StringComparison.Ordinal)) { names.Add(name); }
            }
            return names.ToArray();
        }

        [Test]
        public void AllShippedSheetsParseAndTheirImageExists()
        {
            string[] names = ShippedSheetNames();

            Assert.That(names.Length, Is.EqualTo(ShippedSheetCount));
            foreach (string name in names)
            {
                PowerSheetDefinition sheet = LoadShipped(name);

                Assert.That(sheet, Is.Not.Null, name);
                Assert.That(sheet.FramesCount, Is.GreaterThan(0), name);
                Assert.That(sheet.DurationMs, Is.GreaterThan(0), name);
                Assert.That(sheet.DirectionCount, Is.GreaterThan(0), name);
                Assert.That(sheet.CellAt(0, 0), Is.Not.Null, name);
                Assert.That(sheet.CellAt(0, 0).IsPlaceholder, Is.False, name);
                Assert.That(File.Exists(Path.Combine(Application.dataPath, "Art", sheet.TextureKey + ".png")), Is.True, name);
            }
        }

        [Test]
        public void NoTextDefinitionIsLeftNextToTheSheets()
        {
            Assert.That(Directory.GetFiles(SheetFolder, "*.txt"), Is.Empty);
        }

        [TestCase("fireball", 4, 8, PowerSheetPlayMode.Looped, 266)]
        [TestCase("quake", 4, 3, PowerSheetPlayMode.PlayOnce, 400)]
        [TestCase("spikes", 4, 4, PowerSheetPlayMode.BackForth, 266)]
        [TestCase("freeze", 4, 3, PowerSheetPlayMode.PlayOnce, 400)]
        [TestCase("freeze_2", 4, 3, PowerSheetPlayMode.PlayOnce, 400)]
        [TestCase("status_freeze", 3, 1, PowerSheetPlayMode.Looped, 900)]
        [TestCase("shield", 4, 1, PowerSheetPlayMode.Looped, 400)]
        [TestCase("spark_orange", 4, 2, PowerSheetPlayMode.PlayOnce, 400)]
        [TestCase("arrows", 3, 8, PowerSheetPlayMode.Looped, 200)]
        [TestCase("thunderstrike", 6, 1, PowerSheetPlayMode.PlayOnce, 200)]
        public void ShippedSheetHasItsFramesDirectionsAndType(
            string name, int frames, int directions, PowerSheetPlayMode mode, int durationMs)
        {
            PowerSheetDefinition sheet = LoadShipped(name);

            Assert.That(sheet.FramesCount, Is.EqualTo(frames));
            Assert.That(sheet.DirectionCount, Is.EqualTo(directions));
            Assert.That(sheet.IsDirectional, Is.EqualTo(directions == 8));
            Assert.That(sheet.PlayMode, Is.EqualTo(mode));
            Assert.That(sheet.DurationMs, Is.EqualTo(durationMs));
        }

        [TestCase("status_freeze", "powers/freeze")]
        [TestCase("freeze_2", "powers/freeze")]
        [TestCase("bear_trap_trigger", "powers/bear_trap")]
        [TestCase("runes_blue", "powers/runes")]
        [TestCase("spark_red_loop", "powers/spark_red")]
        [TestCase("fireball", "powers/fireball")]
        public void SheetsMayShareOneImage(string name, string textureKey)
        {
            Assert.That(LoadShipped(name).TextureKey, Is.EqualTo(textureKey));
        }

        [Test]
        public void ActiveFramesAreKept()
        {
            Assert.That(LoadShipped("spikes").ActiveFrames, Is.EqualTo(new[] { 1 }));
            Assert.That(LoadShipped("thunderstrike").ActiveFrames, Is.EqualTo(new[] { 2 }));
            Assert.That(LoadShipped("fireball").ActiveFrames, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(LoadShipped("shield").ActiveFrames, Is.Empty);
        }

        [Test]
        public void ShippedSheetsAreAlsoValidFlareAtlasJson()
        {
            foreach (string name in ShippedSheetNames())
            {
                FlareAtlasDef atlas = FlareAtlasDef.FromJson(File.ReadAllText(Path.Combine(SheetFolder, name + ".json")));

                Assert.That(atlas.Animations.ContainsKey("power"), Is.True, name);
                Assert.That(atlas.Animations["power"].FramesCount, Is.EqualTo(LoadShipped(name).FramesCount), name);
            }
        }

        [Test]
        public void SheetWithoutImageOrAnimationIsRejected()
        {
            Assert.That(PowerSheetDefinition.FromJson("x", "{\"animations\":{\"power\":{\"frames\":[[{\"w\":2,\"h\":2}]]}}}"), Is.Null);
            Assert.That(PowerSheetDefinition.FromJson("x", "{\"image\":\"x.png\",\"animations\":{}}"), Is.Null);
        }

        [TestCase("power:fireball", true, "fireball")]
        [TestCase("POWER:quake", true, "quake")]
        [TestCase("power: shield ", true, "shield")]
        [TestCase("fire_002", false, "")]
        [TestCase("arrow_$d", false, "")]
        [TestCase("", false, "")]
        [TestCase(null, false, "")]
        public void KitFieldNamesAPowerSheetByItsPrefix(string kitValue, bool isSheet, string sheetName)
        {
            string name = SpellAnimationNames.Normalize(kitValue);

            Assert.That(SpellAnimationNames.IsPowerSheet(name), Is.EqualTo(isSheet));
            Assert.That(SpellAnimationNames.PowerSheetName(name), Is.EqualTo(sheetName));
        }

        [TestCase(-1f, 0f, 0)]
        [TestCase(-1f, 1f, 1)]
        [TestCase(0f, 1f, 2)]
        [TestCase(1f, 1f, 3)]
        [TestCase(1f, 0f, 4)]
        [TestCase(1f, -1f, 5)]
        [TestCase(0f, -1f, 6)]
        [TestCase(-1f, -1f, 7)]
        public void DirectionIndexFollowsTheCharacterAtlasOrder(float x, float y, int expected)
        {
            Vector2 direction = new(x, y);

            Assert.That(PowerSheetRules.DirectionIndex(direction), Is.EqualTo(expected));
            Assert.That(PowerSheetRules.DirectionIndex(direction), Is.EqualTo(FlareDirection.FromVector(direction)));
        }

        [Test]
        public void SheetWithoutEightDirectionsAlwaysShowsDirectionZero()
        {
            Vector2 east = Vector2.right;

            Assert.That(PowerSheetRules.DirectionFor(LoadShipped("fireball"), east), Is.EqualTo(4));
            Assert.That(PowerSheetRules.DirectionFor(LoadShipped("quake"), east), Is.EqualTo(0));
            Assert.That(PowerSheetRules.DirectionFor(LoadShipped("shield"), east), Is.EqualTo(0));
            Assert.That(PowerSheetRules.DirectionIndex(Vector2.zero), Is.EqualTo(PowerSheetRules.DefaultDirection));
        }

        [TestCase(PowerSheetPlayMode.Looped, 4, new[] { 0, 1, 2, 3 })]
        [TestCase(PowerSheetPlayMode.PlayOnce, 4, new[] { 0, 1, 2, 3 })]
        [TestCase(PowerSheetPlayMode.BackForth, 4, new[] { 0, 1, 2, 3, 2, 1, 0 })]
        [TestCase(PowerSheetPlayMode.BackForth, 2, new[] { 0, 1, 0 })]
        [TestCase(PowerSheetPlayMode.BackForth, 1, new[] { 0 })]
        [TestCase(PowerSheetPlayMode.Looped, 1, new[] { 0 })]
        public void OnePassShowsTheFramesOfItsPlayMode(PowerSheetPlayMode mode, int frames, int[] expected)
        {
            int steps = PowerSheetRules.PassSteps(mode, frames);
            int[] sequence = new int[steps];
            for (int step = 0; step < steps; step++)
            {
                sequence[step] = PowerSheetRules.FrameAt(mode, frames, step);
            }

            Assert.That(sequence, Is.EqualTo(expected));
        }

        [TestCase(PowerSheetPlayMode.Looped, true, true)]
        [TestCase(PowerSheetPlayMode.Looped, false, false)]
        [TestCase(PowerSheetPlayMode.PlayOnce, true, false)]
        [TestCase(PowerSheetPlayMode.BackForth, true, false)]
        public void OnlyALoopedSheetInALoopingPhaseRepeats(PowerSheetPlayMode mode, bool phaseLoops, bool expected)
        {
            Assert.That(PowerSheetRules.Repeats(mode, phaseLoops), Is.EqualTo(expected));
        }

        [Test]
        public void SpritePivotIsTheHotspotOfTheCell()
        {
            PowerSheetCell cell = LoadShipped("fireball").CellAt(0, 0);

            Rect rect = PowerSheetSprites.CellRect(cell, textureHeight: 787);
            Vector2 pivot = PowerSheetSprites.CellPivot(cell);

            Assert.That(rect, Is.EqualTo(new Rect(0f, 3f, 144f, 75f)));
            Assert.That(pivot.x, Is.EqualTo(96f / 144f).Within(1e-5f));
            Assert.That(pivot.y, Is.EqualTo(1f - 135f / 75f).Within(1e-5f));
        }

        [Test]
        public void ScaleComesFromTheSettingsFileAndFallsBackToOneThird()
        {
            string shipped = File.ReadAllText(Path.Combine(SheetFolder, PowerSheetCatalog.SettingsFileName));

            Assert.That(PowerSheetCatalog.ScaleFromSettings(shipped), Is.EqualTo(PowerSheetCatalog.DefaultScale).Within(1e-3f));
            Assert.That(PowerSheetCatalog.ScaleFromSettings("{\"scale\":0.5}"), Is.EqualTo(0.5f));
            Assert.That(PowerSheetCatalog.ScaleFromSettings("{}"), Is.EqualTo(PowerSheetCatalog.DefaultScale));
            Assert.That(PowerSheetCatalog.ScaleFromSettings(null), Is.EqualTo(PowerSheetCatalog.DefaultScale));
            Assert.That(new PowerSheetCatalog(null, 0f).Scale, Is.EqualTo(PowerSheetCatalog.DefaultScale));
        }

        [Test]
        public void CatalogFindsSheetsByNameAndAnimationCatalogCarriesThem()
        {
            PowerSheetCatalog sheets = new(new[] { LoadShipped("fireball"), LoadShipped("quake") }, 0.5f);
            SpellAnimationCatalog animations = new(null, sheets);

            Assert.That(animations.PowerSheets.TryGet("fireball", out PowerSheetDefinition fireball), Is.True);
            Assert.That(fireball.Name, Is.EqualTo("fireball"));
            Assert.That(animations.PowerSheets.TryGet("shield", out _), Is.False);
            Assert.That(animations.PowerSheets.Scale, Is.EqualTo(0.5f));
            Assert.That(new SpellAnimationCatalog(null).PowerSheets.Count, Is.EqualTo(0));
        }
    }
}
