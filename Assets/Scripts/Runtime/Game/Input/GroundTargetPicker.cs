using System;
using Riftstorm.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Owner-lokaler Ground-Target-Picker. Wird von <see cref="PlayerSpellInput"/>
    /// aktiviert, sobald der Spieler einen Spell mit
    /// <see cref="Spells.SpellAttributes.TargetsGround"/> auf einem Hotkey
    /// drueckt: der Picker zeigt einen Reticle-Ring unter der Maus an, sowie
    /// optional einen Range-Ring um den Caster, und ruft beim
    /// Linksklick <see cref="m_OnConfirmed"/> mit der Welt-Position auf.
    /// Rechtsklick oder Escape ruft <see cref="m_OnCancelled"/> auf.
    /// <para>
    /// Der eigentliche Cast-Trigger sitzt in
    /// <see cref="Combat.PlayerCombat.TryRequestCastSpellAtGround"/> &#8212; der
    /// Picker liefert nur den Welt-Punkt. Reichweiten gelten in Kartenzellen und
    /// erscheinen als Ellipsen. Der Picker begrenzt den Punkt nur als Feedback auf
    /// die Reichweite; autoritativ begrenzt der Server
    /// (Clamp im <see cref="Spells.SpellExecutor"/>).
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundTargetPicker : MonoBehaviour
    {
        // -------------------------------------------------------------------------
        // Inspector
        // -------------------------------------------------------------------------

        [Tooltip("Optional. Bei Prefabs leer lassen &#8212; Unity erlaubt keine Scene-Camera-Referenz im Prefab. " +
                 "Bleibt das Feld leer, faellt der Code zur Laufzeit auf Camera.main zurueck.")]
        [SerializeField] private Camera m_Camera;

        [Tooltip("Caster-Transform, gegen den der Range-Ring gezeichnet wird. " +
                 "Wird in Awake per GetComponentInParent ermittelt, falls leer.")]
        [SerializeField] private Transform m_CasterTransform;

        [Header("Visuals")]
        [Tooltip("Segmente fuer beide Ringe. 64 = glatte Ellipsen, billig.")]
        [SerializeField] private int m_RingSegments = 64;
        [Tooltip("Halbe Reticle-Breite in Weltunits fuer Spells ohne Flaechen-Radius (z. B. Blink).")]
        [SerializeField] private float m_ReticleRadius = 0.6f;
        [SerializeField] private float m_ReticleLineWidth = 0.08f;
        [SerializeField] private float m_RangeLineWidth = 0.08f;
        [SerializeField] private Color m_ReticleColor = new(0.4f, 0.85f, 1f, 0.95f);
        [SerializeField] private Color m_RangeColor = new(1f, 0.85f, 0.2f, 0.6f);

        // -------------------------------------------------------------------------
        // Laufzeit
        // -------------------------------------------------------------------------

        private InputAction m_ConfirmAction;
        private InputAction m_CancelMouseAction;
        private InputAction m_CancelKeyAction;

        private LineRenderer m_ReticleRing;
        private LineRenderer m_RangeRing;

        /// <summary>True, solange ein Pick-Vorgang aktiv ist.</summary>
        public bool IsActive { get; private set; }

        private int m_ActiveSpellEntry;
        private float m_ActiveRangeCells;
        private float m_ActiveReticleCells;
        private Action<Vector3> m_OnConfirmed;
        private Action m_OnCancelled;

        private Vector3 m_LastReticlePos;
        private bool m_HasReticlePos;

        /// <summary>Letzte aktive Spell-Entry (0 = idle). Owner-lokal, nicht repliziert.</summary>
        public int ActiveSpellEntry => m_ActiveSpellEntry;

        // -------------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------------

        private void Awake()
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }
            if (m_CasterTransform == null)
            {
                m_CasterTransform = transform;
            }

            m_ConfirmAction = new InputAction(binding: "<Mouse>/leftButton");
            m_CancelMouseAction = new InputAction(binding: "<Mouse>/rightButton");
            m_CancelKeyAction = new InputAction(binding: "<Keyboard>/escape");

            // Dedicated Server: keine Shader im Build und niemand, der Bodenziele waehlt.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return;
            }

            BuildRing(ref m_ReticleRing, "GroundTargetPicker_Reticle", m_ReticleColor, m_ReticleLineWidth);
            BuildRing(ref m_RangeRing, "GroundTargetPicker_Range", m_RangeColor, m_RangeLineWidth);
            m_ReticleRing.enabled = false;
            m_RangeRing.enabled = false;
        }

        private void OnDestroy()
        {
            // Sauberes Teardown der dynamisch erzeugten InputActions &#8212; vermeidet
            // Leaks der nativen Action-Maps zwischen Scene-Reloads.
            CancelInternal(notify: false);
            m_ConfirmAction?.Dispose();
            m_CancelMouseAction?.Dispose();
            m_CancelKeyAction?.Dispose();
            m_ConfirmAction = null;
            m_CancelMouseAction = null;
            m_CancelKeyAction = null;
        }

        // -------------------------------------------------------------------------
        // Public API
        // -------------------------------------------------------------------------

        /// <summary>
        /// Startet das Picken eines Boden-Zielpunkts fuer <paramref name="spellEntry"/>.
        /// Bereits laufende Pick-Sessions werden vorher mit Cancel-Callback beendet.
        /// </summary>
        /// <param name="spellEntry">Spell-Entry fuer Logging / UI-Anzeige (Reticle-Tint koennte spaeter daraus ableiten).</param>
        /// <param name="rangeCells">Max. Reichweite ab Caster in Kartenzellen: Range-Ring und Begrenzung des Zielpunkts. 0 = weder Ring noch Begrenzung.</param>
        /// <param name="areaRadiusCells">Flaechen-Radius des Spells um den Zielpunkt in Kartenzellen. 0 = neutrales Reticle.</param>
        /// <param name="onConfirmed">Wird bei LMB mit der Welt-Position aufgerufen. Pflichtfeld.</param>
        /// <param name="onCancelled">Wird bei RMB/Escape oder beim Abbruch durch einen neuen Pick-Aufruf gefeuert.</param>
        public void BeginPick(int spellEntry, float rangeCells, float areaRadiusCells, Action<Vector3> onConfirmed, Action onCancelled)
        {
            if (onConfirmed == null)
            {
                return;
            }

            // Wenn bereits aktiv: alte Session sauber stornieren (mit Cancel-Callback,
            // damit der vorherige Aufrufer Bescheid weiss).
            if (IsActive)
            {
                CancelInternal(notify: true);
            }

            m_ActiveSpellEntry = spellEntry;
            m_ActiveRangeCells = Mathf.Max(0f, rangeCells);
            m_ActiveReticleCells = areaRadiusCells > 0f
                ? areaRadiusCells
                : m_ReticleRadius / CellMapSpace.WorldUnitsPerCellHorizontal;
            m_OnConfirmed = onConfirmed;
            m_OnCancelled = onCancelled;
            m_HasReticlePos = false;

            m_ConfirmAction.performed += OnConfirmPerformed;
            m_CancelMouseAction.performed += OnCancelPerformed;
            m_CancelKeyAction.performed += OnCancelPerformed;
            m_ConfirmAction.Enable();
            m_CancelMouseAction.Enable();
            m_CancelKeyAction.Enable();

            IsActive = true;
            m_ReticleRing.enabled = true;
            m_RangeRing.enabled = m_ActiveRangeCells > 0f;

            UpdateRings();
        }

        /// <summary>
        /// Externer Cancel-Pfad (z. B. wenn der Spieler stirbt oder ein anderer
        /// Hotkey gedrueckt wird). Feuert <see cref="m_OnCancelled"/>.
        /// </summary>
        public void Cancel()
        {
            CancelInternal(notify: true);
        }

        /// <summary>
        /// Liefert den aktuellen Welt-Zielpunkt unter dem Mauscursor
        /// (Boden-Raycast), ohne eine Reticle-Session zu starten. Fuer sofortige
        /// Skillshots, die in Cursor-Richtung feuern. Liefert <c>false</c>, wenn
        /// keine Kamera oder Maus verfuegbar ist.
        /// </summary>
        public bool TryGetAimPoint(out Vector3 worldPoint)
        {
            worldPoint = default;
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
                if (m_Camera == null) { return false; }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null) { return false; }
            worldPoint = ResolveGroundHit(mouse.position.ReadValue());
            return true;
        }

        // -------------------------------------------------------------------------
        // Update
        // -------------------------------------------------------------------------

        private void LateUpdate()
        {
            if (!IsActive)
            {
                return;
            }
            UpdateRings();
        }

        private void UpdateRings()
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
                if (m_Camera == null) { return; }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null) { return; }

            Vector2 screen = mouse.position.ReadValue();
            Vector3 hit = ClampToRange(ResolveGroundHit(screen));
            m_LastReticlePos = hit;
            m_HasReticlePos = true;

            DrawCellRing(m_ReticleRing, hit, m_ActiveReticleCells);
            if (m_RangeRing.enabled && m_CasterTransform != null)
            {
                DrawCellRing(m_RangeRing, m_CasterTransform.position, m_ActiveRangeCells);
            }
        }

        /// <summary>
        /// Zieht einen Punkt ausserhalb der aktiven Reichweite auf deren Rand
        /// (Kartenzellen ab Caster). Reines Feedback; der Server begrenzt selbst.
        /// </summary>
        private Vector3 ClampToRange(Vector3 point)
        {
            if (m_ActiveRangeCells <= 0f || m_CasterTransform == null)
            {
                return point;
            }
            Vector3 origin = m_CasterTransform.position;
            Vector3 offset = point - origin;
            if (CellMapSpace.CellDistance(offset) <= m_ActiveRangeCells)
            {
                return point;
            }
            Vector2 clamped = CellMapSpace.OffsetAlong(offset, m_ActiveRangeCells);
            return new Vector3(origin.x + clamped.x, origin.y + clamped.y, point.z);
        }

        private Vector3 ResolveGroundHit(Vector2 screen)
        {
            Ray ray = m_Camera.ScreenPointToRay(screen);
            float depth = m_CasterTransform != null ? m_CasterTransform.position.z : 0f;
            Plane ground = new(Vector3.forward, new Vector3(0f, 0f, depth));
            return ground.Raycast(ray, out float distance) ? ray.GetPoint(distance) : Vector3.zero;
        }

        // -------------------------------------------------------------------------
        // Callbacks
        // -------------------------------------------------------------------------

        private void OnConfirmPerformed(InputAction.CallbackContext _)
        {
            if (!IsActive || WorldPointerClaim.IsOverHud) { return; }
            // Mausposition jetzt neu lesen, damit der Confirm immer den aktuellsten
            // Hit nimmt (LateUpdate koennte dazwischen noch nicht gefeuert haben).
            UpdateRings();
            if (!m_HasReticlePos) { return; }

            Vector3 confirmed = m_LastReticlePos;
            Action<Vector3> cb = m_OnConfirmed;
            CancelInternal(notify: false);
            cb?.Invoke(confirmed);
        }

        private void OnCancelPerformed(InputAction.CallbackContext _)
        {
            CancelInternal(notify: true);
        }

        private void CancelInternal(bool notify)
        {
            if (!IsActive)
            {
                return;
            }

            // Erst Action-Hooks abbauen, damit kein zweiter Callback in flight ist.
            if (m_ConfirmAction != null)
            {
                m_ConfirmAction.performed -= OnConfirmPerformed;
                m_ConfirmAction.Disable();
            }
            if (m_CancelMouseAction != null)
            {
                m_CancelMouseAction.performed -= OnCancelPerformed;
                m_CancelMouseAction.Disable();
            }
            if (m_CancelKeyAction != null)
            {
                m_CancelKeyAction.performed -= OnCancelPerformed;
                m_CancelKeyAction.Disable();
            }

            IsActive = false;
            m_ActiveSpellEntry = 0;
            m_ActiveRangeCells = 0f;
            m_ActiveReticleCells = 0f;
            m_HasReticlePos = false;

            if (m_ReticleRing != null) { m_ReticleRing.enabled = false; }
            if (m_RangeRing != null) { m_RangeRing.enabled = false; }

            Action cancelCb = m_OnCancelled;
            m_OnConfirmed = null;
            m_OnCancelled = null;

            if (notify)
            {
                cancelCb?.Invoke();
            }
        }

        // -------------------------------------------------------------------------
        // Visual Helpers
        // -------------------------------------------------------------------------

        private void BuildRing(ref LineRenderer lr, string name, Color color, float width)
        {
            GameObject go = new(name);
            go.transform.SetParent(transform, worldPositionStays: false);
            lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = Mathf.Max(8, m_RingSegments);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.material = new Material(Shader.Find("Sprites/Default")) { color = color };
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.allowOcclusionWhenDynamic = false;
        }

        /// <summary>
        /// Zeichnet den Rand einer Reichweite in Kartenzellen um <paramref name="center"/>;
        /// auf dem Bildschirm eine Ellipse.
        /// </summary>
        private void DrawCellRing(LineRenderer lr, Vector3 center, float cells)
        {
            if (lr == null || cells <= 0f) { return; }
            int n = lr.positionCount;
            float step = Mathf.PI * 2f / n;
            // Leicht ueber dem Boden zeichnen, damit der Ring nicht z-fightet.
            float depth = center.z - 0.05f;
            for (int i = 0; i < n; i++)
            {
                Vector2 point = CellMapSpace.EllipsePoint(cells, step * i);
                lr.SetPosition(i, new Vector3(center.x + point.x, center.y + point.y, depth));
            }
        }
    }
}
