using System.Threading;
using Riftstorm.Game.Combat.CombatStates;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using Riftstorm.Management.SoundManagement;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Tolik.Riftstorm.Runtime.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
[DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCombatVisuals))]
    /// <summary>
    /// Autoritative Combat-Statemachine pro Spieler.
    ///
    /// <para>
    /// Owner-Client: hat KEIN eigenes Attack-Binding mehr. Angriffe werden
    /// ausschliesslich vom <see cref="MobaCommandController"/> via
    /// <see cref="TryRequestAutoAttack"/> ausgeloest (LoL-Style: RMB auf Gegner
    /// laeuft in Waffenreichweite und greift dort automatisch an). LMB ist reine
    /// Selektion und wird von <see cref="PlayerTargetingInput"/> abgewickelt.
    /// </para>
    /// <para>
    /// Server: validiert jeden Cast (<see cref="SpellCaster"/>) und fuehrt ihn ueber die
    /// Spell-Pipeline aus. Der Auto-Attack ist der Basis-Spell 81 bzw. 82 mit eigenem
    /// Swing-Timer (<see cref="AutoAttackCadence"/>); eine getrennte Angriffs-Logik gibt es nicht.
    /// </para>
    /// <para>
    /// Visuals laufen lokal pro Client über <see cref="PlayerCombatVisuals"/>. Die
    /// Statemachine selbst ist input-getrieben, nicht polling-getrieben (vgl.
    /// Projektregeln: No Polling, No Coroutines).
    /// </para>
    /// </summary>
    [RequireComponent(typeof(UnitStats))]
    [RequireComponent(typeof(TargetSelection))]
    [RequireComponent(typeof(PlayerMovement))]
    [RequireComponent(typeof(MobaCommandController))]
    [RequireComponent(typeof(UnitCombatVisuals))]
    public sealed partial class PlayerCombat : NetworkStateMachine<PlayerCombatState, PlayerCombat>
    {
        // -------------------------------------------------------------------------
        // Inspector
        // -------------------------------------------------------------------------

        [SerializeField] private PlayerCombatVisuals m_Visuals;
        [SerializeField] private PlayerInputController m_Input;
        [SerializeField] private PlayerTargetingInput m_Targeting;
        [SerializeField] private TargetSelection m_TargetSelection;
        [SerializeField] private UnitStats m_Stats;
        [SerializeField] private PlayerMovement m_Movement;
        [SerializeField] private MobaCommandController m_MoveCommands;

        [Header("Respawn")]
        [Tooltip("Sekunden zwischen Tod und automatischem Respawn am initialen Spawn-Punkt.")]
        [SerializeField] private float m_RespawnDelaySeconds = 5f;

        // -------------------------------------------------------------------------
        // Netzwerk-State
        // -------------------------------------------------------------------------

        /// <summary>Server-autoritative Waffe (FixedString, damit es in NetworkVariable passt).</summary>
        private readonly NetworkVariable<FixedString64Bytes> m_CurrentWeaponId = new(
            default,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>Server-autoritative Offhand. Leer = kein Offhand.</summary>
        private readonly NetworkVariable<FixedString64Bytes> m_CurrentOffhandId = new(
            default,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>
        /// Server-autoritative Ranged-Waffe (Bow/Crossbow/Gun). Leer = kein
        /// Bogen ausgeruestet — Ranged-Spells (required_equipment=12) werden
        /// dann von <c>SpellCaster.CheckEquipment</c> mit
        /// <c>CastResult.NoRangedWeapon</c> abgelehnt.
        /// </summary>
        private readonly NetworkVariable<FixedString64Bytes> m_CurrentRangedId = new(
            default,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>
        /// Server-autoritativer Auto-Attack-Modus: <c>false</c> = Melee
        /// (Main-Hand, Entry 81 "Melee Swing"), <c>true</c> = Ranged (Bogen-Slot,
        /// Entry 82 "Ranged Attack"). Owner togglet per <see cref="RequestToggleWeaponMode"/>;
        /// der Server gated den Wechsel darauf, dass tatsaechlich eine Ranged-Waffe
        /// ausgeruestet ist (sonst bleibt der Modus zwingend Melee). Jeder Peer
        /// liest den Wert, damit der Owner-lokale Follow-Stop-Radius
        /// (<see cref="CurrentWeaponRangeCells"/>) zum aktiven Auto-Attack passt.
        /// </summary>
        private readonly NetworkVariable<bool> m_RangedModeActive = new(
            false,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        // -------------------------------------------------------------------------
        // Equip-Lese-API (fuer PlayerEquipmentVisuals, HUD, Range-Indicator)
        // -------------------------------------------------------------------------

        /// <summary>Aktuell ausgeruestete Waffe (Id aus <c>combat/weapons.json</c>). Leer = unbewaffnet.</summary>
        public string CurrentWeaponId => m_CurrentWeaponId.Value.ToString();

        /// <summary>Aktuell ausgeruestete Offhand (Id aus <c>combat/offhand_items.json</c>). Leer = keine Offhand.</summary>
        public string CurrentOffhandId => m_CurrentOffhandId.Value.ToString();

        /// <summary>Aktuell ausgeruestete Ranged-Waffe (Id aus <c>combat/weapons.json</c>). Leer = kein Bogen.</summary>
        public string CurrentRangedId => m_CurrentRangedId.Value.ToString();

        /// <summary>
        /// True, wenn der Ranged-Auto-Attack-Modus aktiv UND ein Bogen ausgeruestet
        /// ist. Wird vom HUD genutzt, um Melee/Ranged-Indikator zu rendern. Ohne
        /// ausgeruesteten Bogen ist das Ergebnis immer <c>false</c> (Auto-Fallback
        /// auf Melee), auch wenn das NetworkVariable noch <c>true</c> stehen sollte.
        /// </summary>
        public bool IsRangedModeActive => m_RangedModeActive.Value && ResolveRangedWeapon() != null;

        /// <summary>
        /// Feuert auf jedem Peer (Server + alle Clients), sobald die
        /// server-autoritative Waffe sich aendert. Payload: <c>(oldId, newId)</c>,
        /// beide leer wenn ungesetzt. Wird vom <see cref="PlayerEquipmentVisuals"/>
        /// abonniert, um den FLARE-MainHand-Layer-Atlas zu tauschen.
        /// </summary>
        public event System.Action<string, string> WeaponChanged;

        /// <summary>
        /// Feuert auf jedem Peer, sobald die server-autoritative Offhand sich
        /// aendert. Payload: <c>(oldId, newId)</c>; leerer <c>newId</c> bedeutet
        /// Offhand wurde geleert (Unequip oder Verdraengung durch TwoHanded-Waffe).
        /// </summary>
        public event System.Action<string, string> OffhandChanged;

        /// <summary>
        /// Feuert auf jedem Peer, sobald die server-autoritative Ranged-Waffe
        /// sich aendert. Payload: <c>(oldId, newId)</c>; leerer <c>newId</c>
        /// bedeutet der Ranged-Slot wurde geleert (Unequip oder weil das Item
        /// keine Ranged-Waffe ist).
        /// </summary>
        public event System.Action<string, string> RangedChanged;

        /// <summary>
        /// Feuert auf jedem Peer, sobald der Auto-Attack-Modus (Melee/Ranged)
        /// sich aendert. Payload: <c>true</c> = Ranged aktiv. Wird vom HUD
        /// abonniert, um den Melee/Ranged-Indikator umzuschalten.
        /// </summary>
        public event System.Action<bool> WeaponModeChanged;

        // -------------------------------------------------------------------------
        // States (öffentlich lesbar, damit States gegenseitig referenzieren können)
        // -------------------------------------------------------------------------

        public PlayerCombatIdleState IdleState { get; private set; }
        public PlayerCombatCastingState CastingState { get; private set; }
        public PlayerCombatDeadState DeadState { get; private set; }

        // -------------------------------------------------------------------------
        // Caches
        // -------------------------------------------------------------------------

        private WeaponCatalogLoader m_WeaponCatalogLoader;
        private OffhandCatalogLoader m_OffhandCatalogLoader;
        private SpellVisualKitMappingCatalogLoader m_VisualKitMappingLoader;
        private SpellVisualKitDefinitionCatalogLoader m_VisualKitDefinitionLoader;
        private SpellAnimationCatalogLoader m_AnimationCatalogLoader;
        private ParticleSystemCatalogLoader m_ParticleCatalogLoader;
        private SoundManager m_SoundManager;

        /// <summary>
        /// Client-lokales Handle auf die aktuell laufenden Cast-Particles
        /// (gespawnt in <see cref="TryTriggerCasterParticles"/>). Wird in
        /// <see cref="EndCastClientRpc"/> gestoppt, damit endlose PSystems
        /// (<c>lifetime = -1</c>, z. B. casting_shadow / casting_holy) nicht
        /// bis zum harten 8s-Cap am Boden weiter glitzern.
        /// </summary>
        private GameObject m_ActiveCasterParticles;

        /// <summary>Server-only: initiale Welt-Position bei Spawn, dorthin wird respawnt.</summary>
        private Vector3 m_ServerSpawnPosition;
        private Vector3 m_FacingDirection = Vector3.down;

        /// <summary>Gameplay facing in XY without rotating the layered character sprites.</summary>
        public Vector3 FacingDirection => m_FacingDirection;

        /// <summary>Updates gameplay facing from XY movement without rotating character visuals.</summary>
        internal void SetFacingDirection(Vector3 direction)
        {
            direction.z = 0f;
            if (direction.sqrMagnitude > 0.000001f) { m_FacingDirection = direction.normalized; }
        }

        /// <summary>Sets the authoritative respawn anchor when the world scene becomes available.</summary>
        public void ServerSetRespawnPosition(Vector3 position)
        {
            if (IsServer) { m_ServerSpawnPosition = position; }
        }

        /// <summary>Server-only: bricht den laufenden Respawn-Timer ab, wenn das Objekt despawnt.</summary>
        private CancellationTokenSource m_RespawnCts;

        // -------------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------------

        private void Awake()
        {
            if (m_Visuals == null)
            {
                m_Visuals = GetComponent<PlayerCombatVisuals>();
            }
            if (m_Input == null)
            {
                m_Input = GetComponentInParent<PlayerInputController>();
            }
            if (m_Stats == null)
            {
                m_Stats = GetComponent<UnitStats>();
            }
            if (m_TargetSelection == null)
            {
                m_TargetSelection = GetComponent<TargetSelection>();
            }
            if (m_Movement == null)
            {
                m_Movement = GetComponent<PlayerMovement>();
            }
            if (m_MoveCommands == null)
            {
                m_MoveCommands = GetComponent<MobaCommandController>();
            }
            if (m_Targeting == null)
            {
                m_Targeting = GetComponentInChildren<PlayerTargetingInput>(includeInactive: true);
                if (m_Targeting == null)
                {
                    m_Targeting = GetComponentInParent<PlayerTargetingInput>();
                }
            }

            IdleState = new PlayerCombatIdleState();
            CastingState = new PlayerCombatCastingState();
            DeadState = new PlayerCombatDeadState();

            InitializeStates(new PlayerCombatState[] { IdleState, CastingState, DeadState }, IdleState);

            // Audio-Bridge fuer SpellVisualSpawner registrieren (Gameplay-
            // Assembly darf SoundManager/ServiceLocator nicht direkt sehen).
            SpellVisualAudioHook.SoundPlayer ??= PlaySpellVisualSound;
        }

        /// <summary>
        /// Player fuer <see cref="SpellVisualAudioHook.SoundPlayer"/>. Spielt
        /// einen Sound-Dateinamen (inkl. Extension) ueber den
        /// <see cref="SoundManager"/> an einer Weltposition. No-Op wenn der Manager
        /// noch nicht im ServiceLocator registriert ist.
        /// </summary>
        private void PlaySpellVisualSound(string fileName, Vector3 position)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return;
            }
            m_SoundManager ??= ServiceLocator.Get<SoundManager>();
            m_SoundManager?.PlayAtPoint(fileName, position);
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            // Owner-Client hat KEIN eigenes Attack-Binding (LoL-Style): Angriffe
            // kommen ausschliesslich aus MobaCommandController.TryRequestAutoAttack.

            // Waffen kommen nur aus PlayerEquipment (Startausruestung der Klasse); ohne Waffe gilt "unarmed".

            // Jeder Peer haengt sich an die Equip-NetworkVariables und leitet
            // Aenderungen als Plain-string-Events weiter — Source-treu trennt das
            // Equip-Daten (NetVar) von Equip-Visuals (PlayerEquipmentVisuals) und
            // erspart der UI direkten NetVar-Zugriff.
            m_CurrentWeaponId.OnValueChanged += OnNetWeaponChanged;
            m_CurrentOffhandId.OnValueChanged += OnNetOffhandChanged;
            // Der Spawn-Wert kam auf Clients ohne Aenderungs-Event an.
            InvalidateResolvedOffhand();
            m_CurrentRangedId.OnValueChanged += OnNetRangedChanged;
            m_RangedModeActive.OnValueChanged += OnNetWeaponModeChanged;

            // Server abonniert das Todes-Event, um State-Wechsel + Client-Fanout der
            // Death-Animation auszulösen (Source-treu: kein Polling, eventbasiert).
            if (IsServer && m_Stats != null)
            {
                m_Stats.OnServerDied += OnServerDied;
            }

            // Jeder Peer (Server + Clients) abonniert das Damage-Fanout-Event, um die
            // Hit-Reaction-Anim lokal zu spielen — UnitStats sendet das via ClientRpc
            // auf allen Maschinen, der Filter auf 'amount > 0' verhindert, dass
            // Miss/Dodge/Parry/Resist/Immune/Absorb eine Treffer-Anim auslösen.
            if (m_Stats != null)
            {
                m_Stats.ClientDamageReceived += OnClientDamageReceived;
            }

            // Server merkt sich den initialen Spawn-Punkt für späteren Respawn-Teleport.
            if (IsServer)
            {
                m_ServerSpawnPosition = transform.position;
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_CurrentWeaponId.OnValueChanged -= OnNetWeaponChanged;
            m_CurrentOffhandId.OnValueChanged -= OnNetOffhandChanged;
            m_CurrentRangedId.OnValueChanged -= OnNetRangedChanged;
            m_RangedModeActive.OnValueChanged -= OnNetWeaponModeChanged;

            if (IsServer && m_Stats != null)
            {
                m_Stats.OnServerDied -= OnServerDied;
            }
            if (m_Stats != null)
            {
                m_Stats.ClientDamageReceived -= OnClientDamageReceived;
            }
            CancelRespawnTimer();
            base.OnNetworkDespawn();
        }

        private void OnNetWeaponChanged(FixedString64Bytes oldValue, FixedString64Bytes newValue)
        {
            WeaponChanged?.Invoke(oldValue.ToString(), newValue.ToString());
        }

        private void OnNetOffhandChanged(FixedString64Bytes oldValue, FixedString64Bytes newValue)
        {
            InvalidateResolvedOffhand();
            OffhandChanged?.Invoke(oldValue.ToString(), newValue.ToString());
        }

        private void OnNetRangedChanged(FixedString64Bytes oldValue, FixedString64Bytes newValue)
        {
            // Server-Safety: wird der Bogen-Slot geleert, faellt der Auto-Attack-
            // Modus zwingend auf Melee zurueck — sonst stuende der Modus auf Ranged,
            // waehrend der Auto-Attack mangels Bogen ohnehin Melee castet.
            if (IsServer && newValue.Length == 0 && m_RangedModeActive.Value)
            {
                m_RangedModeActive.Value = false;
            }
            RangedChanged?.Invoke(oldValue.ToString(), newValue.ToString());
        }

        private void OnNetWeaponModeChanged(bool oldValue, bool newValue)
        {
            WeaponModeChanged?.Invoke(newValue);
        }

        // -------------------------------------------------------------------------
        // Bewegungs-Gate (von <see cref="Movement.PlayerMovement"/> server-seitig konsultiert)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Server-Sicht: <c>true</c>, sobald der Combat-State Bewegung verbietet
        /// (während eines Casts, der den Caster festhält, oder nach dem Tod). Wird von
        /// <see cref="PlayerMovement.SubmitCommandServerRpc"/> autoritativ
        /// genutzt, um Move-Inputs zu verwerfen. Ein Cast, den Bewegung abbricht
        /// (<see cref="CastInterruptRules.InterruptedByMovement"/>), endet dort vorher.
        /// </summary>
        public bool IsServerMovementLocked =>
            IsServer && (m_CurrentState == DeadState || (m_CurrentState == CastingState && CastingState.LocksMovement));

        /// <summary>
        /// Server-Sicht: <c>true</c>, wenn der Spieler aktuell im
        /// <see cref="CastingState"/> ist. Wird vom <see cref="PlayerMovement"/>
        /// genutzt, um beim ersten Move-Command des Owners w&#228;hrend eines Casts
        /// zu entscheiden, ob der Cast abbricht oder den Spieler festh&#228;lt.
        /// </summary>
        public bool IsServerCasting => IsServer && m_CurrentState == CastingState;

        /// <summary>
        /// Server-Sicht: das aktuell gecastete <see cref="SpellTemplate"/>, oder
        /// <c>null</c>, wenn der Spieler nicht im <see cref="CastingState"/> ist.
        /// Liefert dem <see cref="PlayerMovement"/> und den Cast-Interrupts in
        /// <see cref="UnitStats"/> den Spell, dessen Flags entscheiden.
        /// </summary>
        public SpellTemplate CurrentCastSpell =>
            IsServer && m_CurrentState == CastingState ? CastingState.CurrentSpell : null;

        // -------------------------------------------------------------------------
        // CastBar-Events (Owner-only, gefeuert aus den CastBar-ClientRpcs)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Owner-Event: feuert auf dem Owner-Client, sobald der Server einen
        /// Cast-Time-Spell startet. Payload: <c>spellEntry</c> + Dauer in Sekunden.
        /// Wird vom HUD (<see cref="UI.CastBarHUD"/>) abonniert.
        /// </summary>
        public event System.Action<int, float> OwnerCastStarted;

        /// <summary>
        /// Owner-Event: feuert auf dem Owner-Client, sobald ein laufender Cast
        /// beendet wird. <c>completed = true</c> bei erfolgreichem Abschluss,
        /// <c>false</c> bei Unterbrechung (Bewegung, Tod, expliziter Cancel).
        /// </summary>
        public event System.Action<bool> OwnerCastEnded;

        /// <summary>
        /// Owner-Event: feuert auf dem Owner-Client, sobald der Server einen
        /// Cast-Wunsch ablehnt (OnCooldown, OutOfRange, NotEnoughMana,
        /// TargetFriendly, CasterCasting, ...). Payload: numerischer
        /// <see cref="CastResult"/>-Code &#8212; die UI mapped ihn ueber
        /// <see cref="CastResultStrings.Get"/> auf einen sichtbaren String
        /// (analog FLARE <c>CombatMessenger</c>). Nicht fuer <see cref="CastResult.Success"/>.
        /// </summary>
        public event System.Action<CastResult> OwnerCastFailed;

        /// <summary>
        /// Owner-Vorhersage: <c>true</c>, solange ein angefragter oder laufender Cast den
        /// Spieler festhält (<see cref="CastInterruptRules.HoldsCasterInPlace"/>). Der
        /// <see cref="PlayerMovement"/> sagt dann keine Bewegung vorher, deckungsgleich mit dem
        /// Server, der die Eingabe während eines solchen Casts verwirft.
        /// </summary>
        public bool IsOwnerHeldByCast => m_OwnerPrediction.HoldsMovement(Time.unscaledTime);

        private OwnerCastPrediction m_OwnerPrediction;

        /// <summary>
        /// Spell-Entry der Basis-Melee-Auto-Attack (<c>Melee Swing</c>) aus
        /// <c>spells/_templates.json</c>. Der Rechtsklick-Auto-Attack castet diesen
        /// Spell statt einer eigenen Hitscan-Logik, damit Swing-Timer, Cast-Pose (Swing)
        /// und Schadensaufloesung ueber die regulaere Spell-Pipeline laufen.
        /// </summary>
        private const int k_MeleeAutoAttackSpell = 81;

        /// <summary>
        /// Spell-Entry der Basis-Ranged-Auto-Attack (<c>Ranged Attack</c>) aus
        /// <c>spells/_templates.json</c>. Wird im Ranged-Modus statt
        /// <see cref="k_MeleeAutoAttackSpell"/> gecastet; loest Swing-Timer, Shoot-Pose und
        /// die Bogen-Cast-Visuals (RequiredEquipment 12) ueber die Spell-Pipeline aus.
        /// </summary>
        private const int k_RangedAutoAttackSpell = 82;

    }
}
