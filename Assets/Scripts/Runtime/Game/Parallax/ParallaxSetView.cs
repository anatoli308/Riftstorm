using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Game.Parallax
{
    /// <summary>
    /// The layers of one <see cref="ParallaxSet"/> on screen with their common fade. Two of these
    /// exist, so the set of the map just left can fade out while the next one fades in.
    /// </summary>
    internal sealed class ParallaxSetView
    {
        private readonly Transform m_Parent;
        private readonly Shader m_Shader;
        private readonly List<ParallaxLayerView> m_Layers = new();

        private ParallaxSet m_Set;
        private int m_LayerCount;
        private Vector2 m_MapCentre;
        private float m_Alpha;
        private bool m_FadingOut;

        /// <summary>Creates an empty view whose quads are children of <paramref name="parent"/>.</summary>
        /// <param name="parent">Transform that follows the camera.</param>
        /// <param name="shader">Shader of the layer quads.</param>
        public ParallaxSetView(Transform parent, Shader shader)
        {
            m_Parent = parent;
            m_Shader = shader;
        }

        /// <summary>The set that is shown or fading, or <c>null</c>.</summary>
        public ParallaxSet Set => m_Set;

        /// <summary>Replaces what is shown with a set that fades in; <c>null</c> shows nothing.</summary>
        /// <param name="set">Set to show.</param>
        /// <param name="mapCentre">World position of the centre of the map the set belongs to.</param>
        public void Show(ParallaxSet set, Vector2 mapCentre)
        {
            Clear();
            if (set == null || set.layers == null)
            {
                return;
            }
            m_Set = set;
            m_MapCentre = mapCentre;
            m_LayerCount = set.layers.Count;
            for (int index = 0; index < m_LayerCount; index++)
            {
                if (index == m_Layers.Count)
                {
                    m_Layers.Add(new ParallaxLayerView(m_Parent, m_Shader));
                }
                m_Layers[index].Bind(set.layers[index], set.scale, index);
            }
        }

        /// <summary>Lets the shown set fade out; it is released once it is invisible.</summary>
        public void FadeOut()
        {
            m_FadingOut = true;
        }

        /// <summary>
        /// Moves the reference point by a camera jump, so the images keep their place on screen
        /// when the camera snaps to another map.
        /// </summary>
        /// <param name="cameraStep">World units the camera moved since the last frame.</param>
        public void FollowCameraJump(Vector2 cameraStep)
        {
            m_MapCentre += cameraStep;
        }

        /// <summary>Advances the fade and places every layer for this frame.</summary>
        /// <param name="viewSize">Width and height of the camera view in world units.</param>
        /// <param name="camera">World position of the camera.</param>
        /// <param name="deltaTime">Seconds since the last frame.</param>
        /// <param name="fadeStep">Change of the fade factor in this frame.</param>
        public void Render(Vector2 viewSize, Vector2 camera, float deltaTime, float fadeStep)
        {
            if (m_Set == null)
            {
                return;
            }
            m_Alpha = Mathf.MoveTowards(m_Alpha, m_FadingOut ? 0f : 1f, fadeStep);
            if (m_FadingOut && m_Alpha <= 0f)
            {
                Clear();
                return;
            }
            for (int index = 0; index < m_LayerCount; index++)
            {
                m_Layers[index].Render(viewSize, m_MapCentre, camera, deltaTime, m_Alpha);
            }
        }

        /// <summary>Destroys all quads.</summary>
        public void Destroy()
        {
            for (int index = 0; index < m_Layers.Count; index++)
            {
                m_Layers[index].Destroy();
            }
            m_Layers.Clear();
            m_Set = null;
            m_LayerCount = 0;
        }

        private void Clear()
        {
            for (int index = 0; index < m_LayerCount; index++)
            {
                m_Layers[index].Unbind();
            }
            m_Set = null;
            m_LayerCount = 0;
            m_Alpha = 0f;
            m_FadingOut = false;
        }
    }
}
