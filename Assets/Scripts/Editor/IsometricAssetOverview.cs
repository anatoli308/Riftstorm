using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Creates temporary contact sheets for selecting existing numbered environment tiles.</summary>
    internal static class IsometricAssetOverview
    {
        /// <summary>Writes numbered sheets and matching path indexes without modifying source images.</summary>
        [MenuItem("Riftstorm/2D/Build Asset Contact Sheets")]
        private static void Create()
        {
            Directory.CreateDirectory("Logs/tile-overview");
            foreach (string group in new[] { "cave", "dungeon", "ruin", "fence" })
            {
                string[] files = Directory.GetFiles("Assets/Art/tiles/" + group, "*.png");
                Array.Sort(files, StringComparer.Ordinal);
                for (int offset = 0; offset < files.Length; offset += 48)
                {
                    Texture2D sheet = new(1024, 768, TextureFormat.RGBA32, false);
                    Color[] pixels = new Color[1024 * 768];
                    for (int index = 0; index < pixels.Length; index++) { pixels[index] = new Color(0.2f, 0.24f, 0.26f); }
                    string[] paths = new string[Math.Min(48, files.Length - offset)];
                    for (int entry = 0; entry < paths.Length; entry++)
                    {
                        Texture2D source = new(2, 2);
                        try
                        {
                            source.LoadImage(File.ReadAllBytes(files[offset + entry]));
                            int width = Mathf.RoundToInt(source.width * Mathf.Min(116f / source.width, 116f / source.height));
                            int height = Mathf.RoundToInt(source.height * Mathf.Min(116f / source.width, 116f / source.height));
                            int left = entry % 8 * 128 + (128 - width) / 2;
                            int bottom = (5 - entry / 8) * 128 + (128 - height) / 2;
                            for (int row = 0; row < height; row++)
                            {
                                for (int column = 0; column < width; column++)
                                {
                                    Color color = source.GetPixelBilinear((column + 0.5f) / width, (row + 0.5f) / height);
                                    int target = (bottom + row) * 1024 + left + column;
                                    pixels[target] = Color.Lerp(pixels[target], color, color.a);
                                }
                            }
                            paths[entry] = "row " + (entry / 8) + ", column " + (entry % 8) + ": " + files[offset + entry];
                        }
                        finally { Object.DestroyImmediate(source); }
                    }
                    sheet.SetPixels(pixels);
                    sheet.Apply();
                    string path = "Logs/tile-overview/" + group + "-" + offset / 48;
                    File.WriteAllBytes(path + ".png", sheet.EncodeToPNG());
                    File.WriteAllLines(path + ".txt", paths);
                    Object.DestroyImmediate(sheet);
                }
            }
            Debug.Log("[IsometricAssetOverview] Existing tile contact sheets written to Logs/tile-overview.");
        }
    }
}