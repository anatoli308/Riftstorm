using UnityEngine;

namespace Tolik.Riftstorm.Runtime.Gameplay.Combat
{
    /// <summary>
    /// Stellt sicher, dass eine Einheit (Spieler/NPC) einen Collider hat, ueber
    /// den Maus-Picking (Klick / Hover) und Tab-Cycling funktionieren.
    ///
    /// <para>
    /// Liegt am <c>NetworkObject</c>-Root und fuegt im <see cref="Awake"/>
    /// automatisch einen <see cref="CapsuleCollider2D"/> hinzu, falls noch keiner
    /// existiert. Damit funktioniert die Selektion unabhaengig davon, ob die
    /// Einheit per Rigidbody2D oder manueller Simulation
    /// physikalisch bewegt wird. Source-treu: Hits werden ueber Ziel-Id und
    /// 2D-Distanz aufgeloest, der Collider hier ist ausschliesslich fuer das
    /// Picking auf der Client-Seite und nicht fuer die Schadensberechnung.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetingHitbox : MonoBehaviour
    {
        [Header("2D Selection Capsule (XY)")]
        [Tooltip("Radius des Auto-Capsule-Colliders, falls noch keiner am GameObject haengt.")]
        [SerializeField, Min(0.05f)] private float m_Radius = 0.4f;
        [Tooltip("Hoehe des Auto-Capsule-Colliders, falls noch keiner am GameObject haengt.")]
        [SerializeField, Min(0.1f)] private float m_Height = 1.8f;
        [Tooltip("Lokales Zentrum (Y nach oben), passend zur Sprite-Kopfhoehe.")]
        [SerializeField] private Vector3 m_Center = new(0f, 0.9f, 0f);
        [Tooltip("Trigger colliders support 2D picking without blocking manual movement.")]
        [SerializeField] private bool m_IsTrigger = true;

        private void Awake()
        {
            if (TryGetComponent<Collider2D>(out _))
            {
                return;
            }

            CapsuleCollider2D capsule = gameObject.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(m_Radius * 2f, m_Height);
            capsule.offset = m_Center;
            capsule.isTrigger = m_IsTrigger;
        }
    }
}
