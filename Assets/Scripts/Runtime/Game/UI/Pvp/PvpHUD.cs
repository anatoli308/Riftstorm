using Riftstorm.Game.Input;
using Riftstorm.Game.Pvp;
using Riftstorm.Game.UI.Menu;
using Riftstorm.Gameplay.Pvp;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Pvp
{
    /// <summary>
    /// PvP on the HUD of the local player: the PvP window (<see cref="GameActions.TogglePvp"/>,
    /// default H), the menu at the player frame and the question before hardcore is switched on.
    /// Everything shown comes from the local <see cref="PlayerPvp"/>; the switches send requests
    /// and the server's refusals appear in the cast-failed toast.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class PvpHUD : MonoBehaviour
    {
        private const float SlowTickSeconds = 1f;
        private const int LeftButton = 0;
        private const int RightButton = 1;

        private UIDocument m_Document;
        private HudConfig m_Config;

        private VisualElement m_Root;
        private PvpPanelView m_Panel;
        private PvpContextMenu m_Menu;
        private MenuConfirmDialog m_Confirm;

        private PlayerPvp m_Pvp;
        private VisualElement m_PlayerFrame;
        private float m_NextSlowTick;

        /// <summary>True while the PvP window is on screen.</summary>
        public bool IsPanelOpen => m_Panel != null && m_Panel.IsOpen;

        private bool AnythingOpen => m_Panel != null && (m_Panel.IsOpen || m_Menu.IsOpen || m_Confirm.IsOpen);

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = HudConfigLoader.Load();
        }

        private void OnEnable()
        {
            VisualElement documentRoot = m_Document.rootVisualElement;
            if (documentRoot == null)
            {
                Debug.LogWarning("[PvpHUD] UIDocument hat kein rootVisualElement.");
                return;
            }
            documentRoot.pickingMode = PickingMode.Ignore;
            m_Root = new VisualElement { name = "pvp-hud-root" };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0f;
            m_Root.style.right = 0f;
            m_Root.style.top = 0f;
            m_Root.style.bottom = 0f;
            m_Root.pickingMode = PickingMode.Ignore;
            documentRoot.Add(m_Root);

            m_Panel = new PvpPanelView(m_Root, m_Config, TogglePvp, ToggleHardcore);
            m_Menu = new PvpContextMenu(m_Root, m_Config, TogglePvp, ToggleHardcore, () => m_Panel.SetOpen(true));
            m_Confirm = new MenuConfirmDialog(m_Root, GameMenuConfigLoader.Load());
            EscapeChain.Register(this, EscapeStep.CloseWindows, () => AnythingOpen, CloseTopmost);
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            if (m_PlayerFrame != null)
            {
                m_PlayerFrame.UnregisterCallback<PointerDownEvent>(OnPlayerFramePressed);
                m_PlayerFrame = null;
            }
            if (m_Panel != null)
            {
                m_Panel.SetOpen(false);
                m_Panel.Bind(null);
            }
            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Panel = null;
            m_Menu = null;
            m_Confirm = null;
            m_Pvp = null;
        }

        private void Update()
        {
            if (m_Panel == null)
            {
                return;
            }
            if (GameInput.WasPressed(GameActions.TogglePvp))
            {
                m_Panel.SetOpen(!m_Panel.IsOpen);
            }
            if (Time.unscaledTime < m_NextSlowTick)
            {
                return;
            }
            m_NextSlowTick = Time.unscaledTime + SlowTickSeconds;
            if (m_Pvp == null)
            {
                TryBindLocalPlayer();
            }
            if (m_PlayerFrame == null)
            {
                TryHookPlayerFrame();
            }
            if (m_Panel.IsOpen)
            {
                m_Panel.RefreshStatus();
            }
        }

        private void TryBindLocalPlayer()
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.IsClient ? manager.LocalClient?.PlayerObject : null;
            if (player != null && player.TryGetComponent(out PlayerPvp pvp))
            {
                m_Pvp = pvp;
                m_Panel.Bind(pvp);
            }
        }

        /// <summary>A press on the player frame opens the menu; the frame takes the press, so it does not act in the world.</summary>
        private void TryHookPlayerFrame()
        {
            PlayerFrameUI frame = FindFirstObjectByType<PlayerFrameUI>();
            if (frame == null || frame.Frame == null)
            {
                return;
            }
            m_PlayerFrame = frame.Frame;
            m_PlayerFrame.RegisterCallback<PointerDownEvent>(OnPlayerFramePressed);
        }

        private void OnPlayerFramePressed(PointerDownEvent evt)
        {
            if ((evt.button != LeftButton && evt.button != RightButton) || m_Pvp == null)
            {
                return;
            }
            Rect frame = m_PlayerFrame.worldBound;
            Vector2 position = m_Root.WorldToLocal(new Vector2(frame.xMin + m_Config.hpBarInset, frame.yMax));
            m_Menu.Open(position, m_Pvp.IsPvpEnabled, IsHardcoreActive);
            evt.StopPropagation();
        }

        private bool IsHardcoreActive => m_Pvp != null && m_Pvp.IsHardcoreEnabled && m_Pvp.HardcoreEndsAt <= 0.0;

        private void TogglePvp()
        {
            if (m_Pvp != null)
            {
                m_Pvp.RequestSetPvp(!m_Pvp.IsPvpEnabled);
            }
        }

        /// <summary>Off at once; on only after the question, unless hardcore still runs and only its pending end is cancelled.</summary>
        private void ToggleHardcore()
        {
            if (m_Pvp == null)
            {
                return;
            }
            if (IsHardcoreActive)
            {
                m_Pvp.RequestSetHardcore(false);
            }
            else if (m_Pvp.IsHardcoreEnabled)
            {
                m_Pvp.RequestSetHardcore(true);
            }
            else
            {
                m_Confirm.Show(PvpHudText.HardcoreConfirmation(PvpSettings.Current), "Enable", ConfirmHardcore);
            }
        }

        private void ConfirmHardcore()
        {
            if (m_Pvp != null)
            {
                m_Pvp.RequestSetHardcore(true);
            }
        }

        private void CloseTopmost()
        {
            if (m_Confirm.IsOpen)
            {
                m_Confirm.Close();
            }
            else if (m_Menu.IsOpen)
            {
                m_Menu.Close();
            }
            else
            {
                m_Panel.SetOpen(false);
            }
        }
    }
}
