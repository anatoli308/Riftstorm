using System;
using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Prozessweiter Cache der Sprites eines Power-Sheets. Beim ersten Zugriff werden alle
    /// Zellen des Sheets einmal zu Sprites (<c>[frame][richtung]</c>), deren Pivot der Hotspot
    /// der Zelle ist; die Wiedergabe erzeugt danach nichts mehr.
    /// </summary>
    /// <remarks>
    /// Die Textur kommt wie bei <see cref="SpellSpriteCache"/> ueber dessen
    /// <see cref="SpellSpriteCache.TextureResolver"/> (Key <c>powers/&lt;bild&gt;</c>).
    /// </remarks>
    public static class PowerSheetSprites
    {
        private static readonly Dictionary<string, Sprite[][]> s_BySheet = new();

        /// <summary>
        /// Liefert die Sprites von <paramref name="sheet"/> oder <c>null</c>, wenn die Textur
        /// (noch) nicht aufloesbar ist. Platzhalter- und fehlende Zellen bleiben <c>null</c>.
        /// </summary>
        public static Sprite[][] Get(PowerSheetDefinition sheet)
        {
            if (sheet == null)
            {
                return null;
            }
            if (s_BySheet.TryGetValue(sheet.Name, out Sprite[][] cached))
            {
                return cached;
            }
            Func<string, Texture2D> resolver = SpellSpriteCache.TextureResolver;
            Texture2D texture = resolver != null ? resolver(sheet.TextureKey) : null;
            if (texture == null)
            {
                return null;
            }
            Sprite[][] sprites = Build(sheet, texture);
            s_BySheet[sheet.Name] = sprites;
            return sprites;
        }

        /// <summary>Verwirft alle Sprites; die Texturen gehoeren dem externen Manager.</summary>
        public static void ClearCache()
        {
            foreach (Sprite[][] sheet in s_BySheet.Values)
            {
                for (int f = 0; f < sheet.Length; f++)
                {
                    for (int d = 0; d < sheet[f].Length; d++)
                    {
                        if (sheet[f][d] != null)
                        {
                            DestroySprite(sheet[f][d]);
                        }
                    }
                }
            }
            s_BySheet.Clear();
        }

        private static void DestroySprite(Sprite sprite)
        {
            // Im Editor ausserhalb des Play-Modus (Tests) ist nur DestroyImmediate erlaubt.
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(sprite);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(sprite);
            }
        }

        /// <summary>
        /// Rechteck einer Zelle in Textur-Koordinaten (Ursprung unten links); die Zelle selbst
        /// zaehlt Y von oben.
        /// </summary>
        public static Rect CellRect(PowerSheetCell cell, int textureHeight)
        {
            return new Rect(cell.X, textureHeight - cell.Y - cell.H, cell.W, cell.H);
        }

        /// <summary>Sprite-Pivot (Anteil der Zellgroesse, Ursprung unten links), der auf dem Hotspot der Zelle liegt.</summary>
        public static Vector2 CellPivot(PowerSheetCell cell)
        {
            return new Vector2((float)cell.Ox / cell.W, 1f - (float)cell.Oy / cell.H);
        }

        private static Sprite[][] Build(PowerSheetDefinition sheet, Texture2D texture)
        {
            Sprite[][] sprites = new Sprite[sheet.FramesCount][];
            for (int f = 0; f < sprites.Length; f++)
            {
                Sprite[] row = new Sprite[PowerSheetDefinition.DirectionSlots];
                for (int d = 0; d < row.Length; d++)
                {
                    row[d] = BuildSprite(sheet, texture, f, d);
                }
                sprites[f] = row;
            }
            return sprites;
        }

        private static Sprite BuildSprite(PowerSheetDefinition sheet, Texture2D texture, int frame, int direction)
        {
            PowerSheetCell cell = sheet.CellAt(frame, direction);
            if (cell == null || cell.IsPlaceholder || cell.W <= 0 || cell.H <= 0)
            {
                return null;
            }
            Rect rect = CellRect(cell, texture.height);
            if (rect.xMin < 0f || rect.yMin < 0f || rect.xMax > texture.width || rect.yMax > texture.height)
            {
                return null;
            }
            Sprite sprite = Sprite.Create(texture, rect, CellPivot(cell), SpellVisualLayout.PixelsPerUnit);
            sprite.name = sheet.Name + "#" + frame + "/" + direction;
            return sprite;
        }
    }
}
