using Riftstorm.Core.Settings;
using Riftstorm.Game.World;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using UnityEngine;
using UnityEngine.Rendering;

namespace Riftstorm.Game.Parallax
{
    /// <summary>
    /// Shows the parallax and weather layers of the map the local camera is on and cross-fades
    /// when the map changes. Lives on the owner's camera, which only a client has: a dedicated
    /// server never creates it and loads no layer art. Pure presentation, nothing is networked.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MapParallax : MonoBehaviour
    {
        private const string RootName = "Parallax";

        /// <summary>Built-in sprite shader; always included in builds and usable on a plain quad.</summary>
        private const string ShaderName = "Sprites/Default";

        /// <summary>Seconds between two searches for the maps while the Game scene is not loaded yet.</summary>
        private const float MapSearchSeconds = 1f;

        private const float MinFadeSeconds = 0.01f;

        private Camera m_Camera;
        private Transform m_Root;
        private ParallaxConfig m_Config;
        private DisplaySettings m_Settings;
        private WorldMaps m_Maps;
        private WorldMap m_Map;
        private ParallaxSet m_MapSet;
        private ParallaxSetView m_Current;
        private ParallaxSetView m_Previous;
        private Vector2 m_LastCamera;
        private float m_NextMapSearch;

        /// <summary>
        /// Adds the component to the local player's camera. Without a graphics device (dedicated
        /// server) nothing is added.
        /// </summary>
        /// <param name="camera">Camera that follows the local player.</param>
        /// <returns>The component, or <c>null</c> when there is nothing to draw on.</returns>
        public static MapParallax Attach(Camera camera)
        {
            if (camera == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return null;
            }
            return camera.TryGetComponent(out MapParallax existing) ? existing : camera.gameObject.AddComponent<MapParallax>();
        }

        private void Awake()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[{nameof(MapParallax)}] Shader '{ShaderName}' is not available; parallax layers stay off.", this);
                enabled = false;
                return;
            }
            m_Camera = GetComponent<Camera>();
            m_Config = ParallaxConfigLoader.Load();
            m_Settings = ServiceLocator.Get<DisplaySettings>();
            m_Root = new GameObject(RootName).transform;
            m_Root.SetParent(transform, false);
            m_Current = new ParallaxSetView(m_Root, shader);
            m_Previous = new ParallaxSetView(m_Root, shader);
            m_LastCamera = transform.position;
        }

        private void OnDestroy()
        {
            m_Current?.Destroy();
            m_Previous?.Destroy();
            if (m_Root != null)
            {
                Destroy(m_Root.gameObject);
            }
        }

        /// <summary>Runs after the camera follow, so the layers are placed for the final camera position.</summary>
        private void LateUpdate()
        {
            Vector3 position = transform.position;
            Vector2 camera = position;
            Vector2 cameraStep = camera - m_LastCamera;
            m_LastCamera = camera;
            FollowMap(camera, cameraStep);

            // Die Quads liegen auf der Kartenebene, nicht auf der Hoehe der Kamera.
            if (m_Root.localPosition.z != -position.z)
            {
                m_Root.localPosition = new Vector3(0f, 0f, -position.z);
            }
            float viewHeight = 2f * m_Camera.orthographicSize;
            Vector2 viewSize = new(viewHeight * m_Camera.aspect, viewHeight);
            float fadeStep = Time.unscaledDeltaTime / Mathf.Max(MinFadeSeconds, m_Config.fadeSeconds);
            m_Previous.Render(viewSize, camera, Time.deltaTime, fadeStep);
            m_Current.Render(viewSize, camera, Time.deltaTime, fadeStep);
        }

        /// <summary>Switches to the set of the map under the camera, or to none while weather effects are off.</summary>
        private void FollowMap(Vector2 camera, Vector2 cameraStep)
        {
            WorldMap map = FindMap(camera);
            if (map != null && map != m_Map)
            {
                m_Map = map;
                m_MapSet = ParallaxConfigLoader.FindSetForMap(map.MapId);
                // Ein Kartenwechsel ist ein Teleport: ohne Ausgleich spraengen die Bilder mit der Kamera.
                m_Current.FollowCameraJump(cameraStep);
                m_Previous.FollowCameraJump(cameraStep);
            }

            bool weatherEffects = m_Settings == null || m_Settings.WeatherEffects;
            ParallaxSet wanted = weatherEffects && m_Map != null ? m_MapSet : null;
            if (wanted == m_Current.Set)
            {
                return;
            }
            if (m_Current.Set != null)
            {
                (m_Current, m_Previous) = (m_Previous, m_Current);
                m_Previous.FadeOut();
            }
            m_Current.Show(wanted, wanted != null ? MapCentre(m_Map) : default);
        }

        private WorldMap FindMap(Vector2 camera)
        {
            if (m_Map != null && m_Map.Contains(camera))
            {
                return m_Map;
            }
            if (m_Maps == null)
            {
                if (Time.unscaledTime < m_NextMapSearch)
                {
                    return null;
                }
                m_NextMapSearch = Time.unscaledTime + MapSearchSeconds;
                m_Maps = FindFirstObjectByType<WorldMaps>();
            }
            return m_Maps != null ? m_Maps.FindAt(camera) : null;
        }

        /// <summary>FLARE's reference point: the centre of the middle cell.</summary>
        private static Vector2 MapCentre(WorldMap map)
        {
            float middle = map.Size / 2 + 0.5f;
            return map.CellToWorld(middle, middle);
        }
    }
}
