using Riftstorm.Core.Settings;
using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Bewegungsquelle des Owners. Je nach <see cref="ControlSettings.MovementScheme"/>
    /// liefert sie pro Frame einen normalisierten 2D-Move-Vektor aus W/A/S/D oder
    /// uebersetzt einen RMB-Klick (<see cref="PlayerInputController.MoveCommandPressed"/>)
    /// LoL-Style in einen persistenten Bewegungs-Intent (Move-to-Point). In beiden
    /// Schemata verfolgt ein RMB-Klick auf einen Gegner das Ziel (Follow-Target) und
    /// loest den Auto-Attack aus; im Tastatur-Schema bricht eine Bewegungstaste das ab.
    /// Teilt sich im Tastatur-Schema ein belegter Action-Bar-Slot die Tastenbelegung mit dem
    /// Befehl (Default: Maus-Slot und Befehl auf der rechten Maustaste), castet der Druck
    /// stattdessen dessen Spell (<see cref="PlayerSpellInput.TryCastCommandSlot"/>); im
    /// Maus-Schema gewinnt immer der Befehl.
    ///
    /// <para>
    /// <b>Architektur</b>: Owner-Client only. Klick → Maus-Raycast →
    /// trifft NetworkObject mit <see cref="UnitStats"/> (≠ self, lebendig) ⇒
    /// <see cref="CommandIntent.FollowTarget"/> + Lock-Request an Server.
    /// Trifft nur Boden ⇒ <see cref="CommandIntent.MoveToPoint"/>.
    /// Pro Frame wird ein XY-Delta zur Destination berechnet und in einen
    /// 2D-Vektor (x = world-X, y = world-Y) ueberfuehrt. <see cref="PlayerMovement"/>
    /// konsumiert das wie zuvor WASD und behaelt seine Prediction-/Reconciliation-
    /// Pipeline unveraendert.
    /// </para>
    /// <para>
    /// <b>Stop-Logik</b>: MoveToPoint → Stop bei <c>m_ArrivalRadius</c>.
    /// FollowTarget → Stop, sobald das Ziel in Waffenreichweite liegt (LoL:
    /// "in Reichweite, bleibe stehen und schlage zu"). Auto-Attack-Trigger lebt
    /// in <see cref="PlayerCombat"/> und wird separat verdrahtet — dieser
    /// Controller liefert nur die Bewegung.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobaCommandController : MonoBehaviour
    {
        private const float k_HeldMoveRepeatSeconds = 0.05f;
        private const float k_HeldMoveMinCursorDeltaPixels = 6f;

        /// <summary>So weit innerhalb der Waffenreichweite (Kartenzellen) stoppt der Follow.</summary>
        private const float k_FollowStopMarginCells = 0.25f;

        // -------------------------------------------------------------------------
        // Inspector
        // -------------------------------------------------------------------------

        [Header("Refs")]
        [SerializeField] private NetworkObject m_OwnerNetworkObject;
        [SerializeField] private PlayerInputController m_Input;
        [SerializeField] private TargetSelection m_TargetSelection;
        [SerializeField] private UnitStats m_SelfStats;
        [SerializeField] private PlayerCombat m_Combat;
        [Tooltip("Loadout des Spielers. Im Tastatur-Schema castet der Befehl den Slot mit derselben Tastenbelegung, " +
                 "statt ein Ziel zu verfolgen. Wird in Awake gesucht, falls leer.")]
        [SerializeField] private PlayerSpellInput m_SpellInput;
        [Tooltip("Optional. Bei Prefabs leer lassen — Unity erlaubt keine Scene-Camera-Referenz im Prefab. " +
                 "Bleibt das Feld leer, faellt der Code zur Laufzeit auf Camera.main zurueck.")]
        [SerializeField] private Camera m_Camera;

        [Header("Raycast")]
        [SerializeField] private float m_MaxRayDistance = 200f;
        [Tooltip("Layer, die der RMB-Raycast trifft. Boden + Unit-Layer einschliessen.")]
        [SerializeField] private LayerMask m_RaycastMask = ~0;

        [Header("Bewegung")]
        [Tooltip("Wie nah der Spieler an einen Move-to-Point heran muss, bevor er stoppt (Meter).")]
        [SerializeField] private float m_ArrivalRadius = 0.15f;
        [Tooltip("Stop-Distanz beim Follow-Target in Kartenzellen ALS FALLBACK. Wird nur verwendet, wenn keine Waffe " +
                 "aktiv ist oder PlayerCombat fehlt. Im Normalfall stoppt der Spieler knapp innerhalb der " +
                 "Auto-Attack-Reichweite.")]
        [SerializeField] private float m_FollowStopCells = 2f;

        // -------------------------------------------------------------------------
        // Intent
        // -------------------------------------------------------------------------

        /// <summary>Aktuelle Klick-Absicht. Treibt den per-Frame Move-Vektor.</summary>
        private enum CommandIntent
        {
            /// <summary>Kein aktives Move-Command — Spieler steht.</summary>
            Idle,
            /// <summary>Bewege zu <c>m_DestinationXY</c>, stoppe bei <c>m_ArrivalRadius</c>.</summary>
            MoveToPoint,
            /// <summary>Folge <c>m_FollowTargetId</c>, stoppe in Waffenreichweite.</summary>
            FollowTarget,
        }

        private CommandIntent m_Intent = CommandIntent.Idle;
        private Vector3 m_DestinationXY;
        private ulong m_FollowTargetId = TargetSelection.NoTarget;

        private bool m_SuppressHeldMoveUntilRelease;
        private bool m_WasMoveHeldLastFrame;
        private float m_NextHeldMoveTime;
        private Vector2 m_LastHeldMoveScreenPos;

        /// <summary>Reusable 2D picking buffer without click-time allocations.</summary>
        private readonly RaycastHit2D[] m_HitBuffer = new RaycastHit2D[16];

        private ControlSettings m_ControlSettings;

        /// <summary>True fuer W/A/S/D-Bewegung; auch der Default, wenn kein Settings-Service registriert ist.</summary>
        private bool UsesKeyboardMovement
        {
            get
            {
                m_ControlSettings ??= ServiceLocator.Get<ControlSettings>();
                return m_ControlSettings == null || m_ControlSettings.MovementScheme == MovementScheme.Keyboard;
            }
        }

        // -------------------------------------------------------------------------
        // Public Surface (identisch zur frueheren WASD-Schnittstelle)
        // -------------------------------------------------------------------------

        /// <summary>Aktueller normalisierter Bewegungsvektor (x = Welt-X, y = Welt-Y).</summary>
        public Vector2 MoveDirection { get; private set; }

        /// <summary>True, sobald ein Bewegungs-Intent aktiv Distanz liefert.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>Aktuelles Klick-Ziel (0 = keins). Owner-lokal, nicht repliziert.</summary>
        public ulong FollowTargetId => m_FollowTargetId;

        /// <summary>
        /// Bricht den aktuellen Bewegungs-Intent sofort ab und unterdrueckt
        /// weitere RMB-Hold-Updates, bis die Taste losgelassen wurde.
        /// </summary>
        public void InterruptMovementForCast()
        {
            ResetIntent();
            MoveDirection = Vector2.zero;
            IsMoving = false;
            m_SuppressHeldMoveUntilRelease = true;
        }

        /// <summary>
        /// Hebt die Cast-bedingte Hold-Sperre wieder auf. Wenn RMB weiterhin
        /// gehalten wird, wird der Move-Intent im naechsten Update frisch
        /// aufgebaut; wenn nicht, bleibt der Controller einfach idle.
        /// </summary>
        public void ResumeHeldMovementAfterCast()
        {
            m_SuppressHeldMoveUntilRelease = false;
            m_WasMoveHeldLastFrame = false;
            m_NextHeldMoveTime = 0f;
        }

        /// <summary>
        /// Engagiert nach einem Melee-Lunge-Spell (z. B. Charge) den
        /// <see cref="CommandIntent.FollowTarget"/> auf das gechargte Ziel. Damit
        /// laeuft nach dem Dash automatisch der bestehende Follow-/Auto-Attack-Pfad
        /// an: sobald der Spieler (post-Impuls) in Waffenreichweite steht, feuert
        /// <see cref="UpdateFollowTarget"/> den ersten Auto-Attack — getaktet vom
        /// Swing-Timer in <see cref="PlayerCombat"/>, sodass der Schlag exakt dann kommt,
        /// wenn er erlaubt ist. Reiner Owner-Intent; der autoritative Angriff
        /// laeuft weiterhin server-seitig ueber die regulaere Spell-Pipeline.
        /// </summary>
        /// <param name="targetNetworkObjectId">NetworkObjectId des Charge-Ziels.</param>
        public void EngageFollowTarget(ulong targetNetworkObjectId)
        {
            if (targetNetworkObjectId == TargetSelection.NoTarget)
            {
                return;
            }
            m_Intent = CommandIntent.FollowTarget;
            m_FollowTargetId = targetNetworkObjectId;
        }

        /// <summary>
        /// Owner: walks to <paramref name="worldPoint"/> like a ground click. Returns <c>false</c>
        /// without moving in the keyboard scheme, which never walks on its own.
        /// </summary>
        /// <param name="worldPoint">Destination on the XY plane.</param>
        public bool CommandMoveTo(Vector2 worldPoint)
        {
            if (m_OwnerNetworkObject == null || !m_OwnerNetworkObject.IsOwner || UsesKeyboardMovement)
            {
                return false;
            }
            m_Intent = CommandIntent.MoveToPoint;
            m_FollowTargetId = TargetSelection.NoTarget;
            m_DestinationXY = new Vector3(worldPoint.x, worldPoint.y, transform.position.z);
            return true;
        }

        /// <summary>True while the player still walks to the point given to <see cref="CommandMoveTo"/>.</summary>
        /// <param name="worldPoint">The destination that was commanded.</param>
        public bool IsMovingToPoint(Vector2 worldPoint)
        {
            return m_Intent == CommandIntent.MoveToPoint && (Vector2)m_DestinationXY == worldPoint;
        }

        // -------------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------------

        private void Awake()
        {
            if (m_OwnerNetworkObject == null)
            {
                m_OwnerNetworkObject = GetComponentInParent<NetworkObject>();
            }
            if (m_Input == null)
            {
                m_Input = GetComponentInParent<PlayerInputController>();
            }
            if (m_TargetSelection == null)
            {
                m_TargetSelection = GetComponentInParent<TargetSelection>();
            }
            if (m_SelfStats == null)
            {
                m_SelfStats = GetComponentInParent<UnitStats>();
            }
            if (m_Combat == null)
            {
                m_Combat = GetComponentInParent<PlayerCombat>();
            }
            if (m_SpellInput == null)
            {
                m_SpellInput = GetComponentInParent<PlayerSpellInput>();
            }
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }
        }

        private void OnEnable()
        {
            if (m_Input != null)
            {
                m_Input.MoveCommandPressed += OnMoveCommandEvent;
                m_Input.WeaponModeTogglePressed += OnWeaponModeTogglePressed;
            }
            EscapeChain.Register(this, EscapeStep.ClearTargetAndStop, HasIntentToCancel, ResetIntent);
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            if (m_Input != null)
            {
                m_Input.MoveCommandPressed -= OnMoveCommandEvent;
                m_Input.WeaponModeTogglePressed -= OnWeaponModeTogglePressed;
            }
            ResetIntent();
        }

        /// <summary>True, solange der eigene Spieler einem Punkt oder Ziel nachlaeuft.</summary>
        private bool HasIntentToCancel()
        {
            return m_Intent != CommandIntent.Idle && m_OwnerNetworkObject != null && m_OwnerNetworkObject.IsOwner;
        }

        // -------------------------------------------------------------------------
        // Input-Handler
        // -------------------------------------------------------------------------

        /// <summary>
        /// Wer gewinnt, wenn Befehl und Slot dieselbe Tastenbelegung haben: im Tastatur-Schema der
        /// belegte Slot, im Maus-Schema der Befehl.
        /// </summary>
        private bool CommandSlotOwnsPress =>
            UsesKeyboardMovement && m_SpellInput != null && m_SpellInput.HasCommandSlotSpell;

        /// <summary>
        /// Druck des Bewegungs-Befehls: castet im Tastatur-Schema den Slot mit derselben
        /// Tastenbelegung, sonst gilt er als Bewegungs-/Verfolgungs-Befehl.
        /// </summary>
        private void OnMoveCommandEvent()
        {
            if (m_OwnerNetworkObject == null || !m_OwnerNetworkObject.IsOwner)
            {
                return;
            }
            if (CommandSlotOwnsPress)
            {
                m_SpellInput.TryCastCommandSlot();
                return;
            }
            OnMoveCommandPressed();
        }

        /// <summary>
        /// Bewegungs-Befehl: bestimmt aus der aktuellen Maus-Position einen neuen Bewegungs-Intent.
        /// </summary>
        private void OnMoveCommandPressed()
        {
            if (m_OwnerNetworkObject == null || !m_OwnerNetworkObject.IsOwner)
            {
                return;
            }
            // Ein frischer RMB-Befehl (Bewegen oder Ziel-Wechsel) ersetzt einen
            // laufenden Auto-Attack-Follow.
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
                if (m_Camera == null)
                {
                    return;
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 screen = mouse.position.ReadValue();
            Ray ray = m_Camera.ScreenPointToRay(screen);

            // Alle Hits sammeln und den eigenen Collider ueberspringen — sonst blockt der
            // Spieler-Capsule jeden Klick, der von oben durch ihn hindurch zielt, und der
            // MoveToPoint landet auf der eigenen Position (=> ArrivalRadius greift sofort,
            // Charakter bewegt sich nicht).
            int hitCount = Physics2D.GetRayIntersectionNonAlloc(ray, m_HitBuffer, m_MaxRayDistance, m_RaycastMask);
            bool hasBest = false;
            float bestDist = float.PositiveInfinity;
            UnitStats bestStats = null;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D candidate = m_HitBuffer[i];
                UnitStats stats = candidate.collider.GetComponentInParent<UnitStats>();
                if (stats == null || stats == m_SelfStats)
                {
                    continue;
                }
                if (candidate.distance < bestDist)
                {
                    bestDist = candidate.distance;
                    bestStats = stats;
                    hasBest = true;
                }
            }

            // 1) Trifft der Strahl einen Gegner? (UnitStats, lebendig, nicht self)
            if (hasBest && bestStats != null && !bestStats.IsDead)
            {
                NetworkObject targetNet = bestStats.GetComponentInParent<NetworkObject>();
                if (targetNet != null)
                {
                    m_Intent = CommandIntent.FollowTarget;
                    m_FollowTargetId = targetNet.NetworkObjectId;
                    // LoL-Verhalten: RMB-auf-Gegner acquired auch den Lock visuell.
                    if (m_TargetSelection != null && m_TargetSelection.CurrentTargetId != m_FollowTargetId)
                    {
                        m_TargetSelection.RequestSelectTargetServerRpc(m_FollowTargetId);
                    }
                    return;
                }
            }

            // Ground clicks use the XY plane independently of raised tile visuals.
            if (UsesKeyboardMovement)
            {
                return;
            }

            Vector3 destination;
            {
                Plane ground = new(Vector3.forward, new Vector3(0f, 0f, transform.position.z));
                if (!ground.Raycast(ray, out float enter))
                {
                    return;
                }
                destination = ray.GetPoint(enter);
            }

            m_Intent = CommandIntent.MoveToPoint;
            m_FollowTargetId = TargetSelection.NoTarget;
            // Preserve depth; movement uses XY.
            m_DestinationXY = new Vector3(destination.x, destination.y, transform.position.z);
        }

        /// <summary>
        /// Schaltet serverseitig zwischen Melee- und Ranged-Auto-Attack
        /// um. Wirksam nur, wenn ein Bogen ausgeruestet ist (Server-Gate in
        /// <see cref="PlayerCombat.RequestToggleWeaponMode"/>); sonst No-Op.
        /// </summary>
        private void OnWeaponModeTogglePressed()
        {
            if (m_OwnerNetworkObject == null || !m_OwnerNetworkObject.IsOwner)
            {
                return;
            }
            if (m_Combat != null)
            {
                m_Combat.RequestToggleWeaponMode();
            }
        }

        // -------------------------------------------------------------------------
        // Per-Frame Move-Vektor
        // -------------------------------------------------------------------------

        private void Update()
        {
            if (m_OwnerNetworkObject == null || !m_OwnerNetworkObject.IsOwner)
            {
                MoveDirection = Vector2.zero;
                IsMoving = false;
                return;
            }
            if (m_SelfStats != null && m_SelfStats.IsDead)
            {
                ResetIntent();
                MoveDirection = Vector2.zero;
                IsMoving = false;
                return;
            }

            ProcessHeldMoveCommand();

            if (UsesKeyboardMovement && TryUpdateKeyboardMovement())
            {
                return;
            }

            switch (m_Intent)
            {
                case CommandIntent.MoveToPoint:
                    UpdateMoveToPoint();
                    return;

                case CommandIntent.FollowTarget:
                    UpdateFollowTarget();
                    return;

                default:
                    MoveDirection = Vector2.zero;
                    IsMoving = false;
                    return;
            }
        }

        /// <summary>
        /// W/A/S/D: Bildschirm-oben ist Welt-+Y. Liefert <c>false</c>, solange keine
        /// Taste gehalten wird, damit ein laufender Follow-Intent weiterarbeitet.
        /// </summary>
        private bool TryUpdateKeyboardMovement()
        {
            Vector2 input = m_Input != null ? m_Input.MoveInput : Vector2.zero;
            if (input == Vector2.zero)
            {
                return false;
            }

            // Weglaufen ersetzt Follow/Auto-Attack, wie ein Boden-Klick im Maus-Schema.
            if (m_Intent != CommandIntent.Idle)
            {
                ResetIntent();
            }

            MoveDirection = input.normalized;
            IsMoving = true;
            return true;
        }

        private void ProcessHeldMoveCommand()
        {
            bool isHeld = m_Input != null && m_Input.IsMoveCommandHeld;
            if (!isHeld)
            {
                m_WasMoveHeldLastFrame = false;
                m_SuppressHeldMoveUntilRelease = false;
                return;
            }

            if (m_SuppressHeldMoveUntilRelease)
            {
                m_WasMoveHeldLastFrame = true;
                return;
            }

            // Ein gehaltener Befehl wiederholt keinen Cast, sonst hagelt es Fehl-Toasts.
            if (CommandSlotOwnsPress)
            {
                m_WasMoveHeldLastFrame = true;
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            bool firstHeldFrame = !m_WasMoveHeldLastFrame;
            bool movedEnough = (screenPos - m_LastHeldMoveScreenPos).sqrMagnitude
                >= k_HeldMoveMinCursorDeltaPixels * k_HeldMoveMinCursorDeltaPixels;
            bool repeatDue = Time.unscaledTime >= m_NextHeldMoveTime;
            if (firstHeldFrame || movedEnough || repeatDue)
            {
                OnMoveCommandPressed();
                m_LastHeldMoveScreenPos = screenPos;
                m_NextHeldMoveTime = Time.unscaledTime + k_HeldMoveRepeatSeconds;
            }

            m_WasMoveHeldLastFrame = true;
        }

        private void UpdateMoveToPoint()
        {
            Vector3 self = transform.position;
            float dx = m_DestinationXY.x - self.x;
            float dy = m_DestinationXY.y - self.y;
            float sqr = dx * dx + dy * dy;
            if (sqr <= m_ArrivalRadius * m_ArrivalRadius)
            {
                ResetIntent();
                MoveDirection = Vector2.zero;
                IsMoving = false;
                return;
            }
            float inv = 1f / Mathf.Sqrt(sqr);
            MoveDirection = new Vector2(dx * inv, dy * inv);
            IsMoving = true;
        }

        private void UpdateFollowTarget()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(m_FollowTargetId, out NetworkObject targetNet) || targetNet == null)
            {
                ResetIntent();
                MoveDirection = Vector2.zero;
                IsMoving = false;
                return;
            }
            UnitStats targetStats = targetNet.GetComponent<UnitStats>();
            if (targetStats == null || targetStats.IsDead)
            {
                ResetIntent();
                MoveDirection = Vector2.zero;
                IsMoving = false;
                return;
            }

            Vector3 self = transform.position;
            Vector3 targetPos = targetNet.transform.position;
            float dx = targetPos.x - self.x;
            float dy = targetPos.y - self.y;

            // Die Marge haelt den Stop trotz Owner-Prediction und Target-Interpolation
            // innerhalb der Reichweite, gegen die der Server den Cast prueft.
            float weaponCells = m_Combat != null ? m_Combat.CurrentWeaponRangeCells : 0f;
            float reachCells = weaponCells > 0f ? weaponCells - k_FollowStopMarginCells : m_FollowStopCells;
            if (CellMapSpace.CellDistance(targetPos - self) <= reachCells)
            {
                // In Reichweite: nicht weiter laufen — Intent BLEIBT FollowTarget,
                // damit der Spieler bei Ziel-Bewegung wieder nachzieht.
                MoveDirection = Vector2.zero;
                IsMoving = false;

                // Auto-Attack triggern. PlayerCombat fragt erst an, wenn der
                // Swing-Timer abgelaufen ist und keine Anfrage mehr unterwegs ist.
                if (m_Combat != null)
                {
                    m_Combat.TryRequestAutoAttack();
                }
                return;
            }
            float inv = 1f / Mathf.Sqrt(dx * dx + dy * dy);
            MoveDirection = new Vector2(dx * inv, dy * inv);
            IsMoving = true;
        }

        private void ResetIntent()
        {
            m_Intent = CommandIntent.Idle;
            m_FollowTargetId = TargetSelection.NoTarget;
            m_WasMoveHeldLastFrame = false;
            m_NextHeldMoveTime = 0f;
        }
    }
}
