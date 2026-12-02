using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Unit rules between a particle system definition of the source client (screen pixels, Y down,
    /// radians, seconds) and the Riftstorm world (world units, Y up).
    /// </summary>
    /// <remarks>
    /// The source draws one map cell as 64x32 screen pixels at scale 1; Riftstorm shows
    /// <see cref="PixelsPerUnit"/> of those pixels per world unit. Times are seconds and rates are
    /// per second on both sides.
    /// </remarks>
    public static class ParticleUnits
    {
        /// <summary>Source pixels per world unit.</summary>
        public const float PixelsPerUnit = SpellVisualLayout.PixelsPerUnit;

        /// <summary>Edge length in pixels of one atlas tile and of a particle quad at size 1.</summary>
        public const int TilePixels = 32;

        /// <summary>Half width in pixels of the square around the emitter in which a particle starts.</summary>
        public const float SpawnJitterPixels = 2f;

        /// <summary>Converts a length in source pixels to world units.</summary>
        /// <param name="pixels">Length in source pixels.</param>
        public static float LengthToWorld(float pixels)
        {
            return pixels / PixelsPerUnit;
        }

        /// <summary>Converts a size factor (1 = one tile) to the edge length of the quad in world units.</summary>
        /// <param name="size">Size factor of the definition.</param>
        public static float SizeToWorld(float size)
        {
            return size * TilePixels / PixelsPerUnit;
        }

        /// <summary>Converts a screen vector in source pixels (Y down) to a world vector (Y up).</summary>
        /// <param name="sourcePixels">Vector in source pixels.</param>
        public static Vector2 VectorToWorld(Vector2 sourcePixels)
        {
            return new Vector2(sourcePixels.x / PixelsPerUnit, -sourcePixels.y / PixelsPerUnit);
        }

        /// <summary>
        /// Angle of an emitted particle in the source screen space, in radians: direction 0 points
        /// up, and the spread opens evenly to both sides of it.
        /// </summary>
        /// <param name="direction">Field <c>direction</c> in radians.</param>
        /// <param name="spread">Field <c>spread</c> in radians.</param>
        /// <param name="sample">Random value in 0..1 that picks the angle inside the spread.</param>
        public static float EmissionAngle(float direction, float spread, float sample)
        {
            return direction - Mathf.PI * 0.5f + spread * sample - spread * 0.5f;
        }

        /// <summary>
        /// Extra emission angle of a <c>relative</c> system: the emission turns with the way the
        /// emitter moved, so direction 0 points against the motion.
        /// </summary>
        /// <param name="worldMotion">Movement of the emitter since the last step, in world units.</param>
        public static float RelativeAngle(Vector2 worldMotion)
        {
            if (worldMotion.sqrMagnitude <= 0f)
            {
                return Mathf.PI * 0.5f;
            }
            // Zurueck in den Bildschirm-Raum der Quelle: vorige Position minus aktuelle, Y unten.
            return Mathf.Atan2(worldMotion.y, -worldMotion.x) + Mathf.PI * 0.5f;
        }

        /// <summary>World direction (Y up) of a source screen angle (Y down, clockwise on screen).</summary>
        /// <param name="sourceAngle">Angle in radians.</param>
        public static Vector2 WorldDirection(float sourceAngle)
        {
            return new Vector2(Mathf.Cos(sourceAngle), -Mathf.Sin(sourceAngle));
        }

        /// <summary>
        /// Unit vector a quarter turn clockwise on screen from <paramref name="radial"/>, the
        /// direction of a positive tangential acceleration.
        /// </summary>
        /// <param name="radial">World direction from the emitter to the particle.</param>
        public static Vector2 Tangent(Vector2 radial)
        {
            return new Vector2(radial.y, -radial.x);
        }

        /// <summary>Converts a colour with float channels to bytes, clamped to 0..1 first.</summary>
        /// <param name="color">Colour with channels in 0..1.</param>
        public static Color32 ToColor32(Color color)
        {
            return new Color32(ToByte(color.r), ToByte(color.g), ToByte(color.b), ToByte(color.a));
        }

        /// <summary>Reads a colour array <c>[r, g, b, a]</c> of the definition; missing channels are 1.</summary>
        /// <param name="rgba">Array of the definition, may be <c>null</c> or short.</param>
        public static Color ReadColor(float[] rgba)
        {
            return new Color(Channel(rgba, 0), Channel(rgba, 1), Channel(rgba, 2), Channel(rgba, 3));
        }

        /// <summary>
        /// Texture rectangle (0..1, origin bottom left) of the tile whose top left pixel is
        /// (<paramref name="tileX"/>, <paramref name="tileY"/>) counted from the top of the atlas.
        /// </summary>
        /// <param name="tileX">Field <c>tile_x</c> in pixels of the 128 px source atlas.</param>
        /// <param name="tileY">Field <c>tile_y</c> in pixels, counted from the top.</param>
        /// <param name="atlasColumns">Tiles per row of the atlas.</param>
        /// <param name="atlasRows">Tile rows of the atlas.</param>
        public static Rect TileUv(int tileX, int tileY, int atlasColumns, int atlasRows)
        {
            int columns = Mathf.Max(1, atlasColumns);
            int rows = Mathf.Max(1, atlasRows);
            int column = Mathf.Clamp(tileX / TilePixels, 0, columns - 1);
            int rowFromTop = Mathf.Clamp(tileY / TilePixels, 0, rows - 1);
            float width = 1f / columns;
            float height = 1f / rows;
            return new Rect(column * width, 1f - (rowFromTop + 1) * height, width, height);
        }

        private static float Channel(float[] rgba, int index)
        {
            return rgba != null && index < rgba.Length ? rgba[index] : 1f;
        }

        private static byte ToByte(float channel)
        {
            return (byte)(Mathf.Clamp01(channel) * 255f);
        }
    }
}
