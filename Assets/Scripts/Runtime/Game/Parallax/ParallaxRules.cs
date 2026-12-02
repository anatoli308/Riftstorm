using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Parallax
{
    /// <summary>
    /// The rules of a parallax layer in Riftstorm units: where the endlessly tiled image lies for a
    /// camera position and a point in time, and where it sorts. FLARE's rule (MapParallax::render)
    /// places the image centre on the map at <c>mapCentre + (mapCentre - camera) * speed + drift</c>
    /// and repeats the image over the whole view.
    /// </summary>
    public static class ParallaxRules
    {
        /// <summary>Frames per second FLARE's <c>fixed_speed</c> values are written for.</summary>
        public const float FlareFramesPerSecond = 60f;

        /// <summary>Sorting order of the first <see cref="ParallaxDepth.Behind"/> layer: below the ground tilemap (-1000).</summary>
        public const int BehindSortingOrder = -1100;

        /// <summary>Sorting order of the first <see cref="ParallaxDepth.Ground"/> layer: above cell layer 2 (-800), below resting loot (-600).</summary>
        public const int GroundSortingOrder = -700;

        /// <summary>Sorting order of the first <see cref="ParallaxDepth.Overlay"/> layer: above units, cell layer 3 (0) and spell effects.</summary>
        public const int OverlaySortingOrder = 10000;

        private const float MinScale = 0.01f;

        /// <summary>Sorting order of a layer; layers of one depth keep their list order.</summary>
        /// <param name="depth">Depth of the layer.</param>
        /// <param name="layerIndex">Index of the layer in its set.</param>
        public static int SortingOrder(ParallaxDepth depth, int layerIndex)
        {
            int first = depth switch
            {
                ParallaxDepth.Behind => BehindSortingOrder,
                ParallaxDepth.Ground => GroundSortingOrder,
                _ => OverlaySortingOrder,
            };
            return first + layerIndex;
        }

        /// <summary>World units one repetition of an image covers.</summary>
        /// <param name="widthPixels">Width of the image.</param>
        /// <param name="heightPixels">Height of the image.</param>
        /// <param name="scale">Size factor of the set.</param>
        public static Vector2 TileSize(int widthPixels, int heightPixels, float scale)
        {
            float unitsPerPixel = Mathf.Max(MinScale, scale) / CellMapSpace.PixelsPerUnit;
            return new Vector2(Mathf.Max(1, widthPixels), Mathf.Max(1, heightPixels)) * unitsPerPixel;
        }

        /// <summary>
        /// World units per second of a FLARE <c>fixed_speed</c>, which is map cells per frame at
        /// <see cref="FlareFramesPerSecond"/> along the map's x and y axis.
        /// </summary>
        /// <param name="fixedSpeed">Value from the layer data.</param>
        public static Vector2 DriftVelocity(Vector2 fixedSpeed)
        {
            return (Vector2)CellMapSpace.ToGridLocal(0, fixedSpeed.x, fixedSpeed.y) * FlareFramesPerSecond;
        }

        /// <summary>
        /// Drift after some more time, wrapped at the size of one repetition. The image repeats
        /// there, so the wrap is invisible and the value stays small.
        /// </summary>
        /// <param name="drift">Drift so far in world units.</param>
        /// <param name="velocity">World units per second from <see cref="DriftVelocity"/>.</param>
        /// <param name="seconds">Time that passed.</param>
        /// <param name="tileSize">World units of one repetition.</param>
        public static Vector2 AdvanceDrift(Vector2 drift, Vector2 velocity, float seconds, Vector2 tileSize)
        {
            Vector2 moved = drift + velocity * seconds;
            return new Vector2(Mathf.Repeat(moved.x, tileSize.x), Mathf.Repeat(moved.y, tileSize.y));
        }

        /// <summary>Position of the image centre relative to the camera in world units.</summary>
        /// <param name="mapCentre">World position of the map's centre.</param>
        /// <param name="camera">World position of the camera.</param>
        /// <param name="speed">Speed of the layer relative to the map.</param>
        /// <param name="drift">Camera-independent drift in world units.</param>
        public static Vector2 ImageCentre(Vector2 mapCentre, Vector2 camera, float speed, Vector2 drift)
        {
            return (mapCentre - camera) * (1f + speed) + drift;
        }

        /// <summary>Repetitions of the image across the view.</summary>
        /// <param name="viewSize">Width and height of the camera view in world units.</param>
        /// <param name="tileSize">World units of one repetition.</param>
        public static Vector2 UvScale(Vector2 viewSize, Vector2 tileSize)
        {
            return new Vector2(viewSize.x / tileSize.x, viewSize.y / tileSize.y);
        }

        /// <summary>
        /// Texture coordinate at the lower left corner of the view, wrapped into [0, 1). The image
        /// centre (0.5, 0.5) lies at <paramref name="imageCentre"/>.
        /// </summary>
        /// <param name="viewSize">Width and height of the camera view in world units.</param>
        /// <param name="tileSize">World units of one repetition.</param>
        /// <param name="imageCentre">Image centre relative to the camera from <see cref="ImageCentre"/>.</param>
        public static Vector2 UvOffset(Vector2 viewSize, Vector2 tileSize, Vector2 imageCentre)
        {
            float u = 0.5f - (viewSize.x * 0.5f + imageCentre.x) / tileSize.x;
            float v = 0.5f - (viewSize.y * 0.5f + imageCentre.y) / tileSize.y;
            return new Vector2(Mathf.Repeat(u, 1f), Mathf.Repeat(v, 1f));
        }
    }
}
