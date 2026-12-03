using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Player;
using Riftstorm.Game.Progression;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// UIToolkit-HUD fuer das Charakter-Fenster: Fensterrahmen (<see cref="HudWindowFrame"/>),
    /// links die Paper-Doll (<see cref="CharacterPaperDoll"/>: Name, Vorschau, Equipment-Slots,
    /// Erfahrung), rechts die Stats-Spalte (<see cref="CharacterStatsColumn"/>).
    /// Visualisiert <see cref="PlayerEquipment"/>, <see cref="UnitStats"/> und
    /// <see cref="PlayerProgression"/> des lokalen Spielers; Toggle via C-Taste.
    /// </summary>
    /// <remarks>
    /// Der lokale Spieler wird in <see cref="Update"/> nach-gebunden, sobald NGO ein
    /// <c>PlayerObject</c> geliefert hat.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class CharacterHUD : MonoBehaviour
    {
        private const string k_RootName = "character-hud-root";
        private const string k_PanelName = "character-panel";
        private const string k_Title = "Character";
        private const string NoStatsPlaceholder = "No character stats available.";

        private UIDocument m_Document;
        private CharacterConfig m_Config;

        private VisualElement m_Root;
        private HudWindowFrame m_Frame;
        private CharacterPaperDoll m_Doll;
        private CharacterStatsColumn m_StatsColumn;
        private readonly StringBuilder m_StatsScratch = new(1024);

        private PlayerEquipment m_BoundEquipment;
        private UnitStats m_BoundStats;
        private PlayerIdentity m_BoundIdentity;

        /// <summary>Aktuelle Waffen-/Offhand-Quelle fuer die Schadenszeilen (<see cref="CharacterStatsText"/>).</summary>
        private PlayerCombat m_BoundCombat;

        /// <summary>Verhindert Log-Spam in <see cref="TryBindLocalPlayer"/>: ein Diagnose-Eintrag pro PlayerObject.</summary>
        private int m_LastDiagPlayerInstanceId;

        /// <summary>Geteiltes Tooltip-Overlay; eine Instanz fuer alle 12 Equip-Slots.</summary>
        private TooltipPanel m_Tooltip;

        private bool Visible => m_Frame != null && m_Frame.Visible;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = CharacterConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            ApplyVisibility(false);
            EscapeChain.Register(this, EscapeStep.CloseWindows, () => Visible, () => ApplyVisibility(false));
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            UnbindLocalPlayer();
            m_Doll?.Dispose();

            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Frame = null;
            m_Doll = null;
            m_StatsColumn = null;
            m_Tooltip = null;
        }

        /// <summary>Liefert den Equip-Slot unter einer Panel-Position, z. B. dem Ende einer Zieh-Geste; nur bei offenem Fenster.</summary>
        public bool TryGetSlotAt(Vector2 panelPosition, out EquipSlot slot)
        {
            slot = EquipSlot.None;
            return Visible && m_Doll != null && m_Doll.Slots.TryGetSlotAt(panelPosition, out slot);
        }

        private void Update()
        {
            if (GameInput.WasPressed(GameActions.ToggleCharacter))
            {
                ApplyVisibility(!Visible);
            }
            if (m_BoundEquipment == null)
            {
                TryBindLocalPlayer();
            }
            else if (m_BoundStats == null)
            {
                // UnitStats kann nach Equipment/Inventory spawnen; nur die Stats nachziehen.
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

            m_Frame = new(m_Root, k_PanelName, k_Title, m_Config.window, () => ApplyVisibility(false));
            m_Frame.Root.style.left = m_Config.anchorLeft;
            m_Frame.Root.style.top = m_Config.anchorTop;

            // Tooltip nach dem Fenster, damit er darueber liegt.
            m_Tooltip = new(m_Root);

            VisualElement row = new() { name = "character-columns" };
            row.style.width = PaperDollLayout.Width(m_Config.slotSize, m_Config.slotColumnGap, m_Config.previewWidth)
                + m_Config.columnSpacing + m_Config.statsWidth;
            m_Frame.Content.Add(row);

            m_Doll = new(row, m_Root, m_Config, m_Tooltip);
            m_StatsColumn = new(row, m_Config, RefreshStats);
        }

        // ---------------------------------------------------------------------
        // Local-Player-Binding
        // ---------------------------------------------------------------------

        private void TryBindLocalPlayer()
        {
            if (m_Doll == null || !TryGetLocalPlayer(out NetworkObject playerObj))
            {
                return;
            }
            PlayerEquipment equipment = playerObj.GetComponent<PlayerEquipment>()
                ?? playerObj.GetComponentInChildren<PlayerEquipment>();
            UnitStats stats = FindStats(playerObj);

            // Einmal pro PlayerObject loggen, was am Prefab fehlt; sonst saehe ein leeres Fenster wie "noch nicht gespawnt" aus.
            int pid = playerObj.GetInstanceID();
            if (pid != m_LastDiagPlayerInstanceId && (equipment == null || stats == null))
            {
                m_LastDiagPlayerInstanceId = pid;
                Debug.LogWarning(
                    $"[CharacterHUD] Bind incomplete on '{playerObj.name}': "
                    + $"PlayerEquipment={(equipment != null ? "ok" : "MISSING")}, "
                    + $"UnitStats={(stats != null ? "ok" : "MISSING")}.");
            }
            if (equipment == null)
            {
                return;
            }

            m_BoundEquipment = equipment;
            m_BoundEquipment.EquipChanged += OnEquipChanged;
            BindStats(stats);

            m_BoundIdentity = playerObj.GetComponent<PlayerIdentity>();
            if (m_BoundIdentity != null)
            {
                m_BoundIdentity.DisplayNameChanged += OnNameChanged;
            }

            // Waffenwechsel (Console /weapon, Equip, Loadout) aendert die Schadenszeilen.
            m_BoundCombat = playerObj.GetComponent<PlayerCombat>()
                ?? playerObj.GetComponentInChildren<PlayerCombat>();
            if (m_BoundCombat != null)
            {
                m_BoundCombat.WeaponChanged += OnWeaponOrOffhandChanged;
                m_BoundCombat.OffhandChanged += OnWeaponOrOffhandChanged;
                m_BoundCombat.RangedChanged += OnWeaponOrOffhandChanged;
            }

            m_Doll.Bind(playerObj, m_BoundEquipment);
            m_StatsColumn?.Bind(playerObj.GetComponent<PlayerProgression>());
            RefreshStats();
        }

        private void UnbindLocalPlayer()
        {
            m_StatsColumn?.Unbind();
            m_Doll?.Bind(null, null);
            if (m_BoundEquipment != null)
            {
                m_BoundEquipment.EquipChanged -= OnEquipChanged;
                m_BoundEquipment = null;
            }
            if (m_BoundStats != null)
            {
                m_BoundStats.HpChanged -= OnHpOrManaChanged;
                m_BoundStats.ManaChanged -= OnHpOrManaChanged;
                m_BoundStats.ClientAurasChanged -= RefreshStats;
                m_BoundStats = null;
            }
            if (m_BoundIdentity != null)
            {
                m_BoundIdentity.DisplayNameChanged -= OnNameChanged;
                m_BoundIdentity = null;
            }
            if (m_BoundCombat != null)
            {
                m_BoundCombat.WeaponChanged -= OnWeaponOrOffhandChanged;
                m_BoundCombat.OffhandChanged -= OnWeaponOrOffhandChanged;
                m_BoundCombat.RangedChanged -= OnWeaponOrOffhandChanged;
                m_BoundCombat = null;
            }
        }

        /// <summary>Late-Bind fuer <see cref="UnitStats"/>, falls die Komponente erst nach dem Equipment verfuegbar wird.</summary>
        private void TryBindStats()
        {
            if (!TryGetLocalPlayer(out NetworkObject playerObj))
            {
                return;
            }
            UnitStats stats = FindStats(playerObj);
            if (stats == null)
            {
                return;
            }
            BindStats(stats);
            RefreshStats();
            Debug.Log($"[CharacterHUD] UnitStats late-bound on '{playerObj.name}'.");
        }

        private void BindStats(UnitStats stats)
        {
            m_BoundStats = stats;
            if (m_BoundStats != null)
            {
                m_BoundStats.HpChanged += OnHpOrManaChanged;
                m_BoundStats.ManaChanged += OnHpOrManaChanged;
                m_BoundStats.ClientAurasChanged += RefreshStats;
            }
        }

        private static bool TryGetLocalPlayer(out NetworkObject playerObj)
        {
            NetworkManager nm = NetworkManager.Singleton;
            playerObj = nm != null && nm.IsClient ? nm.LocalClient?.PlayerObject : null;
            return playerObj != null;
        }

        private static UnitStats FindStats(NetworkObject playerObj)
        {
            return playerObj.GetComponent<UnitStats>() ?? playerObj.GetComponentInChildren<UnitStats>();
        }

        // ---------------------------------------------------------------------
        // Render
        // ---------------------------------------------------------------------

        private void OnEquipChanged(EquipSlot slot, int templateId)
        {
            m_Doll?.Slots.Render(slot, templateId);
            // Gear-Recompute kann Stats anpassen (Armor, WeaponDamage, ...).
            RefreshStats();
        }

        private void OnHpOrManaChanged(int previous, int current) => RefreshStats();

        private void OnNameChanged(string displayName) => RefreshStats();

        private void OnWeaponOrOffhandChanged(string previous, string current) => RefreshStats();

        /// <summary>Zieht Kopfzeilen, Attribute und Stat-Bloecke neu; ereignisgetrieben, kein Polling.</summary>
        private void RefreshStats()
        {
            if (m_StatsColumn == null || m_Doll == null)
            {
                return;
            }
            string characterName = m_BoundIdentity != null ? m_BoundIdentity.DisplayName : string.Empty;
            if (m_BoundStats == null)
            {
                // Ohne UnitStats waere das Fenster leer; der Platzhalter deckt sich mit der Diagnose im Bind-Pfad.
                m_Doll.ShowProgress(characterName, m_StatsColumn.Progression, 1);
                m_StatsColumn.ShowPlaceholder(NoStatsPlaceholder);
                return;
            }
            m_Doll.ShowProgress(characterName, m_StatsColumn.Progression, m_BoundStats.Level);
            string head = CharacterStatsText.BuildVitals(m_BoundStats, m_StatsScratch);
            string groups = CharacterStatsText.BuildGroups(m_BoundStats, m_BoundCombat, m_StatsScratch);
            m_StatsColumn.Show(m_BoundStats, head, groups);
        }

        // ---------------------------------------------------------------------
        // Sichtbarkeit
        // ---------------------------------------------------------------------

        private void ApplyVisibility(bool visible)
        {
            m_Frame?.SetVisible(visible);
            m_Doll?.SetVisible(visible);
            // Beim Oeffnen frischziehen, falls Werte ohne Event gewandert sind.
            if (visible)
            {
                RefreshStats();
            }
        }
    }
}
