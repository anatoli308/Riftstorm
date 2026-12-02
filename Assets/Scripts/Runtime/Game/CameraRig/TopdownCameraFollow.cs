using UnityEngine;

namespace Riftstorm.Game.CameraRig
{
    /// <summary>
    /// Follows the player with an orthographic camera looking into the XY sprite world.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class TopdownCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform m_Target;

        [Header("Topdown-Rig")]
        [Tooltip("Höhe über dem Ziel auf der Y-Achse.")]
        [SerializeField] private float m_Height = 12f;
        [SerializeField] private float m_FollowLerp = 10f;

        private const float k_SnapDistance = 30f;

        /// <summary>Setzt das Ziel der Kamera-Verfolgung und richtet sie sofort aus.</summary>
        public void SetTarget(Transform target)
        {
            m_Target = target;
            if (TryGetComponent<Camera>(out Camera camera))
            {
                camera.orthographic = true;
                camera.orthographicSize = 4.5f;
                camera.transparencySortMode = TransparencySortMode.CustomAxis;
                camera.transparencySortAxis = new Vector3(0f, 1f, -0.26f);
            }
            if (target != null)
            {
                SnapTo(target.position);
            }
        }

        private void LateUpdate()
        {
            if (m_Target == null)
            {
                return;
            }
            Vector3 desired = ComputePosition(m_Target.position);
            // A map change moves the target hundreds of units; gliding there would sweep across other maps.
            if ((desired - transform.position).sqrMagnitude > k_SnapDistance * k_SnapDistance)
            {
                SnapTo(m_Target.position);
                return;
            }
            float t = 1f - Mathf.Exp(-m_FollowLerp * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
            transform.rotation = ComputeRotation();
        }

        private void SnapTo(Vector3 targetPosition)
        {
            transform.position = ComputePosition(targetPosition);
            transform.rotation = ComputeRotation();
        }

        private Vector3 ComputePosition(Vector3 targetPosition)
        {
            return new Vector3(
                targetPosition.x,
                targetPosition.y,
                -Mathf.Max(1f, m_Height));
        }

        private Quaternion ComputeRotation()
        {
            return Quaternion.identity;
        }
    }
}
