using System;
using Riftstorm.Core.Content;
using Riftstorm.Core.Settings;
using Riftstorm.Management.FontManagement;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using Riftstorm.Gameplay.Progression;
using Riftstorm.Gameplay.Pvp;
using Riftstorm.Management.SoundManagement;
using Riftstorm.Management.TextureManagement;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Unity.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using ConnectionEvent = Tolik.Riftstorm.Runtime.ConnectionManagement.ConnectionEvent;

namespace Tolik.Riftstorm.Runtime.ApplicationLifecycle
{
    /// <summary>
    /// Persistent entry point for the application lifecycle. Lives in the Boot scene as a
    /// singleton with DontDestroyOnLoad, registers pure services in the ServiceLocator, listens
    /// to <see cref="ConnectionManager"/> events, and drives the scene-flow:
    /// <list type="bullet">
    ///   <item><b>Server build</b> → StartServer, on success NetworkManager.SceneManager loads <c>Game</c>.</item>
    ///   <item><b>Client build</b> → load <c>Metagame</c>, wait for user to connect; NGO scene sync hands the client over to <c>Game</c>.</item>
    /// </list>
    /// </summary>
    [MultiplayerRoleRestricted]
    public class ApplicationEntryPoint : MonoBehaviour
    {
        const string k_MetagameSceneName = "Metagame";
        const string k_GameSceneName = "Game";

        public static ApplicationEntryPoint Singleton { get; private set; }

        [SerializeField]
        ConnectionManager m_ConnectionManager;
        public ConnectionManager ConnectionManager => m_ConnectionManager;

        [SerializeField, Tooltip("UI-Fonts aus Assets/Art/fonts. Lookup per Asset-Name aus StreamingAssets/interface/ui_fonts.json.")]
        Font[] m_UIFonts;

        WeaponCatalogLoader m_WeaponLoader;
        OffhandCatalogLoader m_OffhandLoader;
        SpellAnimationCatalogLoader m_SpellAnimationLoader;
        SpellVisualKitMappingCatalogLoader m_SpellVisualMappingLoader;
        SpellVisualKitDefinitionCatalogLoader m_SpellVisualKitLoader;
        ParticleSystemCatalogLoader m_ParticleCatalogLoader;
        TextureManager m_TextureManager;
        SoundManager m_SoundManager;

        void Awake()
        {
            if (Singleton != null && Singleton != this)
            {
                Destroy(gameObject);
                return;
            }

            Singleton = this;
            DontDestroyOnLoad(gameObject);

            RegisterPureServices();
            if (RuntimeContent.IsReady)
            {
                BeginContentLoads();
            }

            if (m_ConnectionManager == null)
            {
                Debug.LogError("[ApplicationEntryPoint] ConnectionManager reference is missing in the Boot scene.");
                return;
            }

            m_ConnectionManager.EventManager.AddListener<ConnectionEvent>(OnConnectionEvent);
        }

        void OnDestroy()
        {
            if (m_ConnectionManager != null)
            {
                m_ConnectionManager.EventManager.RemoveListener<ConnectionEvent>(OnConnectionEvent);
            }

            ServiceLocator.ClearAll();
            RuntimeContent.Clear();
        }

        [RuntimeInitializeOnLoadMethod]
        static void OnApplicationStarted()
        {
            if (Singleton == null)
            {
                // Happens during PlayMode tests / scenes without the Boot scene loaded.
                return;
            }

            Singleton.StartWhenContentIsReady();
        }

        /// <summary>
        /// Starts the scene-flow once content is ready. With a file system that is already
        /// the case; in the browser the synchronously read content is downloaded first.
        /// </summary>
        async void StartWhenContentIsReady()
        {
            try
            {
                if (!RuntimeContent.IsReady)
                {
                    await RuntimeContent.PreloadAsync(IsBootContent, destroyCancellationToken);
                    BeginContentLoads();
                    RuntimeContent.MarkReady();
                }
                InitializeNetworkLogic();
                await RuntimeContent.PreloadAsync(IsBackgroundContent, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Entry point was destroyed while content was still downloading.
            }
        }

        /// <summary>
        /// Files that synchronous loaders read: the catalog tables (<c>_*.json</c>), the
        /// UI configs, the combat tuning, the PvP settings, the progression data, the map list with the parallax
        /// layers, MUGEN stat sidecars, the particle atlas and the UI/icon textures.
        /// </summary>
        static bool IsBootContent(string relativePath)
        {
            string fileName = relativePath.Substring(relativePath.LastIndexOf('/') + 1);
            return relativePath.StartsWith("interface/", StringComparison.OrdinalIgnoreCase)
                || relativePath.Equals("maps/maps.json", StringComparison.OrdinalIgnoreCase)
                || relativePath.Equals("maps/parallax.json", StringComparison.OrdinalIgnoreCase)
                || relativePath.Equals(CombatTuningLoader.RelativePath, StringComparison.OrdinalIgnoreCase)
                || relativePath.Equals(PvpSettingsLoader.RelativePath, StringComparison.OrdinalIgnoreCase)
                || relativePath.Equals(ArmorModelCatalog.RelativePath, StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith(ProgressionLoader.SubFolder + "/", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("Art/interface/", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("Art/item_icons/", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("Art/spell_icons/", StringComparison.OrdinalIgnoreCase)
                || relativePath.Equals("particles/particles.png", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".stats.json", StringComparison.OrdinalIgnoreCase)
                || (fileName.StartsWith("_", StringComparison.Ordinal)
                    && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Spell frame textures, power sheets and parallax images: too many to block the start, fetched while the client is already usable.</summary>
        static bool IsBackgroundContent(string relativePath)
        {
            return relativePath.StartsWith("Art/spells/", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("Art/spells2/", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("Art/powers/", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("Art/misc/parallax/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Registers pure services (no MonoBehaviour) in the <see cref="ServiceLocator"/>.
        /// No I/O happens here; <see cref="BeginContentLoads"/> starts it once the content is reachable.
        /// </summary>
        void RegisterPureServices()
        {
            // Lokale Steuerungs- und Anzeige-Einstellungen (PlayerPrefs); Settings-View schreibt, Input und Kamera lesen.
            ServiceLocator.Register(new ControlSettings());
            ServiceLocator.Register(new DisplaySettings());

            m_WeaponLoader = new WeaponCatalogLoader();
            ServiceLocator.Register(m_WeaponLoader);

            m_OffhandLoader = new OffhandCatalogLoader();
            ServiceLocator.Register(m_OffhandLoader);

            // Spell-Animations-Bibliothek (StreamingAssets/spells/animations/*.json).
            // Sprite-Sheet-Definitionen; per Name (= Dateistem) gelookupt.
            m_SpellAnimationLoader = new SpellAnimationCatalogLoader();
            ServiceLocator.Register(m_SpellAnimationLoader);

            // Source-Port der Visual-Pipeline (2 Tabellen, mirror der DB):
            //   _visuals.json      → spell_visual_kit  (per Spell-Entry → Kit-IDs)
            //   _visual_kits.json  → spell_visual      (Kit-Definitionen)
            // Resolver (SpellVisualResolver) baut daraus zur Laufzeit das
            // 3-Phasen-Modell (Casting → Travel → Impact + Aura) fuer den
            // bestehenden WorldSpellAnimation-Player.
            m_SpellVisualMappingLoader = new SpellVisualKitMappingCatalogLoader();
            ServiceLocator.Register(m_SpellVisualMappingLoader);

            m_SpellVisualKitLoader = new SpellVisualKitDefinitionCatalogLoader();
            ServiceLocator.Register(m_SpellVisualKitLoader);

            // Partikelsystem-Katalog (StreamingAssets/particles/_particles.json).
            // Source-Port der .psi-Definitionen; vom Client-Visual-Pfad
            // (PlayerCombat.TryTriggerCasterParticles) per Name aus dem Visual-Kit
            // (psystem-Feld) gelookupt und via CasterParticleSpawner instanziiert.
            m_ParticleCatalogLoader = new ParticleSystemCatalogLoader();
            ServiceLocator.Register(m_ParticleCatalogLoader);

            // Indexiert Art rekursiv mit Keys ohne Extension (z. B. "interface/unit_frame").
            // Texturen werden erst beim ersten GetTexture(key) lazy dekodiert.
            m_TextureManager = new TextureManager();
            ServiceLocator.Register(m_TextureManager);

            // Resolver für den Gameplay-seitigen Sprite-Cache injizieren. So bleibt
            // Riftstorm.Gameplay frei von Management-/ApplicationLifecycle-Refs.
            SpellSpriteCache.TextureResolver = m_TextureManager.GetTexture;

            // Indexiert Art/sounds und persistentDataPath/CustomSounds.
            // Keys sind Dateinamen inkl. Extension (matched _visual_kits.json -> "sound").
            // AudioClips werden beim ersten Abspielen asynchron geladen.
            m_SoundManager = new SoundManager();
            ServiceLocator.Register(m_SoundManager);

            // UI-Fonts: serialisierte Font-Assets aus Assets/Art/fonts. Die Rolle->Name-
            // Zuordnung kommt zur Laufzeit aus StreamingAssets/interface/ui_fonts.json
            // (UIFontConfigLoader).
            FontManager fontManager = new(m_UIFonts);
            ServiceLocator.Register(fontManager);

            // Resolver in den statischen UIFonts-Accessor injizieren. So bleibt
            // Riftstorm.Management frei von ApplicationLifecycle-Refs (Asmdef-Zyklus).
            UIFonts.FontResolver = fontManager.GetFont;
            Debug.Log($"[ApplicationEntryPoint] FontManager mit {fontManager.Count} Font(s) geladen.");
        }

        /// <summary>
        /// Indexes textures and sounds and kicks off the async catalog preloads without
        /// blocking; first consumers will await the same <c>LoadAsync</c> task.
        /// </summary>
        void BeginContentLoads()
        {
            m_TextureManager.Scan();
            m_SoundManager.Scan();

            _ = m_WeaponLoader.LoadAsync();
            _ = m_OffhandLoader.LoadAsync();
            _ = m_SpellAnimationLoader.LoadAsync();
            _ = m_SpellVisualMappingLoader.LoadAsync();
            _ = m_SpellVisualKitLoader.LoadAsync();
            _ = m_ParticleCatalogLoader.LoadAsync();
        }

        /// <summary>
        /// Reads multiplayer role + CLI args and drives the initial scene-flow.
        /// </summary>
        void InitializeNetworkLogic()
        {
            CommandLineArgumentsParser cli = new();
            ushort port = (ushort)cli.Port;

            switch (MultiplayerRolesManager.ActiveMultiplayerRoleMask)
            {
                case MultiplayerRoleFlags.Server:
                    Application.targetFrameRate = cli.TargetFramerate;
                    QualitySettings.vSyncCount = 0;
                    Debug.Log($"[ApplicationEntryPoint] Server starting on {cli.ListenAddress}:{port} @ {cli.TargetFramerate} Hz.");
                    m_ConnectionManager.StartServer(cli.ListenAddress, port);
                    break;

                case MultiplayerRoleFlags.Client:
                    // The editor keeps a server frame limit from an earlier run; uncapped rendering only heats weak GPUs.
                    Application.targetFrameRate = -1;
                    QualitySettings.vSyncCount = 1;
                    Debug.Log("[ApplicationEntryPoint] Client mode — loading Metagame scene.");
                    SceneManager.LoadScene(k_MetagameSceneName);
                    break;

                case MultiplayerRoleFlags.ClientAndServer:
                    // Host mode not supported in dedicated-server setups
                    Debug.LogWarning("[ApplicationEntryPoint] ClientAndServer role is not officially supported.");
                    break;
            }
        }

        void OnConnectionEvent(ConnectionEvent evt)
        {
            if (MultiplayerRolesManager.ActiveMultiplayerRoleMask == MultiplayerRoleFlags.Server)
            {
                HandleServerConnectionEvent(evt);
            }
            else
            {
                HandleClientConnectionEvent(evt);
            }
        }

        void HandleServerConnectionEvent(ConnectionEvent evt)
        {
            switch (evt.status)
            {
                case ConnectStatus.Success:
                    // Server is listening — load the game scene through NGO so connecting clients sync automatically.
                    Debug.Log("[ApplicationEntryPoint] Server up. Loading Game scene via NGO SceneManager.");
                    NetworkManager.Singleton.SceneManager.LoadScene(k_GameSceneName, LoadSceneMode.Single);
                    break;

                case ConnectStatus.StartServerFailed:
                case ConnectStatus.ServerEndedSession:
                case ConnectStatus.GenericDisconnect:
                    Debug.LogWarning($"[ApplicationEntryPoint] Server terminated ({evt.status}). Quitting.");
                    Quit();
                    break;
            }
        }

        void HandleClientConnectionEvent(ConnectionEvent evt)
        {
            switch (evt.status)
            {
                case ConnectStatus.GenericDisconnect:
                case ConnectStatus.UserRequestedDisconnect:
                case ConnectStatus.ServerEndedSession:
                case ConnectStatus.StartClientFailed:
                    Debug.Log($"[ApplicationEntryPoint] Client disconnected ({evt.status}). Returning to Metagame.");
                    SceneManager.LoadScene(k_MetagameSceneName);
                    break;
            }
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
