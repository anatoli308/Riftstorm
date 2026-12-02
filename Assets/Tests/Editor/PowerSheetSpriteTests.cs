using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Builds the sprites of the shipped power sheets from their real images and plays one on a layer.</summary>
    public sealed class PowerSheetSpriteTests
    {
        private readonly Dictionary<string, Texture2D> m_Textures = new();
        private Func<string, Texture2D> m_PreviousResolver;

        private static string SheetFolder => Path.Combine(Application.streamingAssetsPath, PowerSheetDefinition.Folder);

        [OneTimeSetUp]
        public void UseArtFolderAsTextureSource()
        {
            m_PreviousResolver = SpellSpriteCache.TextureResolver;
            PowerSheetSprites.ClearCache();
            SpellSpriteCache.TextureResolver = LoadTexture;
        }

        [OneTimeTearDown]
        public void RestoreTextureSource()
        {
            PowerSheetSprites.ClearCache();
            SpellSpriteCache.TextureResolver = m_PreviousResolver;
            foreach (Texture2D texture in m_Textures.Values)
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
            m_Textures.Clear();
        }

        private Texture2D LoadTexture(string key)
        {
            if (m_Textures.TryGetValue(key, out Texture2D cached))
            {
                return cached;
            }
            string path = Path.Combine(Application.dataPath, "Art", key + ".png");
            if (!File.Exists(path))
            {
                return null;
            }
            Texture2D texture = new(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));
            m_Textures[key] = texture;
            return texture;
        }

        private static PowerSheetDefinition LoadShipped(string name)
        {
            return PowerSheetDefinition.FromJson(name, File.ReadAllText(Path.Combine(SheetFolder, name + ".json")));
        }

        [Test]
        public void EveryDrawnCellOfEveryShippedSheetBecomesASprite()
        {
            foreach (string file in Directory.GetFiles(SheetFolder, "*.json"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (name.StartsWith("_", StringComparison.Ordinal)) { continue; }
                PowerSheetDefinition sheet = LoadShipped(name);

                Sprite[][] sprites = PowerSheetSprites.Get(sheet);

                Assert.That(sprites, Is.Not.Null, name);
                Assert.That(sprites.Length, Is.EqualTo(sheet.FramesCount), name);
                for (int f = 0; f < sheet.FramesCount; f++)
                {
                    for (int d = 0; d < PowerSheetDefinition.DirectionSlots; d++)
                    {
                        PowerSheetCell cell = sheet.CellAt(f, d);
                        bool drawn = cell != null && !cell.IsPlaceholder;
                        Assert.That(sprites[f][d] != null, Is.EqualTo(drawn), name + " frame " + f + " direction " + d);
                    }
                }
            }
        }

        [Test]
        public void SpritesAreBuiltOncePerSheet()
        {
            PowerSheetDefinition sheet = LoadShipped("fireball");

            Assert.That(PowerSheetSprites.Get(sheet), Is.SameAs(PowerSheetSprites.Get(sheet)));
        }

        [Test]
        public void SpriteHasTheCellSizeAndTheHotspotAsPivot()
        {
            PowerSheetDefinition sheet = LoadShipped("fireball");
            PowerSheetCell cell = sheet.CellAt(0, 0);

            Sprite sprite = PowerSheetSprites.Get(sheet)[0][0];

            Assert.That(sprite.rect.width, Is.EqualTo(cell.W));
            Assert.That(sprite.rect.height, Is.EqualTo(cell.H));
            Assert.That(sprite.pivot.x, Is.EqualTo(cell.Ox).Within(0.01f));
            Assert.That(sprite.pivot.y, Is.EqualTo(cell.H - cell.Oy).Within(0.01f));
            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(SpellVisualLayout.PixelsPerUnit));
        }

        [Test]
        public void PlayerShowsTheDirectionOfTravelAndStopsEmpty()
        {
            PowerSheetDefinition sheet = LoadShipped("fireball");
            Sprite[][] sprites = PowerSheetSprites.Get(sheet);
            GameObject layer = new("PowerSheetPlayerTest", typeof(SpriteRenderer));
            try
            {
                PowerSheetPlayer player = layer.AddComponent<PowerSheetPlayer>();

                player.Play(sheet, Vector2.right, phaseLoops: true);
                Sprite east = player.Renderer.sprite;
                player.SetDirection(Vector2.left);
                Sprite west = player.Renderer.sprite;
                bool runningBeforeStop = !player.IsFinished && player.IsShowing;
                player.Stop();

                Assert.That(east, Is.SameAs(sprites[0][4]));
                Assert.That(west, Is.SameAs(sprites[0][0]));
                Assert.That(runningBeforeStop, Is.True);
                Assert.That(player.IsFinished, Is.True);
                Assert.That(player.IsShowing, Is.False);
                Assert.That(player.ResumeLooping(SpellAnimationLoop.Whole), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(layer);
            }
        }

        [Test]
        public void PlayerShowsDirectionZeroOfASheetWithoutEightDirections()
        {
            PowerSheetDefinition sheet = LoadShipped("shield");
            GameObject layer = new("PowerSheetPlayerTest", typeof(SpriteRenderer));
            try
            {
                PowerSheetPlayer player = layer.AddComponent<PowerSheetPlayer>();

                player.Play(sheet, Vector2.right, phaseLoops: true);
                player.SetDirection(Vector2.up);

                Assert.That(player.Renderer.sprite, Is.SameAs(PowerSheetSprites.Get(sheet)[0][0]));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(layer);
            }
        }
    }
}
