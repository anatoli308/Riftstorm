using Riftstorm.Game.Input;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Owner-lokaler LoL-Style Boden-Ring der Reichweite <see cref="PlayerCombat.CurrentWeaponRangeCells"/>.
    /// Die Reichweite gilt in Kartenzellen und erscheint auf dem Bildschirm als Ellipse.
    /// Wird per <see cref="PlayerInputController.AttackRangeIndicatorPressed"/> ein-/ausgeschaltet.
    /// 
    /// <para>
    /// Rein client-seitiges Visual: keine Netcode-Synchronisation, keine Server-Autoritaet.
    /// Beim Toggle-On wird die Range frisch aus <see cref="PlayerCombat"/> gelesen — Waffen-
    /// wechsel zur Laufzeit aktualisieren den Kreis also automatisch beim naechsten Press.
    /// </para>
    /// <para>
    /// Event-driven, kein Polling: das Material wird nur bei Show/Hide neu geschrieben. Bei
    /// Bewegung folgt der LineRenderer dem Transform automatisch (useWorldSpace = false).
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AttackRangeIndicator : MonoBehaviour
    {
        [Header("Refs")]
        [SerializeField] private PlayerCombat m_Combat;
        [SerializeField] private PlayerInputController m_Input;

        [Header("Darstellung")]
        [Tooltip("Farbe des Kreises. Default = LoL-typisches Cyan.")]
        [SerializeField] private Color m_Color = new(0.25f, 0.85f, 1f, 0.9f);
        [SerializeField, Min(0.005f)] private float m_LineWidth = 0.025f;
        [SerializeField, Range(16, 256)] private int m_Segments = 64;
        [Tooltip("Hoehe ueber dem Boden, in der der Kreis gezeichnet wird (verhindert Z-Fighting).")]
        [SerializeField] private float m_GroundOffset = 0.03f;
        [Tooltip("Fallback-Reichweite in Kartenzellen, wenn die Waffe noch nicht geladen ist (z.B. wegen Katalog-Latenz).")]
        [SerializeField, Min(0.05f)] private float m_FallbackRangeCells = 2f;

        private LineRenderer m_Line;
        private Material m_RuntimeMaterial;
        private GameObject m_LineHost;
        private bool m_Visible;
        private float m_LastRenderedCells;

        private void Awake()
        {
            if (m_Combat == null)
            {
                m_Combat = GetComponentInParent<PlayerCombat>();
            }
            if (m_Input == null)
            {
                m_Input = GetComponentInParent<PlayerInputController>();
            }
            if (m_Input == null)
            {
                Debug.LogWarning("[AttackRangeIndicator] Kein PlayerInputController gefunden — Toggle wird nicht funktionieren.", this);
            }
            if (m_Combat == null)
            {
                Debug.LogWarning("[AttackRangeIndicator] Kein PlayerCombat gefunden — Range fällt auf Fallback zurück.", this);
            }
        }

        private void OnEnable()
        {
            if (m_Input != null)
            {
                m_Input.AttackRangeIndicatorPressed += OnTogglePressed;
            }
        }

        private void OnDisable()
        {
            if (m_Input != null)
            {
                m_Input.AttackRangeIndicatorPressed -= OnTogglePressed;
            }
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (m_RuntimeMaterial != null)
            {
                Destroy(m_RuntimeMaterial);
            }
        }

        /// <summary>
        /// Owner-Toggle. Zeigt den Kreis mit der aktuellen Waffen-Range an, bzw. blendet
        /// ihn wieder aus. Beim Einblenden wird die Range frisch gelesen (Waffenwechsel-safe).
        /// </summary>
        private void OnTogglePressed()
        {
            SetVisible(!m_Visible);
        }

        private void SetVisible(bool visible)
        {
            if (visible)
            {
                EnsureLine();
                float cells = ResolveRangeCells();
                // Immer neu bauen wenn aktuell nichts gezeichnet ist (positionCount=0 nach Awake)
                // oder wenn sich die Reichweite geaendert hat (Waffenwechsel).
                if (m_Line.positionCount == 0 || !Mathf.Approximately(cells, m_LastRenderedCells))
                {
                    BuildRing(cells);
                    m_LastRenderedCells = cells;
                }
                m_Line.enabled = true;
                m_Visible = true;
            }
            else
            {
                if (m_Line != null)
                {
                    m_Line.enabled = false;
                }
                m_Visible = false;
            }
        }

        private float ResolveRangeCells()
        {
            if (m_Combat == null)
            {
                return m_FallbackRangeCells;
            }
            float cells = m_Combat.CurrentWeaponRangeCells;
            return cells > 0f ? cells : m_FallbackRangeCells;
        }

        private void EnsureLine()
        {
            if (m_Line != null)
            {
                return;
            }
            // Eigenes Child-GameObject, damit der LineRenderer nicht mit anderen Komponenten
            // am Root kollidiert (HitboxIndicator hat seinen eigenen).
            m_LineHost = new GameObject("AttackRangeIndicatorLine");
            m_LineHost.transform.SetParent(transform, false);
            m_LineHost.transform.localPosition = Vector3.zero;
            m_LineHost.transform.localRotation = Quaternion.identity;
            m_Line = m_LineHost.AddComponent<LineRenderer>();
            m_Line.useWorldSpace = false;
            m_Line.loop = true;
            m_Line.widthMultiplier = m_LineWidth;
            m_Line.alignment = LineAlignment.View;
            m_Line.textureMode = LineTextureMode.Stretch;
            m_Line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Line.receiveShadows = false;
            m_Line.startColor = m_Color;
            m_Line.endColor = m_Color;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            m_RuntimeMaterial = new Material(shader) { color = m_Color };
            m_Line.material = m_RuntimeMaterial;
            m_Line.enabled = false;
        }

        private void BuildRing(float cells)
        {
            if (m_Line == null)
            {
                return;
            }
            // Die LineRenderer-Width extrudiert symmetrisch um die Sample-Position. Damit die
            // sichtbare AUSSENKANTE des Rings der Server-Range entspricht (statt halb
            // ausserhalb zu liegen), ruecken die Samples um die halbe Linienbreite nach innen.
            float insetCells = m_LineWidth * 0.5f / CellMapSpace.WorldUnitsPerCellHorizontal;
            float sampleCells = Mathf.Max(0.01f, cells - insetCells);
            m_Line.positionCount = m_Segments;
            var positions = new Vector3[m_Segments];
            for (int i = 0; i < m_Segments; i++)
            {
                float angle = (i / (float)m_Segments) * Mathf.PI * 2f;
                Vector2 point = CellMapSpace.EllipsePoint(sampleCells, angle);
                positions[i] = new Vector3(point.x, point.y, -m_GroundOffset);
            }
            m_Line.SetPositions(positions);
        }
    }
}
