using Riftstorm.Core.Content;
using Riftstorm.Management.TextureManagement;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using UnityEngine;

namespace Riftstorm.Game.Parallax
{
    /// <summary>
    /// One parallax layer on screen: a single quad that always covers the camera view and repeats
    /// its image through texture coordinates beyond 0..1. The sprite shader of the map ignores a
    /// material's texture offset, so the image scrolls by rewriting the quad's four coordinates.
    /// </summary>
    internal sealed class ParallaxLayerView
    {
        private const string ObjectName = "Parallax Layer";

        /// <summary>Seconds between two looks for an image the browser is still downloading.</summary>
        private const float TextureRetrySeconds = 1f;

        private static readonly int s_ColorId = Shader.PropertyToID("_Color");

        private static readonly Vector3[] s_Corners =
        {
            new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(-0.5f, 0.5f, 0f), new(0.5f, 0.5f, 0f),
        };

        private static readonly int[] s_Triangles = { 0, 2, 1, 2, 3, 1 };

        private readonly GameObject m_Object;
        private readonly Transform m_Transform;
        private readonly MeshRenderer m_Renderer;
        private readonly Mesh m_Mesh;
        private readonly Material m_Material;
        private readonly Vector2[] m_Uvs = new Vector2[4];

        private ParallaxLayer m_Layer;
        private float m_Scale;
        private Texture2D m_Texture;
        private Vector2 m_TileSize;
        private Vector2 m_DriftVelocity;
        private Vector2 m_Drift;
        private Color m_Color;
        private float m_AppliedAlpha;
        private Vector2 m_AppliedViewSize;
        private float m_NextTextureTry;

        /// <summary>Creates the hidden quad below <paramref name="parent"/>.</summary>
        /// <param name="parent">Transform that follows the camera.</param>
        /// <param name="shader">Unlit transparent shader that multiplies the texture with <c>_Color</c>.</param>
        public ParallaxLayerView(Transform parent, Shader shader)
        {
            m_Object = new GameObject(ObjectName);
            m_Transform = m_Object.transform;
            m_Transform.SetParent(parent, false);
            m_Mesh = new Mesh { name = ObjectName };
            m_Mesh.MarkDynamic();
            m_Mesh.SetVertices(s_Corners);
            m_Mesh.SetUVs(0, m_Uvs);
            m_Mesh.SetTriangles(s_Triangles, 0);
            m_Material = new Material(shader) { name = ObjectName };
            m_Object.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = m_Object.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = m_Material;
            m_Renderer.enabled = false;
        }

        /// <summary>Shows another layer with this quad; its drift starts anew.</summary>
        /// <param name="layer">Layer data.</param>
        /// <param name="scale">Size factor of the layer's set.</param>
        /// <param name="layerIndex">Index of the layer in its set.</param>
        public void Bind(ParallaxLayer layer, float scale, int layerIndex)
        {
            m_Layer = layer;
            m_Scale = scale;
            m_Texture = null;
            m_Drift = Vector2.zero;
            m_DriftVelocity = ParallaxRules.DriftVelocity(layer.FixedSpeed);
            m_Color = layer.Color;
            m_AppliedAlpha = -1f;
            m_NextTextureTry = 0f;
            m_Renderer.sortingOrder = ParallaxRules.SortingOrder(layer.depth, layerIndex);
            m_Renderer.enabled = false;
        }

        /// <summary>Hides the quad until the next <see cref="Bind"/>.</summary>
        public void Unbind()
        {
            m_Layer = null;
            m_Texture = null;
            m_Renderer.enabled = false;
        }

        /// <summary>Advances the drift and places the image for this frame.</summary>
        /// <param name="viewSize">Width and height of the camera view in world units.</param>
        /// <param name="mapCentre">World position of the centre of the layer's map.</param>
        /// <param name="camera">World position of the camera.</param>
        /// <param name="deltaTime">Seconds since the last frame.</param>
        /// <param name="alpha">Fade factor of the layer's set, 0..1.</param>
        public void Render(Vector2 viewSize, Vector2 mapCentre, Vector2 camera, float deltaTime, float alpha)
        {
            if (m_Layer == null || (m_Texture == null && !TryResolveTexture()))
            {
                return;
            }
            m_Drift = ParallaxRules.AdvanceDrift(m_Drift, m_DriftVelocity, deltaTime, m_TileSize);
            bool visible = alpha > 0f;
            if (m_Renderer.enabled != visible)
            {
                m_Renderer.enabled = visible;
            }
            if (!visible)
            {
                return;
            }
            ApplyViewSize(viewSize);
            ApplyAlpha(alpha);
            ApplyTextureCoordinates(viewSize, ParallaxRules.ImageCentre(mapCentre, camera, m_Layer.speed, m_Drift));
        }

        /// <summary>Destroys the quad with its mesh and material.</summary>
        public void Destroy()
        {
            Object.Destroy(m_Mesh);
            Object.Destroy(m_Material);
            if (m_Object != null)
            {
                Object.Destroy(m_Object);
            }
        }

        private bool TryResolveTexture()
        {
            if (Time.unscaledTime < m_NextTextureTry)
            {
                return false;
            }
            m_NextTextureTry = Time.unscaledTime + TextureRetrySeconds;
            m_Texture = ServiceLocator.Get<TextureManager>()?.GetTexture(m_Layer.image);
            if (m_Texture == null)
            {
                if (RuntimeContent.HasFileSystem)
                {
                    Debug.LogWarning($"[{nameof(MapParallax)}] Parallax image '{m_Layer.image}' not found; the layer stays hidden.");
                    m_NextTextureTry = float.PositiveInfinity;
                }
                return false;
            }
            // Der TextureManager laedt mit Clamp; gekachelt wird ueber Koordinaten jenseits von 0..1.
            m_Texture.wrapMode = TextureWrapMode.Repeat;
            m_Material.mainTexture = m_Texture;
            m_TileSize = ParallaxRules.TileSize(m_Texture.width, m_Texture.height, m_Scale);
            return true;
        }

        private void ApplyViewSize(Vector2 viewSize)
        {
            if (viewSize == m_AppliedViewSize)
            {
                return;
            }
            m_AppliedViewSize = viewSize;
            m_Transform.localScale = new Vector3(viewSize.x, viewSize.y, 1f);
        }

        private void ApplyAlpha(float alpha)
        {
            if (alpha == m_AppliedAlpha)
            {
                return;
            }
            m_AppliedAlpha = alpha;
            m_Material.SetColor(s_ColorId, new Color(m_Color.r, m_Color.g, m_Color.b, m_Color.a * alpha));
        }

        private void ApplyTextureCoordinates(Vector2 viewSize, Vector2 imageCentre)
        {
            Vector2 offset = ParallaxRules.UvOffset(viewSize, m_TileSize, imageCentre);
            Vector2 scale = ParallaxRules.UvScale(viewSize, m_TileSize);
            m_Uvs[0] = offset;
            m_Uvs[1] = new Vector2(offset.x + scale.x, offset.y);
            m_Uvs[2] = new Vector2(offset.x, offset.y + scale.y);
            m_Uvs[3] = offset + scale;
            m_Mesh.SetUVs(0, m_Uvs);
        }
    }
}
