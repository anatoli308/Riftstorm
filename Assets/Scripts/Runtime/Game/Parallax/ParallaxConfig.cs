using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Riftstorm.Game.Parallax
{
    /// <summary>Where a parallax layer lies among the map layers and units.</summary>
    public enum ParallaxDepth
    {
        /// <summary>Behind every map layer; visible where the map has no cells.</summary>
        Behind = 0,

        /// <summary>On the ground: above the ground and the two lower cell layers, below loot and units.</summary>
        Ground = 1,

        /// <summary>Above units and the third cell layer, below the HUD. Weather.</summary>
        Overlay = 2,
    }

    /// <summary>One endlessly tiled image of a <see cref="ParallaxSet"/>.</summary>
    [Serializable]
    public sealed class ParallaxLayer
    {
        /// <summary>Texture key: path below <c>Art</c> without extension.</summary>
        public string image;

        /// <summary>
        /// How much faster than the map the image moves across the screen when the camera moves:
        /// 0 is glued to the map, 0.25 passes 1.25 times as fast, -1 is glued to the screen.
        /// </summary>
        public float speed;

        /// <summary>Drift independent of the camera along the map's x and y axis, in map cells per 1/60 second.</summary>
        public float[] fixedSpeed;

        /// <summary>Where the layer lies among the map layers and units.</summary>
        public ParallaxDepth depth = ParallaxDepth.Overlay;

        /// <summary>Opacity factor on top of the image's own alpha.</summary>
        public float opacity = 1f;

        /// <summary>HTML colour text multiplied onto the image; empty keeps the image's colours.</summary>
        public string tint;

        /// <summary><see cref="fixedSpeed"/> as a vector; missing values are zero.</summary>
        [JsonIgnore]
        public Vector2 FixedSpeed =>
            fixedSpeed != null && fixedSpeed.Length >= 2 ? new Vector2(fixedSpeed[0], fixedSpeed[1]) : Vector2.zero;

        /// <summary><see cref="tint"/> with <see cref="opacity"/> as its alpha.</summary>
        [JsonIgnore]
        public Color Color
        {
            get
            {
                Color color = !string.IsNullOrEmpty(tint) && ColorUtility.TryParseHtmlString(tint, out Color parsed)
                    ? parsed
                    : Color.white;
                color.a = Mathf.Clamp01(opacity);
                return color;
            }
        }
    }

    /// <summary>The parallax layers a map shows, drawn in list order within their depth.</summary>
    [Serializable]
    public sealed class ParallaxSet
    {
        /// <summary>
        /// Size factor of the images. FLARE draws them one image pixel per screen pixel next to map
        /// tiles of 192 pixels, a Riftstorm cell has 64: one third keeps an image as large against a
        /// cell as in FLARE.
        /// </summary>
        public float scale = 0.3333f;

        /// <summary>The layers of the set.</summary>
        public List<ParallaxLayer> layers = new();
    }

    /// <summary>
    /// Parallax and weather layers per map. Source: <c>StreamingAssets/maps/parallax.json</c>; a
    /// missing file means no map shows any.
    /// </summary>
    [Serializable]
    public sealed class ParallaxConfig
    {
        /// <summary>Seconds over which the old set fades out and the new one in when the map changes.</summary>
        public float fadeSeconds = 0.5f;

        /// <summary>Layer sets by name.</summary>
        public Dictionary<string, ParallaxSet> sets = new();

        /// <summary>Set name by map name; <c>null</c> or a missing map shows nothing.</summary>
        public Dictionary<string, string> maps = new();

        /// <summary>Returns the set a map shows, or <c>null</c> for a map without one.</summary>
        /// <param name="mapName">Name of the map as in <c>maps.json</c>.</param>
        public ParallaxSet FindSetForMap(string mapName)
        {
            if (string.IsNullOrEmpty(mapName) || maps == null || sets == null)
            {
                return null;
            }
            if (!maps.TryGetValue(mapName, out string setName) || string.IsNullOrEmpty(setName))
            {
                return null;
            }
            return sets.TryGetValue(setName, out ParallaxSet set) ? set : null;
        }
    }
}
