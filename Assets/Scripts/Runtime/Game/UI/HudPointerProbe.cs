using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Answers whether the mouse lies on a HUD element that takes pointer input, so a press there
    /// does not also act in the world. The answer is picked from the UI Toolkit panels at the
    /// moment of the question: it has no hover state that could go stale when a window closes
    /// under the pointer, and it is already right inside an input callback, which runs before the
    /// panels dispatch their own pointer events. Elements with <see cref="PickingMode.Ignore"/>
    /// (full-screen anchors, tooltips, drag ghosts) and hidden elements never block.
    /// </summary>
    public static class HudPointerProbe
    {
        /// <summary>The document list is searched again after this time; scene changes search at once.</summary>
        private const float DocumentRefreshSeconds = 1f;

        private static readonly List<VisualElement> s_DocumentRoots = new();
        private static readonly List<IPanel> s_Panels = new();
        private static readonly List<VisualElement> s_Picked = new();
        private static float s_NextRefreshTime;
        private static int s_CachedFrame = -1;
        private static Vector2 s_CachedPosition;
        private static bool s_CachedResult;

        /// <summary>True while the mouse is over a HUD element that takes pointer input.</summary>
        public static bool IsPointerOverHud()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }
            Vector2 screen = mouse.position.ReadValue();
            int frame = Time.frameCount;
            if (frame != s_CachedFrame || screen != s_CachedPosition)
            {
                s_CachedFrame = frame;
                s_CachedPosition = screen;
                s_CachedResult = IsOverHud(screen);
            }
            return s_CachedResult;
        }

        /// <summary>
        /// The rule of the guard: an element under the pointer blocks the world unless it is the
        /// root of a panel or of a document, which only anchor the HUD on the screen.
        /// </summary>
        /// <param name="picked">Element the panel picked under the pointer; may be <c>null</c>.</param>
        /// <param name="panelRoot">Root of the panel that picked.</param>
        /// <param name="documentRoots">Root elements of the HUD documents.</param>
        public static bool Blocks(VisualElement picked, VisualElement panelRoot, IReadOnlyList<VisualElement> documentRoots)
        {
            if (picked == null || picked == panelRoot || picked.pickingMode == PickingMode.Ignore)
            {
                return false;
            }
            for (int index = 0; index < documentRoots.Count; index++)
            {
                if (documentRoots[index] == picked)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsOverHud(Vector2 screen)
        {
            if (Time.unscaledTime >= s_NextRefreshTime)
            {
                RefreshDocuments();
            }
            // Panel-Koordinaten zaehlen von oben, die Maus von unten.
            Vector2 flipped = new(screen.x, Screen.height - screen.y);
            s_Panels.Clear();
            for (int index = 0; index < s_DocumentRoots.Count; index++)
            {
                IPanel panel = s_DocumentRoots[index].panel;
                if (panel == null || s_Panels.Contains(panel))
                {
                    continue;
                }
                s_Panels.Add(panel);
                if (PanelBlocks(panel, flipped))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool PanelBlocks(IPanel panel, Vector2 flippedScreen)
        {
            s_Picked.Clear();
            panel.PickAll(RuntimePanelUtils.ScreenToPanel(panel, flippedScreen), s_Picked);
            for (int index = 0; index < s_Picked.Count; index++)
            {
                if (Blocks(s_Picked[index], panel.visualTree, s_DocumentRoots))
                {
                    return true;
                }
            }
            return false;
        }

        private static void RefreshDocuments()
        {
            s_NextRefreshTime = Time.unscaledTime + DocumentRefreshSeconds;
            s_DocumentRoots.Clear();
            UIDocument[] documents = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None);
            for (int index = 0; index < documents.Length; index++)
            {
                VisualElement root = documents[index].rootVisualElement;
                if (root != null)
                {
                    s_DocumentRoots.Add(root);
                }
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Invalidate();

        private static void OnSceneUnloaded(Scene scene) => Invalidate();

        private static void Invalidate()
        {
            s_NextRefreshTime = 0f;
            s_CachedFrame = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_DocumentRoots.Clear();
            s_Panels.Clear();
            s_Picked.Clear();
            Invalidate();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }
    }
}
