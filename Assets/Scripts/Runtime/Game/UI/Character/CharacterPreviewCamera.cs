using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// The live character preview of the character window: an off-screen orthographic camera that
    /// follows the local player and renders into a texture shown by a UI element. The camera only
    /// renders while the window is open.
    /// </summary>
    internal sealed class CharacterPreviewCamera
    {
        private const int MinTextureSize = 64;
        private const float MinOrthoSize = 0.1f;

        private readonly CharacterConfig m_Config;
        private RenderTexture m_Texture;
        private GameObject m_CameraObject;
        private Camera m_Camera;
        private bool m_Rendering;

        /// <summary>Creates the render texture for a preview of the given UI size and shows it in <paramref name="element"/>.</summary>
        /// <param name="element">UI element that displays the preview.</param>
        /// <param name="config">Camera settings of the character window.</param>
        /// <param name="width">Width of the element in UI pixels.</param>
        /// <param name="height">Height of the element in UI pixels.</param>
        public CharacterPreviewCamera(VisualElement element, CharacterConfig config, float width, float height)
        {
            m_Config = config;
            int texelHeight = Mathf.Max(MinTextureSize, config.previewTextureSize);
            int texelWidth = Mathf.Max(MinTextureSize, Mathf.RoundToInt(texelHeight * width / Mathf.Max(1f, height)));
            m_Texture = new(texelWidth, texelHeight, depth: 24, RenderTextureFormat.ARGB32)
            {
                name = "CharacterPreviewRT",
                antiAliasing = 2,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            m_Texture.Create();
            element.style.backgroundImage = Background.FromRenderTexture(m_Texture);
        }

        /// <summary>Hangs the camera on <paramref name="target"/> so it follows the player.</summary>
        /// <param name="target">Transform of the local player.</param>
        public void Follow(Transform target)
        {
            if (target == null || m_Texture == null)
            {
                return;
            }
            if (m_CameraObject == null)
            {
                m_CameraObject = new GameObject("CharacterPreviewCam");
                m_Camera = m_CameraObject.AddComponent<Camera>();
                m_Camera.orthographic = true;
                m_Camera.orthographicSize = Mathf.Max(MinOrthoSize, m_Config.previewOrthoSize);
                m_Camera.clearFlags = CameraClearFlags.SolidColor;
                m_Camera.backgroundColor = new Color(m_Config.previewBackgroundR, m_Config.previewBackgroundG,
                    m_Config.previewBackgroundB, m_Config.previewBackgroundA);
                m_Camera.cullingMask = ~0;
                m_Camera.targetTexture = m_Texture;
                m_Camera.nearClipPlane = 0.05f;
                m_Camera.farClipPlane = 50f;
                m_Camera.enabled = m_Rendering;
            }
            m_CameraObject.transform.SetParent(target, worldPositionStays: false);
            m_CameraObject.transform.localPosition = new Vector3(
                m_Config.previewCameraOffsetX, m_Config.previewCameraOffsetY, m_Config.previewCameraOffsetZ);
            m_CameraObject.transform.localRotation = Quaternion.Euler(m_Config.previewCameraPitchDeg, 0f, 0f);
        }

        /// <summary>Starts or stops rendering; the preview costs nothing while the window is closed.</summary>
        /// <param name="rendering">True while the window is open.</param>
        public void SetRendering(bool rendering)
        {
            m_Rendering = rendering;
            if (m_Camera != null)
            {
                m_Camera.enabled = rendering;
            }
        }

        /// <summary>Destroys camera and render texture.</summary>
        public void Dispose()
        {
            if (m_Camera != null)
            {
                m_Camera.targetTexture = null;
            }
            DestroyObject(m_CameraObject);
            m_CameraObject = null;
            m_Camera = null;
            if (m_Texture != null)
            {
                m_Texture.Release();
                DestroyObject(m_Texture);
                m_Texture = null;
            }
        }

        private static void DestroyObject(Object target)
        {
            if (target == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
