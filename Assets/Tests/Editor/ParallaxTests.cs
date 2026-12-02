using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Parallax;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Parallax layers: FLARE's offset rule in Riftstorm units, sorting, set lookup by map and the shipped data.</summary>
    public sealed class ParallaxTests
    {
        private const float Tolerance = 1e-4f;
        private const float HdScale = 1f / 3f;
        private const int HyperspaceMapId = 20;
        private const int FanadinMapId = 1;

        /// <summary>World units of one repetition of a 1024 pixel image at the HD scale.</summary>
        private static readonly Vector2 s_Tile = ParallaxRules.TileSize(1024, 1024, HdScale);

        private static string MapFolder => Path.Combine(Application.streamingAssetsPath, MapNames.SubFolder);

        private static ParallaxConfig Parse(string json) => ParallaxConfigLoader.Parse(json);

        private static ParallaxConfig ReadShipped()
        {
            return Parse(File.ReadAllText(Path.Combine(MapFolder, ParallaxConfigLoader.FileName)));
        }

        private static void AssertVector(float x, float y, Vector2 actual)
        {
            Assert.AreEqual(x, actual.x, Tolerance, "x");
            Assert.AreEqual(y, actual.y, Tolerance, "y");
        }

        [TestCase(1024, 1f / 3f, 5.3333f)]
        [TestCase(512, 1f / 3f, 2.6667f)]
        [TestCase(1024, 1f, 16f)]
        public void TileSize_IsTheImageAt64PixelsPerUnitTimesTheScale(int pixels, float scale, float expectedUnits)
        {
            AssertVector(expectedUnits, expectedUnits, ParallaxRules.TileSize(pixels, pixels, scale));
        }

        // FLARE: cells per frame at 60 fps; a cell step along map x is (+0.5, -0.25) world units, along map y (-0.5, -0.25).
        [TestCase(0.7f, 0.5f, 6f, -18f, TestName = "DriftVelocity_Rain_FallsDownAndRight")]
        [TestCase(0.05f, 0.075f, -0.75f, -1.875f, TestName = "DriftVelocity_Snow_FallsDownAndLeft")]
        [TestCase(-0.0025f, -0.005f, 0.075f, 0.1125f, TestName = "DriftVelocity_Fog_CreepsUpAndRight")]
        [TestCase(0.02f, -0.01f, 0.9f, -0.15f, TestName = "DriftVelocity_Nebula_DriftsRight")]
        public void DriftVelocity_TranslatesCellsPerFrameToWorldUnitsPerSecond(float cellsX, float cellsY, float worldX, float worldY)
        {
            AssertVector(worldX, worldY, ParallaxRules.DriftVelocity(new Vector2(cellsX, cellsY)));
        }

        [Test]
        public void AdvanceDrift_AddsVelocityTimesTime()
        {
            Vector2 drift = ParallaxRules.AdvanceDrift(new Vector2(1f, 2f), new Vector2(2f, -1f), 0.5f, s_Tile);

            AssertVector(2f, 1.5f, drift);
        }

        [Test]
        public void AdvanceDrift_WrapsAtTheTileSizeInBothDirections()
        {
            Vector2 drift = ParallaxRules.AdvanceDrift(Vector2.zero, new Vector2(6f, -18f), 1f, s_Tile);

            AssertVector(6f - s_Tile.x, 4f * s_Tile.y - 18f, drift);
        }

        [Test]
        public void AdvanceDrift_OverALongTimeStaysInsideOneTile()
        {
            Vector2 drift = Vector2.zero;
            for (int frame = 0; frame < 6000; frame++)
            {
                drift = ParallaxRules.AdvanceDrift(drift, new Vector2(6f, -18f), 1f / 60f, s_Tile);
                Assert.That(drift.x, Is.InRange(0f, s_Tile.x));
                Assert.That(drift.y, Is.InRange(0f, s_Tile.y));
            }
        }

        [Test]
        public void ImageCentre_CameraOnTheMapCentre_IsTheDrift()
        {
            Vector2 centre = ParallaxRules.ImageCentre(new Vector2(40f, 10f), new Vector2(40f, 10f), 0.25f, new Vector2(0.5f, -1f));

            AssertVector(0.5f, -1f, centre);
        }

        [TestCase(0f, -2f, TestName = "ImageCentre_SpeedZero_IsGluedToTheMap")]
        [TestCase(0.25f, -2.5f, TestName = "ImageCentre_SpeedQuarter_PassesAQuarterFasterThanTheMap")]
        [TestCase(-1f, 0f, TestName = "ImageCentre_SpeedMinusOne_IsGluedToTheScreen")]
        public void ImageCentre_CameraMovesRight_ImageMovesLeftBySpeed(float speed, float expectedX)
        {
            Vector2 mapCentre = new(40f, 10f);

            Vector2 centre = ParallaxRules.ImageCentre(mapCentre, mapCentre + new Vector2(2f, 0f), speed, Vector2.zero);

            AssertVector(expectedX, 0f, centre);
        }

        [Test]
        public void UvScale_IsTheNumberOfRepetitionsAcrossTheView()
        {
            AssertVector(3f, 1.6875f, ParallaxRules.UvScale(new Vector2(16f, 9f), s_Tile));
        }

        [Test]
        public void UvOffset_ImageCentredOnAViewOfOneTile_StartsAtTheImageCorner()
        {
            AssertVector(0f, 0f, ParallaxRules.UvOffset(s_Tile, s_Tile, Vector2.zero));
        }

        [Test]
        public void UvOffset_ImageCentreMovesRightAndUp_ViewCornerShowsAnEarlierPartOfTheImage()
        {
            Vector2 offset = ParallaxRules.UvOffset(s_Tile, s_Tile, new Vector2(s_Tile.x * 0.25f, s_Tile.y * 0.1f));

            AssertVector(0.75f, 0.9f, offset);
        }

        [Test]
        public void UvOffset_ImageCentreMovesByWholeTiles_IsUnchanged()
        {
            Vector2 view = new(16f, 9f);
            Vector2 centre = new(1.3f, -0.4f);

            Vector2 near = ParallaxRules.UvOffset(view, s_Tile, centre);
            Vector2 far = ParallaxRules.UvOffset(view, s_Tile, centre + new Vector2(7f * s_Tile.x, -12f * s_Tile.y));

            AssertVector(near.x, near.y, far);
        }

        [Test]
        public void UvOffset_IsAlwaysInsideTheImage()
        {
            for (int step = -50; step <= 50; step++)
            {
                Vector2 offset = ParallaxRules.UvOffset(new Vector2(16f, 9f), s_Tile, new Vector2(step * 1.7f, step * -2.3f));

                Assert.That(offset.x, Is.InRange(0f, 1f));
                Assert.That(offset.y, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void SortingOrder_BehindLiesBelowTheGroundTilemap()
        {
            Assert.Less(ParallaxRules.SortingOrder(ParallaxDepth.Behind, 7), -1000);
        }

        [Test]
        public void SortingOrder_GroundLiesBetweenCellLayerTwoAndRestingLoot()
        {
            Assert.That(ParallaxRules.SortingOrder(ParallaxDepth.Ground, 0), Is.InRange(-799, -601));
        }

        [Test]
        public void SortingOrder_OverlayLiesAboveUnitsAndSpellEffects()
        {
            Assert.Greater(ParallaxRules.SortingOrder(ParallaxDepth.Overlay, 0), 1000);
        }

        [Test]
        public void SortingOrder_LaterLayersOfADepthLieAboveEarlierOnes()
        {
            Assert.Less(ParallaxRules.SortingOrder(ParallaxDepth.Behind, 0), ParallaxRules.SortingOrder(ParallaxDepth.Behind, 1));
        }

        [Test]
        public void Layer_WithoutOptionalKeys_IsAnOpaqueWhiteOverlayWithoutDrift()
        {
            ParallaxLayer layer = Parse("{\"sets\":{\"a\":{\"layers\":[{\"image\":\"x\"}]}}}").sets["a"].layers[0];

            Assert.AreEqual(ParallaxDepth.Overlay, layer.depth);
            Assert.AreEqual(Color.white, layer.Color);
            Assert.AreEqual(Vector2.zero, layer.FixedSpeed);
        }

        [Test]
        public void Layer_OpacityAndTint_GiveTheColour()
        {
            ParallaxLayer layer = new() { opacity = 0.5f, tint = "#FF0000" };

            Assert.AreEqual(new Color(1f, 0f, 0f, 0.5f), layer.Color);
        }

        [Test]
        public void FindSetForMap_AssignedMap_ReturnsItsSet()
        {
            ParallaxConfig config = Parse("{\"sets\":{\"rain\":{\"layers\":[]}},\"maps\":{\"town\":\"rain\"}}");

            Assert.AreSame(config.sets["rain"], config.FindSetForMap("town"));
        }

        [TestCase("cave", TestName = "FindSetForMap_MapListedAsUnassigned_ReturnsNull")]
        [TestCase("nowhere", TestName = "FindSetForMap_UnknownMap_ReturnsNull")]
        [TestCase("broken", TestName = "FindSetForMap_MapWithUnknownSet_ReturnsNull")]
        [TestCase(null, TestName = "FindSetForMap_NoMapName_ReturnsNull")]
        public void FindSetForMap_WithoutUsableAssignment_ReturnsNull(string mapName)
        {
            ParallaxConfig config = Parse(
                "{\"sets\":{\"rain\":{\"layers\":[]}},\"maps\":{\"town\":\"rain\",\"cave\":null,\"broken\":\"hail\"}}");

            Assert.IsNull(config.FindSetForMap(mapName));
        }

        [Test]
        public void ShippedConfig_HasTheFourFlareSetsWithTheirLayers()
        {
            ParallaxConfig config = ReadShipped();

            CollectionAssert.AreEquivalent(new[] { "fog", "rain", "snow", "space" }, config.sets.Keys);
            Assert.AreEqual(1, config.sets["fog"].layers.Count);
            Assert.AreEqual(1, config.sets["rain"].layers.Count);
            Assert.AreEqual(1, config.sets["snow"].layers.Count);
            Assert.AreEqual(2, config.sets["space"].layers.Count);
            Assert.AreEqual(ParallaxDepth.Behind, config.sets["space"].layers[0].depth);
            Assert.AreEqual(ParallaxDepth.Overlay, config.sets["rain"].layers[0].depth);
            AssertVector(0.7f, 0.5f, config.sets["rain"].layers[0].FixedSpeed);
            Assert.Greater(config.fadeSeconds, 0f);
        }

        [Test]
        public void ShippedConfig_EveryLayerImageExists()
        {
            foreach (KeyValuePair<string, ParallaxSet> set in ReadShipped().sets)
            {
                Assert.Greater(set.Value.scale, 0f, set.Key);
                foreach (ParallaxLayer layer in set.Value.layers)
                {
                    string path = Path.Combine(Application.dataPath, "Art", layer.image + ".png");
                    Assert.IsTrue(File.Exists(path), $"Set '{set.Key}': image '{layer.image}' is missing ({path}).");
                }
            }
        }

        [Test]
        public void ShippedConfig_ListsExactlyTheMapsOfTheMapList()
        {
            MapNames.ResetCacheForTesting();
            List<string> names = new();
            foreach (MapNames.Entry map in MapNames.All)
            {
                names.Add(map.name);
            }

            Assert.IsNotEmpty(names);
            CollectionAssert.AreEquivalent(names, ReadShipped().maps.Keys);
        }

        [Test]
        public void ShippedConfig_EveryAssignedSetExists()
        {
            ParallaxConfig config = ReadShipped();
            foreach (KeyValuePair<string, string> assignment in config.maps)
            {
                if (assignment.Value != null)
                {
                    Assert.IsTrue(config.sets.ContainsKey(assignment.Value), $"Map '{assignment.Key}' names the unknown set '{assignment.Value}'.");
                }
            }
        }

        [Test]
        public void Loader_FindsTheSetOfAMapById()
        {
            ParallaxConfigLoader.ResetCacheForTesting();
            MapNames.ResetCacheForTesting();

            Assert.AreEqual("hyperspace", MapNames.Find(HyperspaceMapId));
            Assert.AreSame(ParallaxConfigLoader.Load().sets["space"], ParallaxConfigLoader.FindSetForMap(HyperspaceMapId));
            Assert.IsNull(ParallaxConfigLoader.FindSetForMap(FanadinMapId));
            Assert.IsNull(ParallaxConfigLoader.FindSetForMap(-1));
        }
    }
}
