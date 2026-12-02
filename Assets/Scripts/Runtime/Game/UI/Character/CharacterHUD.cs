using System.Collections.Generic;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Progression;
using Riftstorm.Game.UI;
using Riftstorm.Game.Input;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// UIToolkit-HUD fuer das Charakter-Panel: equipment-Slots (12) plus
    /// Stats-Spalte (Phase 17C) und Progressions-Block (<see cref="CharacterStatsColumn"/>).
    /// Visualisiert <see cref="PlayerEquipment"/>, <see cref="UnitStats"/> und
    /// <see cref="PlayerProgression"/> des lokalen Spielers; Toggle via C-Taste.
    /// </summary>
    /// <remarks>
    /// Bindings spiegeln <see cref="Inventory.InventoryHUD"/>:
    /// das HUD lebt auf einem MonoBehaviour mit <c>UIDocument</c>; lokaler
    /// Spieler wird in <see cref="Update"/> nach-gebunden, sobald NGO ein
    /// <c>PlayerObject</c> geliefert hat. Die Slots (Klick, Ziehen, Tooltip)
    /// baut <see cref="CharacterEquipmentSlots"/>.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class CharacterHUD : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        // Konstanten / USS-Klassen
        // ---------------------------------------------------------------------

        private const string k_RootName = "character-hud-root";
        private const string k_PanelName = "character-panel";
        private const string NoStatsPlaceholder = "No character stats available.";

        // ---------------------------------------------------------------------
        // Felder
        // ---------------------------------------------------------------------

        private UIDocument m_Document;
        private CharacterConfig m_Config;

        private VisualElement m_Root;
        private VisualElement m_Panel;

        private CharacterEquipmentSlots m_Slots;

        private CharacterStatsColumn m_StatsColumn;
        private readonly StringBuilder m_StatsScratch = new(1024);

        private bool m_Visible;

        private PlayerEquipment m_BoundEquipment;
        private PlayerInventory m_BoundInventory; // nur fuer Item-Catalog-Lookups
        private UnitStats m_BoundStats;

        /// <summary>Aktuelle Waffen-/Offhand-Quelle. Wird für die Schadenszeilen
        /// (<see cref="CharacterStatsText"/>)
        /// und für automatisches Refresh bei <see cref="PlayerCombat.WeaponChanged"/>
        /// gebunden.</summary>
        private PlayerCombat m_BoundCombat;

        /// <summary>Verhindert Log-Spam in <see cref="TryBindLocalPlayer"/>: nur
        /// ein Diagnose-Eintrag pro PlayerObject-Instanz, sobald ein Bind-Versuch
        /// scheitert (typisch fehlende <see cref="UnitStats"/> am Prefab).</summary>
        private int m_LastDiagPlayerInstanceId;

        /// <summary>Geteiltes Tooltip-Overlay; eine Instanz fuer alle 12 Equip-Slots.</summary>
        private TooltipPanel m_Tooltip;

        // ---------------------------------------------------------------------
        // Character Preview (Paper-Doll via RenderTexture)
        // ---------------------------------------------------------------------

        /// <summary>UI-Element, das die Preview-RenderTexture im Panel anzeigt.</summary>
        private VisualElement m_PreviewElement;

        /// <summary>Off-Screen-Kamera, die den Spieler in <see cref="m_PreviewRT"/> rendert.</summary>
        private Camera m_PreviewCam;

        /// <summary>GameObject-Wrapper fuer <see cref="m_PreviewCam"/>, parent zum Spieler.</summary>
        private GameObject m_PreviewCamGO;

        /// <summary>RenderTexture, die als Background-Image des Preview-Elements dient.</summary>
        private RenderTexture m_PreviewRT;

        /// <summary>Aktuell verfolgter Spieler-Transform (parent der Preview-Cam).</summary>
        private Transform m_PreviewTarget;

        // ---------------------------------------------------------------------
        // Unity-Lifecycle
        // ---------------------------------------------------------------------

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = CharacterConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            ApplyVisibility(false);
            EscapeChain.Register(this, EscapeStep.CloseWindows, () => m_Visible, () => ApplyVisibility(false));
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);

            UnbindLocalPlayer();
            TeardownPreview();

            m_Root = null;
            m_Panel = null;
            m_Slots = null;
            m_StatsColumn = null;
            m_Tooltip = null;
        }

        /// <summary>Liefert den Equip-Slot unter einer Panel-Position, z. B. dem Ende einer Zieh-Geste; nur bei offenem Fenster.</summary>
        public bool TryGetSlotAt(Vector2 panelPosition, out EquipSlot slot)
        {
            slot = EquipSlot.None;
            return m_Visible && m_Slots != null && m_Slots.TryGetSlotAt(panelPosition, out slot);
        }

        private void TeardownPreview()
        {
            if (m_PreviewCam != null)
            {
                m_PreviewCam.targetTexture = null;
            }
            if (m_PreviewCamGO != null)
            {
                // DestroyImmediate nur im Edit-Mode noetig; Runtime nutzt Destroy.
                if (Application.isPlaying)
                {
                    Destroy(m_PreviewCamGO);
                }
                else
                {
                    DestroyImmediate(m_PreviewCamGO);
                }
                m_PreviewCamGO = null;
                m_PreviewCam = null;
            }
            if (m_PreviewRT != null)
            {
                m_PreviewRT.Release();
                if (Application.isPlaying)
                {
                    Destroy(m_PreviewRT);
                }
                else
                {
                    DestroyImmediate(m_PreviewRT);
                }
                m_PreviewRT = null;
            }
            m_PreviewElement = null;
            m_PreviewTarget = null;
        }

        private void Update()
        {
            if (GameInput.WasPressed(GameActions.ToggleCharacter))
            {
                ApplyVisibility(!m_Visible);
            }
            if (m_BoundEquipment == null)
            {
                TryBindLocalPlayer();
            }
            else if (m_BoundStats == null)
            {
                // Equipment/Inventory waren beim ersten Bind da, UnitStats noch
                // nicht (z. B. NetworkBehaviour spawned spaeter). Stats nachziehen,
                // ohne den Equipment-Bind anzufassen.
                TryBindStats();
            }
        }

        // ---------------------------------------------------------------------
        // Build
        // ---------------------------------------------------------------------

        private void BuildVisualTree()
        {
            VisualElement docRoot = m_Document.rootVisualElement;
            if (docRoot == null)
            {
                Debug.LogWarning("[CharacterHUD] UIDocument hat kein rootVisualElement.");
                return;
            }

            m_Root = new() { name = k_RootName };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0;
            m_Root.style.right = 0;
            m_Root.style.top = 0;
            m_Root.style.bottom = 0;
            m_Root.pickingMode = PickingMode.Ignore;
            docRoot.Add(m_Root);

            m_Panel = new() { name = k_PanelName };
            m_Panel.style.position = Position.Absolute;
            m_Panel.style.left = m_Config.anchorLeft;
            m_Panel.style.bottom = m_Config.anchorBottom;
            m_Panel.style.width = m_Config.panelWidth;
            m_Panel.style.height = m_Config.panelHeight;

            Texture2D bg = CharacterConfigLoader.LoadTextureOrNull(m_Config.backgroundTexture);
            if (bg != null)
            {
                m_Panel.style.backgroundImage = new StyleBackground(bg);
            }
            m_Root.Add(m_Panel);

            BuildPreview();
            m_StatsColumn = new(m_Panel, m_Config, RefreshStats);

            // Tooltip-Overlay als letztes Kind, damit es per Z-Order ueber
            // Slots + Stats-Label liegt (gleiche Konvention wie ActionBarHUD).
            m_Tooltip = new(m_Root);
            m_Slots = new(m_Panel, m_Root, m_Config, m_Tooltip);
        }

        private void BuildPreview()
        {
            if (!m_Config.previewEnabled || m_Config.previewWidth <= 0 || m_Config.previewHeight <= 0)
            {
                return;
            }

            m_PreviewElement = new() { name = "character-preview" };
            m_PreviewElement.style.position = Position.Absolute;
            m_PreviewElement.style.left = m_Config.previewLeft;
            m_PreviewElement.style.top = m_Config.previewTop;
            m_PreviewElement.style.width = m_Config.previewWidth;
            m_PreviewElement.style.height = m_Config.previewHeight;
            m_PreviewElement.pickingMode = PickingMode.Ignore;
            m_Panel.Add(m_PreviewElement);

            int size = Mathf.Max(64, m_Config.previewTextureSize);
            m_PreviewRT = new(size, size, depth: 24, RenderTextureFormat.ARGB32)
            {
                name = "CharacterPreviewRT",
                antiAliasing = 2,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            m_PreviewRT.Create();
            m_PreviewElement.style.backgroundImage = Background.FromRenderTexture(m_PreviewRT);
        }

        // ---------------------------------------------------------------------
        // Local-Player-Binding
        // ---------------------------------------------------------------------

        private void TryBindLocalPlayer()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient)
            {
                return;
            }
            NetworkObject playerObj = nm.LocalClient?.PlayerObject;
            if (playerObj == null)
            {
                return;
            }

            PlayerEquipment equipment = playerObj.GetComponent<PlayerEquipment>()
                ?? playerObj.GetComponentInChildren<PlayerEquipment>();
            PlayerInventory inventory = playerObj.GetComponent<PlayerInventory>()
                ?? playerObj.GetComponentInChildren<PlayerInventory>();
            UnitStats stats = playerObj.GetComponent<UnitStats>()
                ?? playerObj.GetComponentInChildren<UnitStats>();

            // Diagnose: einmal pro PlayerObject loggen, was am Prefab fehlt.
            // Ohne Log waere ein leeres Stats-Label / nicht-bindendes Equipment
            // im Build kaum zu unterscheiden von "noch nicht gespawnt".
            int pid = playerObj.GetInstanceID();
            if (pid != m_LastDiagPlayerInstanceId && (equipment == null || inventory == null || stats == null))
            {
                m_LastDiagPlayerInstanceId = pid;
                Debug.LogWarning(
                    $"[CharacterHUD] Bind incomplete on '{playerObj.name}': "
                    + $"PlayerEquipment={(equipment != null ? "ok" : "MISSING")}, "
                    + $"PlayerInventory={(inventory != null ? "ok" : "MISSING")}, "
                    + $"UnitStats={(stats != null ? "ok" : "MISSING")}.");
            }

            if (equipment == null || inventory == null)
            {
                return;
            }

            m_BoundEquipment = equipment;
            m_BoundInventory = inventory;
            m_BoundStats = stats;

            m_BoundEquipment.EquipChanged += OnEquipChanged;
            if (m_BoundStats != null)
            {
                m_BoundStats.HpChanged += OnHpOrManaChanged;
                m_BoundStats.ManaChanged += OnHpOrManaChanged;
                m_BoundStats.ClientAurasChanged += OnAurasChanged;
            }

            // PlayerCombat bindet die aktuell ausgerüstete Waffe; über WeaponChanged
            // / OffhandChanged wird die DMG-Zeile bei jedem Waffenwechsel
            // (Console /weapon, Equip-Server-RPC, Loadout) neu gerendert.
            m_BoundCombat = playerObj.GetComponent<PlayerCombat>()
                ?? playerObj.GetComponentInChildren<PlayerCombat>();
            if (m_BoundCombat != null)
            {
                m_BoundCombat.WeaponChanged += OnWeaponOrOffhandChanged;
                m_BoundCombat.OffhandChanged += OnWeaponOrOffhandChanged;
                m_BoundCombat.RangedChanged += OnWeaponOrOffhandChanged;
            }

            // Preview-Kamera an den Spieler haengen, sobald der Player-Transform
            // verfuegbar ist; muss VOR ApplyVisibility(true) erfolgen, sonst
            // bleibt das Render-Target schwarz beim ersten Toggle.
            BindPreviewTarget(playerObj.transform);

            // Initiale Belegung: alle 12 Slots durchrendern + Stats-Snapshot.
            m_Slots?.Bind(playerObj, m_BoundEquipment);
            m_StatsColumn?.Bind(playerObj.GetComponent<PlayerProgression>());
            RefreshStats();
        }

        /// <summary>
        /// Erzeugt die Preview-Kamera lazy und parented sie an den Spieler.
        /// Kamera bleibt deaktiviert solange das Panel unsichtbar ist, damit
        /// kein Rendern pro Frame anfaellt.
        /// </summary>
        private void BindPreviewTarget(Transform target)
        {
            if (target == null || m_PreviewRT == null || !m_Config.previewEnabled)
            {
                return;
            }
            m_PreviewTarget = target;

            if (m_PreviewCamGO == null)
            {
                m_PreviewCamGO = new GameObject("CharacterPreviewCam");
                m_PreviewCam = m_PreviewCamGO.AddComponent<Camera>();
                m_PreviewCam.orthographic = true;
                m_PreviewCam.orthographicSize = Mathf.Max(0.1f, m_Config.previewOrthoSize);
                m_PreviewCam.clearFlags = CameraClearFlags.SolidColor;
                m_PreviewCam.backgroundColor = new Color(
                    m_Config.previewBackgroundR,
                    m_Config.previewBackgroundG,
                    m_Config.previewBackgroundB,
                    m_Config.previewBackgroundA);
                m_PreviewCam.cullingMask = ~0;
                m_PreviewCam.targetTexture = m_PreviewRT;
                m_PreviewCam.nearClipPlane = 0.05f;
                m_PreviewCam.farClipPlane = 50f;
                m_PreviewCam.enabled = m_Visible;
            }

            // Cam an den Spieler haengen, damit sie automatisch mitlaeuft.
            // Local-Offset + Pitch konfigurierbar via JSON.
            m_PreviewCamGO.transform.SetParent(target, worldPositionStays: false);
            m_PreviewCamGO.transform.localPosition = new Vector3(
                m_Config.previewCameraOffsetX,
                m_Config.previewCameraOffsetY,
                m_Config.previewCameraOffsetZ);
            m_PreviewCamGO.transform.localRotation = Quaternion.Euler(m_Config.previewCameraPitchDeg, 0f, 0f);
        }

        private void UnbindLocalPlayer()
        {
            m_StatsColumn?.Unbind();
            m_Slots?.Bind(null, null);
            if (m_BoundEquipment != null)
            {
                m_BoundEquipment.EquipChanged -= OnEquipChanged;
                m_BoundEquipment = null;
            }
            if (m_BoundStats != null)
            {
                m_BoundStats.HpChanged -= OnHpOrManaChanged;
                m_BoundStats.ManaChanged -= OnHpOrManaChanged;
                m_BoundStats.ClientAurasChanged -= OnAurasChanged;
                m_BoundStats = null;
            }
            if (m_BoundCombat != null)
            {
                m_BoundCombat.WeaponChanged -= OnWeaponOrOffhandChanged;
                m_BoundCombat.OffhandChanged -= OnWeaponOrOffhandChanged;
                m_BoundCombat.RangedChanged -= OnWeaponOrOffhandChanged;
                m_BoundCombat = null;
            }
            m_BoundInventory = null;
        }

        /// <summary>Late-Bind fuer <see cref="UnitStats"/> falls die Komponente
        /// erst nach Equipment/Inventory verfuegbar wird (z. B. NetworkBehaviour
        /// spawnt verzoegert oder sitzt auf einem Child-GameObject das spaeter
        /// aktiviert wird).</summary>
        private void TryBindStats()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient)
            {
                return;
            }
            NetworkObject playerObj = nm.LocalClient?.PlayerObject;
            if (playerObj == null)
            {
                return;
            }
            UnitStats stats = playerObj.GetComponent<UnitStats>()
                ?? playerObj.GetComponentInChildren<UnitStats>();
            if (stats == null)
            {
                return;
            }

            m_BoundStats = stats;
            m_BoundStats.HpChanged += OnHpOrManaChanged;
            m_BoundStats.ManaChanged += OnHpOrManaChanged;
            m_BoundStats.ClientAurasChanged += OnAurasChanged;
            RefreshStats();
            Debug.Log($"[CharacterHUD] UnitStats late-bound on '{playerObj.name}'.");
        }

        // ---------------------------------------------------------------------
        // Render
        // ---------------------------------------------------------------------

        private void OnEquipChanged(EquipSlot slot, int templateId)
        {
            m_Slots?.Render(slot, templateId);
            // Gear-Recompute kann Stats anpassen (Armor, WeaponDamage, ...).
            RefreshStats();
        }

        // ---------------------------------------------------------------------
        // Stats (Phase 17C)
        // ---------------------------------------------------------------------

        private void OnHpOrManaChanged(int previous, int current) => RefreshStats();

        /// <summary>Refresh-Trigger sobald die replizierten Auren des lokalen
        /// Spielers wechseln (Buff/Debuff startet, stackt oder laeuft ab). Event-
        /// getrieben \u2014 kein Polling \u2014 damit die WoW-artige Stat-Faerbung live
        /// mitlaeuft, solange ein Debuff wie Infected Wound aktiv ist.</summary>
        private void OnAurasChanged() => RefreshStats();

        /// <summary>Refresh-Trigger fuer den DMG-Block bei Waffen-/Offhand-Wechsel.
        /// Payload (oldId/newId) wird hier nicht gebraucht — die Zeile liest die
        /// aktuelle <see cref="PlayerCombat.CurrentWeapon"/>-Definition direkt.</summary>
        private void OnWeaponOrOffhandChanged(string previous, string current) => RefreshStats();

        private void RefreshStats()
        {
            if (m_StatsColumn == null)
            {
                return;
            }
            if (m_BoundStats == null)
            {
                // Ohne UnitStats am Prefab waere das Panel leer und sichtbar kaputt; der
                // Platzhalter deckt sich mit der Diagnose im Bind-Pfad (TryBindLocalPlayer).
                m_StatsColumn.ShowPlaceholder(NoStatsPlaceholder);
                return;
            }

            // Level und Primaerattribute zeigt CharacterStatsColumn; Kopf und Bloecke baut CharacterStatsText.
            string head = CharacterStatsText.BuildVitals(m_BoundStats, m_StatsScratch);
            string groups = CharacterStatsText.BuildGroups(m_BoundStats, m_BoundCombat, m_StatsScratch);
            m_StatsColumn.Show(m_BoundStats, head, groups);
        }

        // ---------------------------------------------------------------------
        // Sichtbarkeit
        // ---------------------------------------------------------------------

        private void ApplyVisibility(bool visible)
        {
            m_Visible = visible;
            if (m_Panel != null)
            {
                m_Panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
            // Preview-Kamera nur rendern wenn sichtbar — spart GPU-Last.
            if (m_PreviewCam != null)
            {
                m_PreviewCam.enabled = visible;
            }
            // Bei jedem Sichtbar-Werden Stats frischziehen, falls Werte still
            // (ohne Event) gewandert sind.
            if (visible)
            {
                RefreshStats();
            }
            else
            {
                m_Slots?.HideTooltip();
            }
        }
    }
}
