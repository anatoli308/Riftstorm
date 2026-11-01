using System;
using Riftstorm.Game.Movement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Focused engine checks for manual player sweeps at touching and penetrating walls.</summary>
    public static class MovementCollisionChecks
    {
        /// <summary>Verifies wall blocking, release from contact and tangential sliding in real Physics2D.</summary>
        [MenuItem("Riftstorm/2D/Validate Movement Contacts")]
        public static void Validate()
        {
            GameObject player = PrefabUtility.LoadPrefabContents("Assets/Prefabs/PlayerCharacter.prefab");
            try
            {
                PlayerMovement movement = player.GetComponent<PlayerMovement>();
                System.Reflection.MethodInfo simulate = typeof(PlayerMovement).GetMethod("Simulate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                foreach (Vector2 input in new[] { Vector2.up, Vector2.down })
                {
                    PlayerCommand command = new() { MoveInput = input, DeltaTime = 0.05f };
                    object[] arguments = { new Vector3(20000f, 20000f, 0f), command, 4f };
                    simulate.Invoke(movement, arguments);
                    Vector3 result = (Vector3)arguments[0];
                    if ((result.y - 20000f) * input.y < 0.15f || result.z != 0f)
                    {
                        throw new InvalidOperationException("Player prefab simulation inverted vertical XY movement.");
                    }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            if (UnitDirectionUtil.ToFlareIndex(UnitDirectionUtil.FromMovement(Vector2.up)) != 2
                || UnitDirectionUtil.ToFlareIndex(UnitDirectionUtil.FromMovement(Vector2.down)) != 6)
            {
                throw new InvalidOperationException("FLARE north/south rows do not match the imported player atlas.");
            }
            for (int direction = 0; direction < 8; direction++)
            {
                UnitDirection unit = (UnitDirection)direction;
                if (UnitDirectionUtil.FromFlareIndex(UnitDirectionUtil.ToFlareIndex(unit)) != unit)
                {
                    throw new InvalidOperationException("FLARE direction conversion is not reversible.");
                }
            }
            GameObject wall = new("Movement Check Wall") { layer = WorldCollision2D.ObstacleLayer };
            wall.transform.position = new Vector3(10000f, 10000f, 0f);
            BoxCollider2D collider = wall.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(1f, 4f);
            try
            {
                Physics2D.SyncTransforms();
                float radius = WorldCollision2D.DefaultFootRadius;
                Vector3 overlap = wall.transform.position + Vector3.left * (0.5f + radius - 0.01f);
                Vector3 away = WorldCollision2D.Move(overlap, Vector3.left * 0.2f, radius);
                Vector3 slide = WorldCollision2D.Move(overlap, Vector3.up * 0.2f, radius);
                Vector3 outside = wall.transform.position + Vector3.left;
                Vector3 blocked = WorldCollision2D.Move(outside, Vector3.right, radius);
                Debug.Log($"[MovementCollisionChecks] away={away.x - overlap.x:F4}, slide={slide.y - overlap.y:F4}, blockedX={blocked.x - wall.transform.position.x:F4}");
                if (away.x > overlap.x - 0.15f || slide.y < overlap.y + 0.15f)
                {
                    throw new InvalidOperationException("Touching a wall prevented moving away or sliding along it.");
                }
                if (blocked.x > wall.transform.position.x - 0.5f - radius + 0.01f)
                {
                    throw new InvalidOperationException("A movement sweep crossed the solid wall.");
                }
                Debug.Log("[MovementCollisionChecks] PASS: real player prefab up/down simulation, eight FLARE directions, contact release, tangential slide and solid wall blocking.");
            }
            finally
            {
                Object.DestroyImmediate(wall);
                Physics2D.SyncTransforms();
            }
        }
    }
}