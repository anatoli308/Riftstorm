using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Checks the pure rules of the spell visual kits: offsets, animation names and blend modes.</summary>
    public sealed class SpellVisualTests
    {
        private const float UnitHeightPx = 100f;
        private const float SpriteHeightPx = 48f;

        [TestCase("-height", -100f)]
        [TestCase("-height/2", -50f)]
        [TestCase("-height/4", -25f)]
        [TestCase("-height/8", -12.5f)]
        [TestCase("-height+16", -84f)]
        [TestCase("-height/2+16", -34f)]
        [TestCase("-height-name-16", -132f)]
        [TestCase("-(height/2)", -50f)]
        [TestCase("-heightp", -48f)]
        [TestCase("17", 17f)]
        [TestCase("-5", -5f)]
        [TestCase(" - height / 2 + 16 ", -34f)]
        [TestCase("2*(height-name)", 168f)]
        public void OffsetExpressionEvaluatesToScreenPixels(string expression, float expectedPixels)
        {
            bool valid = SpellOffsetExpression.TryEvaluate(expression, UnitHeightPx, SpriteHeightPx, out float pixels);

            Assert.That(valid, Is.True);
            Assert.That(pixels, Is.EqualTo(expectedPixels).Within(1e-4f));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void MissingOffsetExpressionIsZero(string expression)
        {
            bool valid = SpellOffsetExpression.TryEvaluate(expression, UnitHeightPx, SpriteHeightPx, out float pixels);

            Assert.That(valid, Is.True);
            Assert.That(pixels, Is.EqualTo(0f));
        }

        [TestCase("-height/")]
        [TestCase("(height")]
        [TestCase("height)")]
        [TestCase("1 2")]
        [TestCase("width")]
        [TestCase("height/0")]
        [TestCase("-")]
        [TestCase("arrow_$d")]
        public void MalformedOffsetExpressionIsRejectedAndEvaluatesToZero(string expression)
        {
            bool valid = SpellOffsetExpression.TryEvaluate(expression, UnitHeightPx, SpriteHeightPx, out float pixels);

            Assert.That(valid, Is.False);
            Assert.That(pixels, Is.EqualTo(0f));
            Assert.That(SpellOffsetExpression.Evaluate(expression, UnitHeightPx, SpriteHeightPx), Is.EqualTo(0f));
        }

        [TestCase("magic_008d.sa", "magic_008d")]
        [TestCase("Magic_008D.SA", "Magic_008D")]
        [TestCase("nova_001", "nova_001")]
        [TestCase("cast_001.saa", "cast_001.saa")]
        [TestCase("0", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void KitValueNormalizesToTheCatalogName(string kitValue, string expectedName)
        {
            Assert.That(SpellAnimationNames.Normalize(kitValue), Is.EqualTo(expectedName));
        }

        [TestCase("magic_007_solid", "magic_007")]
        [TestCase("water_005solid", "water_005")]
        [TestCase("yellow_bubble_01_solid", "yellow_bubble_01")]
        [TestCase("nova_001_frfeet", "nova_001")]
        [TestCase("wind_003a_frfreet", "wind_003a")]
        public void VariantNameFallsBackToItsBaseAnimation(string variant, string expectedBase)
        {
            Assert.That(SpellAnimationNames.StripVariantSuffix(variant), Is.EqualTo(expectedBase));
        }

        [TestCase("magic_007")]
        [TestCase("solid")]
        [TestCase("")]
        public void NameWithoutVariantSuffixHasNoFallback(string name)
        {
            Assert.That(SpellAnimationNames.StripVariantSuffix(name), Is.Null);
        }

        [TestCase(1f, 0f, "east")]
        [TestCase(1f, 1f, "north_east")]
        [TestCase(0f, 1f, "north")]
        [TestCase(-1f, 1f, "north_west")]
        [TestCase(-1f, 0f, "west")]
        [TestCase(-1f, -1f, "south_west")]
        [TestCase(0f, -1f, "south")]
        [TestCase(1f, -1f, "south_east")]
        [TestCase(5f, 1f, "east")]
        [TestCase(-0.1f, -3f, "south")]
        public void DirectionPlaceholderFollowsTheScreenDirectionOfTravel(float x, float y, string expectedToken)
        {
            Vector2 direction = new(x, y);

            Assert.That(SpellAnimationNames.DirectionToken(direction), Is.EqualTo(expectedToken));
            Assert.That(SpellAnimationNames.ApplyDirection("arrow_$d", direction), Is.EqualTo("arrow_" + expectedToken));
        }

        [Test]
        public void NameWithoutPlaceholderIgnoresTheDirection()
        {
            Assert.That(SpellAnimationNames.IsDirectional("fire_002"), Is.False);
            Assert.That(SpellAnimationNames.ApplyDirection("fire_002", Vector2.up), Is.EqualTo("fire_002"));
        }

        [Test]
        public void CatalogResolvesVariantsAndReportsUnknownNames()
        {
            SpellAnimationCatalog catalog = new(new List<SpellAnimationDefinition>
            {
                new() { Name = "magic_007" },
                new() { Name = "arrow_north" },
            });

            Assert.That(catalog.TryResolve("magic_007", out SpellAnimationDefinition exact), Is.True);
            Assert.That(exact.Name, Is.EqualTo("magic_007"));
            Assert.That(catalog.TryResolve("magic_007_solid", out SpellAnimationDefinition variant), Is.True);
            Assert.That(variant.Name, Is.EqualTo("magic_007"));
            Assert.That(catalog.TryResolve(SpellAnimationNames.ApplyDirection("arrow_$d", Vector2.up), out _), Is.True);
            Assert.That(catalog.TryResolve("cast_001.saa", out SpellAnimationDefinition unknown), Is.False);
            Assert.That(unknown, Is.Null);
            Assert.That(catalog.TryResolve(string.Empty, out _), Is.False);
        }

        [TestCase(-1, SpellVisualBlend.Default)]
        [TestCase(0, SpellVisualBlend.Default)]
        [TestCase(1, SpellVisualBlend.Default)]
        [TestCase(2, SpellVisualBlend.Additive)]
        [TestCase(3, SpellVisualBlend.Screen)]
        [TestCase(4, SpellVisualBlend.Default)]
        public void SourceBlendIndexMapsToTheBlendMode(int sourceBlend, SpellVisualBlend expected)
        {
            Assert.That(SpellVisualResolver.DecodeBlend(sourceBlend), Is.EqualTo(expected));
        }

        [Test]
        public void KitOffsetPlacesTheBottomRightCornerOfTheCanvas()
        {
            // aura_001: 56 px canvas, hotspot (27, 25) -> ring centred on the feet.
            Vector2 centre = SpellVisualLayout.CanvasCenterOffsetPx(27f, 25f, 56f);

            Assert.That(centre.x, Is.EqualTo(-1f).Within(1e-4f));
            Assert.That(centre.y, Is.EqualTo(-3f).Within(1e-4f));
        }

        [Test]
        public void UnsetHorizontalOffsetCentresTheCanvas()
        {
            Assert.That(SpellVisualLayout.CanvasCenterOffsetPx(0f, 0f, 96f), Is.EqualTo(new Vector2(0f, -48f)));
        }

        [Test]
        public void LayerOffsetUsesTheUnitHeightAndTheDisplayedCanvas()
        {
            // size 192, ratio 4 -> drawn 48 px wide; "-height" puts its lower edge on the head.
            SpellAnimationDefinition glyph = new() { CanvasSize = 768, Scale = 4f };

            Vector2 centre = SpellVisualLayout.LayerOffsetPx(24f, "-height", glyph, UnitHeightPx);

            Assert.That(glyph.DisplayCanvasPx, Is.EqualTo(48f));
            Assert.That(centre, Is.EqualTo(new Vector2(0f, -124f)));
            Assert.That(SpellVisualLayout.ToLocalPosition(centre), Is.EqualTo(new Vector3(0f, 124f / 64f, 0f)));
        }

        [Test]
        public void FramePivotKeepsTheCanvasCentreOnTheLayer()
        {
            SpellAnimationDefinition glyph = new()
            {
                CanvasSize = 768,
                Scale = 4f,
                Frames = new List<SpellAnimationFrame> { new() { X = 40, Y = 16 } },
            };

            // The frame is drawn at (10, 4) of the 48 px canvas; a 20x30 texture then has the centre at (14, 20).
            Vector2 pivot = SpellVisualLayout.FramePivot(glyph, 0, 20, 30);

            Assert.That(pivot.x, Is.EqualTo(14f / 20f).Within(1e-4f));
            Assert.That(pivot.y, Is.EqualTo(1f - 20f / 30f).Within(1e-4f));
        }

        [Test]
        public void ParticleOffsetIsInWorldUnitsWithYUp()
        {
            Vector2 offset = SpellVisualLayout.ParticleOffset(32f, "-height/2", UnitHeightPx);

            Assert.That(offset, Is.EqualTo(new Vector2(0.5f, 50f / 64f)));
        }
    }
}
