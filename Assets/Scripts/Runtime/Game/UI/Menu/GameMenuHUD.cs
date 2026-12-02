using Riftstorm.Game.Input;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Menu
{
    /// <summary>
    /// In-game menu: Resume, Options, Key Bindings, Leave Game and, in a standalone build, Quit to
    /// Desktop. It owns the key behind Escape (<see cref="GameActions.Menu"/>) and runs the
    /// <see cref="EscapeChain"/> on it; the menu opens when nothing else took the press. While it is
    /// open a full-screen layer takes every pointer press (<see cref="HudPointerProbe"/>) and the
    /// menu context of <see cref="GameInput"/> silences the game keys. The game itself keeps running.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameMenuHUD : MonoBehaviour
    {
        private enum Page
        {
            Closed,
            Main,
            Options,
            KeyBindings,
        }

        private UIDocument m_Document;
        private GameMenuConfig m_Config;

        private VisualElement m_Overlay;
        private VisualElement m_MainPanel;
        private OptionsPage m_Options;
        private KeyBindingsPage m_KeyBindings;
        private MenuConfirmDialog m_Confirm;
        private Page m_Page = Page.Closed;

        /// <summary>True while the menu or one of its pages is on screen.</summary>
        public bool IsOpen => m_Page != Page.Closed;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = GameMenuConfigLoader.Load();
        }

        private void OnEnable()
        {
            if (!BuildVisualTree())
            {
                return;
            }
            Show(Page.Closed);
            GameInput.Bindings.Changed += m_KeyBindings.Refresh;
            EscapeChain.Register(this, EscapeStep.CloseMenu, () => IsOpen, Back);
            EscapeChain.Register(this, EscapeStep.OpenMenu, () => true, () => Show(Page.Main));
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            if (m_KeyBindings != null)
            {
                GameInput.Bindings.Changed -= m_KeyBindings.Refresh;
                m_KeyBindings.EndCapture();
            }
            GameInput.SetMenuOpen(this, false);
            m_Overlay?.RemoveFromHierarchy();
            m_Overlay = null;
            m_MainPanel = null;
            m_Options = null;
            m_KeyBindings = null;
            m_Confirm = null;
            m_Page = Page.Closed;
        }

        private void Update()
        {
            if (m_KeyBindings == null)
            {
                return;
            }
            if (m_KeyBindings.IsCapturing)
            {
                m_KeyBindings.Update();
                return;
            }
            if (GameInput.WasPressed(GameActions.Menu))
            {
                EscapeChain.Run();
            }
            if (m_Page == Page.KeyBindings)
            {
                m_KeyBindings.Update();
            }
        }

        /// <summary>One step back: an open question closes, a page returns to the menu, the menu closes.</summary>
        private void Back()
        {
            if (m_Confirm.IsOpen)
            {
                m_Confirm.Close();
            }
            else
            {
                Show(m_Page == Page.Main ? Page.Closed : Page.Main);
            }
        }

        private void Show(Page page)
        {
            m_KeyBindings.EndCapture();
            m_Confirm.Close();
            m_Page = page;
            m_Overlay.style.display = page == Page.Closed ? DisplayStyle.None : DisplayStyle.Flex;
            m_MainPanel.style.display = page == Page.Main ? DisplayStyle.Flex : DisplayStyle.None;
            m_Options.Panel.style.display = page == Page.Options ? DisplayStyle.Flex : DisplayStyle.None;
            m_KeyBindings.Panel.style.display = page == Page.KeyBindings ? DisplayStyle.Flex : DisplayStyle.None;
            if (page == Page.Options)
            {
                m_Options.Refresh();
            }
            GameInput.SetMenuOpen(this, page != Page.Closed);
        }

        private bool BuildVisualTree()
        {
            VisualElement documentRoot = m_Document.rootVisualElement;
            if (documentRoot == null)
            {
                Debug.LogWarning("[GameMenuHUD] UIDocument hat kein rootVisualElement.");
                return false;
            }
            documentRoot.pickingMode = PickingMode.Ignore;

            // Vollflaechig und klickbar: solange das Menue offen ist, erreicht kein Klick die Welt oder das HUD darunter.
            m_Overlay = new VisualElement { name = "game-menu-overlay" };
            m_Overlay.style.position = Position.Absolute;
            m_Overlay.style.left = 0f;
            m_Overlay.style.right = 0f;
            m_Overlay.style.top = 0f;
            m_Overlay.style.bottom = 0f;
            m_Overlay.style.alignItems = Align.Center;
            m_Overlay.style.justifyContent = Justify.Center;
            m_Overlay.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, m_Config.dimOpacity));
            documentRoot.Add(m_Overlay);

            m_MainPanel = BuildMainPanel();
            m_Overlay.Add(m_MainPanel);
            m_Options = new OptionsPage(m_Config, () => Show(Page.Main));
            m_Overlay.Add(m_Options.Panel);
            m_Confirm = new MenuConfirmDialog(m_Overlay, m_Config);
            m_KeyBindings = new KeyBindingsPage(m_Config, m_Confirm, () => Show(Page.Main));
            // Vor dem Dialog einhaengen, damit die Frage ueber der Seite liegt.
            m_Overlay.Insert(m_Overlay.IndexOf(m_Options.Panel) + 1, m_KeyBindings.Panel);
            return true;
        }

        private VisualElement BuildMainPanel()
        {
            VisualElement panel = GameMenuWidgets.BuildPanel("game-menu-main", "Game Menu", m_Config.mainWidth, m_Config);
            AddMainButton(panel, "game-menu-resume", "Resume", () => Show(Page.Closed));
            AddMainButton(panel, "game-menu-options", "Options", () => Show(Page.Options));
            AddMainButton(panel, "game-menu-keybindings", "Key Bindings", () => Show(Page.KeyBindings));
            AddMainButton(panel, "game-menu-leave", "Leave Game",
                () => m_Confirm.Show("Leave the game?", "Leave", LeaveGame));
            if (CanQuitToDesktop)
            {
                AddMainButton(panel, "game-menu-quit", "Quit to Desktop",
                    () => m_Confirm.Show("Quit to the desktop?", "Quit", Application.Quit));
            }
            return panel;
        }

        private void AddMainButton(VisualElement panel, string name, string text, System.Action onClick)
        {
            float width = m_Config.mainWidth - 2f * m_Config.padding;
            Label button = GameMenuWidgets.BuildButton(name, text, width, m_Config.mainButtonHeight, m_Config.buttonFontSize, onClick);
            button.style.marginBottom = m_Config.mainButtonSpacing;
            panel.Add(button);
        }

        /// <summary>Quitting only makes sense in a standalone player: a browser tab and the editor stay open.</summary>
        private static bool CanQuitToDesktop
        {
            get
            {
#if UNITY_STANDALONE && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Disconnects through the connection manager; the entry point then loads the start screen.</summary>
        private void LeaveGame()
        {
            Show(Page.Closed);
            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            if (entry == null || entry.ConnectionManager == null)
            {
                Debug.LogError("[GameMenuHUD] ApplicationEntryPoint or ConnectionManager not available; cannot leave the game.");
                return;
            }
            entry.ConnectionManager.RequestShutdown();
        }
    }
}
