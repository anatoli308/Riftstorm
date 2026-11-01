using UnityEngine;

namespace Riftstorm.Game.Movement
{
    /// <summary>Shared, allocation-free wall sweeps for authoritative movement and prediction.</summary>
    public static class WorldCollision2D
    {
        /// <summary>Layer reserved for solid tilemap obstacles.</summary>
        public const int ObstacleLayer = 8;
        /// <summary>Footprint radius used by the demo player and NPC movement.</summary>
        public const float DefaultFootRadius = 0.18f;
        private const float Skin = 0.005f;
        private static readonly RaycastHit2D[] s_Hits = new RaycastHit2D[16];

        /// <summary>Moves a foot circle through the XY world, sliding along solid walls.</summary>
        public static Vector3 Move(Vector3 position, Vector3 delta, float radius)
        {
            Vector2 origin = position;
            Vector2 remaining = delta;
            ContactFilter2D filter = new();
            filter.SetLayerMask(1 << ObstacleLayer);
            filter.useTriggers = false;
            for (int iteration = 0; iteration < 3 && remaining.sqrMagnitude > 0.000001f; iteration++)
            {
                float distance = remaining.magnitude;
                Vector2 direction = remaining / distance;
                int count = Physics2D.CircleCast(origin, radius, direction, filter, s_Hits, distance + Skin);
                RaycastHit2D hit = default;
                bool blocked = false;
                for (int index = 0; index < count; index++)
                {
                    RaycastHit2D candidate = s_Hits[index];
                    if (candidate.distance <= Skin)
                    {
                        Vector2 outward = origin - candidate.collider.ClosestPoint(origin);
                        if (outward.sqrMagnitude > 0.000001f && Vector2.Dot(direction, outward) >= -0.000001f)
                        {
                            continue;
                        }
                    }
                    if (!blocked || candidate.distance < hit.distance)
                    {
                        hit = candidate;
                        blocked = true;
                    }
                }
                if (!blocked)
                {
                    origin += remaining;
                    break;
                }
                float travel = Mathf.Clamp(hit.distance - Skin, 0f, distance);
                origin += direction * travel;
                remaining -= direction * travel;
                float intoWall = Vector2.Dot(remaining, hit.normal);
                if (intoWall < 0f) { remaining -= hit.normal * intoWall; }
            }
            return new Vector3(origin.x, origin.y, position.z);
        }
    }
}