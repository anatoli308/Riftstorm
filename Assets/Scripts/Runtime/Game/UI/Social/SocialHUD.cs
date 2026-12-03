using Riftstorm.Game.Input;
using Riftstorm.Game.Player;
using Riftstorm.Game.Social;
using Riftstorm.Game.UI.Pvp;
using Riftstorm.Game.World;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Social
{
    /// <summary>
    /// The social window of the local player (<see cref="GameActions.ToggleSocial"/>, default O):
    /// who is online on this server. While it is open it asks the server for the roster
    /// (<see cref="PlayerIdentity.RequestRoster"/>) on opening and every few seconds, and a player
    /// who logged in with an account also sees the count of all servers
    /// (<see cref="GlobalPopulation"/>). It closes on Escape and its close button.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class SocialHUD : MonoBehaviour
    {
        private const string RootName = "social-hud-root";
        private const string PanelName = "social-panel";
        private const float BindIntervalSeconds = 1f;
        // Etwas mehr als das Limit des Servers, damit Laufzeitschwankungen keine Anfrage verfallen lassen.
        private const float MinRequestSpacingSeconds = (float)RosterRequestGate.MinIntervalSeconds + 0.25f;

        private UIDocument m_Document;
        private SocialWindowConfig m_Config;
        private VisualElement m_Root;
        private HudWindowFrame m_Frame;
        private SocialWindowView m_View;
        private GlobalPopulation m_Population;

        private PlayerIdentity m_Identity;
        private bool m_HasRoster;
        private float m_NextBindTime;
        private float m_NextRosterTime;
        private float m_NextGlobalTime;
        private float m_LastRequestTime = float.NegativeInfinity;

        /// <summary>True while the social window is on screen.</summary>
        public bool IsOpen => m_Frame != null && m_Frame.Visible;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = SocialWindowConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            m_Population = GlobalPopulation.OfAccountService();
            m_Population.Changed += OnPopulationChanged;
            EscapeChain.Register(this, EscapeStep.CloseWindows, () => IsOpen, Close);
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            UnbindLocalPlayer();
            if (m_Population != null)
            {
                m_Population.Changed -= OnPopulationChanged;
                m_Population.Clear();
                m_Population = null;
            }
            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Frame = null;
            m_View = null;
        }

        private void Update()
        {
            if (m_View == null)
            {
                return;
            }
            if (GameInput.WasPressed(GameActions.ToggleSocial))
            {
                SetOpen(!IsOpen);
            }
            TrackLocalPlayer();
            if (!IsOpen)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (m_Identity != null && now >= m_NextRosterTime)
            {
                m_LastRequestTime = now;
                m_NextRosterTime = now + Mathf.Max(m_Config.refreshSeconds, MinRequestSpacingSeconds);
                m_Identity.RequestRoster();
            }
            if (now >= m_NextGlobalTime)
            {
                m_NextGlobalTime = now + Mathf.Max(m_Config.globalRefreshSeconds, MinRequestSpacingSeconds);
                RefreshGlobalCount();
            }
        }

        private void BuildVisualTree()
        {
            VisualElement documentRoot = m_Document.rootVisualElement;
            if (documentRoot == null)
            {
                Debug.LogWarning("[SocialHUD] UIDocument hat kein rootVisualElement.");
                return;
            }
            m_Root = new VisualElement { name = RootName };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0f;
            m_Root.style.right = 0f;
            m_Root.style.top = 0f;
            m_Root.style.bottom = 0f;
            m_Root.pickingMode = PickingMode.Ignore;
            documentRoot.Add(m_Root);

            m_Frame = new HudWindowFrame(m_Root, PanelName, SocialHudText.Title, m_Config.window, Close);
            m_Frame.Root.style.left = m_Config.anchorLeft;
            m_Frame.Root.style.top = m_Config.anchorTop;
            m_View = new SocialWindowView(m_Frame.Content, m_Config, PvpMarkerStyle.Skull, MapNames.Find);
        }

        /// <summary>Opening asks at once, but never sooner after the last request than the server answers.</summary>
        private void SetOpen(bool open)
        {
            if (open == IsOpen)
            {
                return;
            }
            m_Frame.SetVisible(open);
            if (!open)
            {
                return;
            }
            if (!m_HasRoster)
            {
                m_View.ShowLoading();
            }
            m_NextRosterTime = m_LastRequestTime + MinRequestSpacingSeconds;
            m_NextGlobalTime = 0f;
        }

        private void Close() => SetOpen(false);

        private void TrackLocalPlayer()
        {
            if (m_Identity != null)
            {
                return;
            }
            if (!ReferenceEquals(m_Identity, null))
            {
                // Das Spielerobjekt ist weg (Trennung): die alte Liste gilt nicht mehr.
                UnbindLocalPlayer();
            }
            if (Time.unscaledTime < m_NextBindTime)
            {
                return;
            }
            m_NextBindTime = Time.unscaledTime + BindIntervalSeconds;
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject player = network != null && network.IsClient ? network.LocalClient?.PlayerObject : null;
            if (player != null && player.TryGetComponent(out PlayerIdentity identity))
            {
                m_Identity = identity;
                m_Identity.RosterReceived += OnRosterReceived;
            }
        }

        private void UnbindLocalPlayer()
        {
            if (!ReferenceEquals(m_Identity, null))
            {
                m_Identity.RosterReceived -= OnRosterReceived;
            }
            m_Identity = null;
            m_HasRoster = false;
            m_View?.ShowLoading();
        }

        private void OnRosterReceived(RosterMessage roster)
        {
            m_HasRoster = true;
            m_View?.Show(roster);
        }

        /// <summary>Only a player who logged in with an account uses the account service; a guest sees no global count.</summary>
        private void RefreshGlobalCount()
        {
            if (IsAccountLogin())
            {
                m_Population.Refresh();
            }
            else
            {
                m_Population.Clear();
            }
        }

        private static bool IsAccountLogin()
        {
            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            ConnectionManager connection = entry != null ? entry.ConnectionManager : null;
            return connection != null && connection.PendingLogin.IsAccount;
        }

        private void OnPopulationChanged()
        {
            if (m_View == null)
            {
                return;
            }
            if (m_Population.HasCount)
            {
                m_View.SetGlobalCount(m_Population.Online);
            }
            else
            {
                m_View.ClearGlobalCount();
            }
        }
    }
}
