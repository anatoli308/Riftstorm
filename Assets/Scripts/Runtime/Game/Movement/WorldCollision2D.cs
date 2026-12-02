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
        /// <summary>Gap the circle opens to a wall it touches; wider than the physics contact tolerance.</summary>
        private const float ClearStep = 0.02f;
        private const int MaxClearSteps = 2;
        private const float Epsilon = 0.000001f;
        private static readonly RaycastHit2D[] s_Hits = new RaycastHit2D[16];

        /// <summary>Moves a foot circle through the XY world, sliding along solid walls.</summary>
        public static Vector3 Move(Vector3 position, Vector3 delta, float radius)
        {
            Vector2 origin = position;
            Vector2 remaining = delta;
            ContactFilter2D filter = new();
            filter.SetLayerMask(1 << ObstacleLayer);
            filter.useTriggers = false;
            for (int iteration = 0; iteration < 3 && remaining.sqrMagnitude > Epsilon; iteration++)
            {
                float distance = remaining.magnitude;
                Vector2 direction = remaining / distance;
                if (!TryFindWall(ref origin, radius, direction, distance, filter, out RaycastHit2D hit))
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

        /// <summary>
        /// True when a foot circle reaches <paramref name="to"/> from <paramref name="from"/> in a
        /// straight line without meeting a solid wall. A wall the circle already touches only counts
        /// when the path leads into it.
        /// </summary>
        public static bool IsPathClear(Vector3 from, Vector3 to, float radius)
        {
            Vector2 origin = from;
            Vector2 delta = (Vector2)to - origin;
            float distance = delta.magnitude;
            if (distance <= Epsilon) { return true; }
            Vector2 direction = delta / distance;
            ContactFilter2D filter = new();
            filter.SetLayerMask(1 << ObstacleLayer);
            filter.useTriggers = false;
            // A touched collider reports only its contact; step clear of it and look again, as Move does.
            for (int attempt = 0; ; attempt++)
            {
                int count = Physics2D.CircleCast(origin, radius, direction, filter, s_Hits, distance + Skin);
                Vector2 clear = Vector2.zero;
                for (int index = 0; index < count; index++)
                {
                    RaycastHit2D hit = s_Hits[index];
                    if (hit.distance > Skin || attempt >= MaxClearSteps) { return false; }
                    Vector2 outward = origin - hit.collider.ClosestPoint(origin);
                    if (outward.sqrMagnitude <= Epsilon) { return false; }
                    outward.Normalize();
                    if (Vector2.Dot(direction, outward) < -Epsilon) { return false; }
                    clear += outward * ClearStep;
                }
                if (clear == Vector2.zero) { return true; }
                origin += clear;
            }
        }

        /// <summary>
        /// Finds the nearest wall on the path. A cast reports one hit per collider, so a wall the
        /// circle already touches while moving along or away from it would hide every wall behind it.
        /// The circle then steps clear of that wall and casts again instead of moving unchecked.
        /// </summary>
        private static bool TryFindWall(ref Vector2 origin, float radius, Vector2 direction, float distance,
            ContactFilter2D filter, out RaycastHit2D wall)
        {
            for (int attempt = 0; ; attempt++)
            {
                int count = Physics2D.CircleCast(origin, radius, direction, filter, s_Hits, distance + Skin);
                wall = default;
                bool blocked = false;
                Vector2 clear = Vector2.zero;
                for (int index = 0; index < count; index++)
                {
                    RaycastHit2D candidate = s_Hits[index];
                    if (candidate.distance <= Skin)
                    {
                        Vector2 outward = origin - candidate.collider.ClosestPoint(origin);
                        if (outward.sqrMagnitude > Epsilon)
                        {
                            outward.Normalize();
                            if (attempt < MaxClearSteps && Vector2.Dot(direction, outward) >= -Epsilon)
                            {
                                clear += outward * ClearStep;
                                continue;
                            }
                            // A cast that starts in contact reports no usable surface normal.
                            candidate.normal = outward;
                        }
                    }
                    if (!blocked || candidate.distance < wall.distance)
                    {
                        wall = candidate;
                        blocked = true;
                    }
                }
                // A hit on another collider does not reveal what the touched collider hides.
                if (clear == Vector2.zero) { return blocked; }
                origin += clear;
            }
        }
    }
}