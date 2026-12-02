using Riftstorm.Core.Content;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Liefert die Atlas-Textur der Partikelsysteme: die Quell-Datei
    /// <c>StreamingAssets/particles/particles.png</c> (128×128, 4×4 32px-Tiles) oder,
    /// wenn sie fehlt, einen prozedural erzeugten Soft-Blob-Atlas in gleicher Rasterung.
    /// </summary>
    internal static class ParticleAtlasTexture
    {
        /// <summary>
        /// Render-Auflösung pro Tile für den prozeduralen Fallback-Atlas.
        /// Höher als <see cref="CasterParticleSpawner.AtlasTilePixels"/>, damit die
        /// Soft-Blobs beim Hochskalieren auf Welt-Größe nicht blockig wirken.
        /// </summary>
        public const int ProceduralTileTexPixels = 128;

        private static Texture2D s_AtlasTexture;

        /// <summary>Liefert die (gecachte) Atlas-Textur.</summary>
        public static Texture2D Get()
        {
            if (s_AtlasTexture != null) { return s_AtlasTexture; }

            string atlasPath = System.IO.Path.Combine(
                Application.streamingAssetsPath,
                ParticleSystemCatalogLoader.DefaultSubFolder,
                "particles.png");

            if (RuntimeContent.FileExists(atlasPath))
            {
                try
                {
                    byte[] bytes = RuntimeContent.ReadAllBytes(atlasPath);
                    Texture2D real = new(2, 2, TextureFormat.RGBA32, mipChain: false);
                    if (real.LoadImage(bytes))
                    {
                        real.name = "Riftstorm_ParticleAtlas";
                        // Point-Filtering, weil die Source-Tiles bereits weiche Kanten
                        // mit klar abgegrenzten Alpha-Falloffs liefern; Bilinear wuerde
                        // benachbarte Tiles an den Tile-Grenzen ineinander bluten.
                        real.filterMode = FilterMode.Point;
                        real.wrapMode = TextureWrapMode.Clamp;
                        s_AtlasTexture = real;
                        Debug.Log($"[CasterParticleSpawner] Real-Atlas geladen: {atlasPath} ({real.width}×{real.height}, {bytes.Length} bytes) — Tiles: {real.width / CasterParticleSpawner.AtlasTilePixels}×{real.height / CasterParticleSpawner.AtlasTilePixels}");
                        return s_AtlasTexture;
                    }
                    // LoadImage hat fehlgeschlagen — Textur wegwerfen, Fallback nehmen.
                    Object.Destroy(real);
                    Debug.LogWarning($"[CasterParticleSpawner] particles.png konnte nicht dekodiert werden, verwende prozeduralen Fallback.");
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[CasterParticleSpawner] Atlas-Laden fehlgeschlagen: {ex.Message}");
                }
            }
            else
            {
                Debug.Log($"[CasterParticleSpawner] particles.png nicht gefunden unter {atlasPath} — prozeduraler Fallback aktiv.");
            }

            s_AtlasTexture = BuildProceduralAtlas();
            return s_AtlasTexture;
        }

        /// <summary>Verwirft die gecachte Atlas-Textur.</summary>
        public static void Clear()
        {
            if (s_AtlasTexture != null) { Object.Destroy(s_AtlasTexture); s_AtlasTexture = null; }
        }

        private static Texture2D BuildProceduralAtlas()
        {
            // Atlas wird intern in ProceduralTileTexPixels-Auflösung gerendert
            // (z. B. 128px/Tile), damit die Soft-Blobs beim Hochskalieren auf
            // Welt-Größe weiche Kanten behalten. Die Tile-Koordinaten-Mathematik
            // im Renderer (def.TileX / AtlasTilePixels) bleibt davon unberührt,
            // weil sie das Atlas-RASTER (4×8) zählt, nicht die Pixel-Auflösung.
            int tile = ProceduralTileTexPixels;
            int w = tile * CasterParticleSpawner.AtlasColumns;
            int h = tile * CasterParticleSpawner.AtlasRows;
            Texture2D tex = new(w, h, TextureFormat.RGBA32, mipChain: true)
            {
                name = "Riftstorm_ParticleAtlas_Fallback",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 1,
            };
            Color32[] pixels = new Color32[w * h];
            // Effektiver Radius bewusst kleiner als Tile/2, damit die Tile-Ecken
            // garantiert alpha=0 sind → kein quadratisches „Glow-Boxing“ beim
            // additiven Überlagern, runde Disc statt eckiger Halo.
            float radius = tile * 0.42f;
            for (int ty = 0; ty < CasterParticleSpawner.AtlasRows; ++ty)
            {
                for (int tx = 0; tx < CasterParticleSpawner.AtlasColumns; ++tx)
                {
                    int ox = tx * tile;
                    int oy = ty * tile;
                    for (int py = 0; py < tile; ++py)
                    {
                        for (int px = 0; px < tile; ++px)
                        {
                            float dx = px - tile * 0.5f + 0.5f;
                            float dy = py - tile * 0.5f + 0.5f;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            // Smoothstep-Falloff (3t²−2t³) liefert eine
                            // C¹-stetige weiche Disc ohne harte Kern-Hotspots
                            // und ohne sichtbare Tile-Ecken.
                            float t = Mathf.Clamp01(1f - d / radius);
                            float a = t * t * (3f - 2f * t);
                            byte alpha = (byte)(a * 255f);
                            pixels[(oy + py) * w + (ox + px)] = new Color32(255, 255, 255, alpha);
                        }
                    }
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return tex;
        }
    }
}
