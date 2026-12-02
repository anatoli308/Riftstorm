using System;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Idle wandering of an NPC around its home: picks a destination within the wander distance,
    /// then pauses before the next walk. Holds only the state; the controller moves the NPC.
    /// </summary>
    public sealed class NpcWander
    {
        /// <summary>Default of the shortest pause between two walks in seconds; the value in effect is <see cref="NpcTuning.WanderMinPauseSeconds"/>.</summary>
        public const float MinPauseSeconds = 3f;

        /// <summary>Default of the longest pause between two walks in seconds; the value in effect is <see cref="NpcTuning.WanderMaxPauseSeconds"/>.</summary>
        public const float MaxPauseSeconds = 8f;

        private readonly Func<float> m_Random01;
        private float m_NextStepAt;
        private float m_GiveUpAt;
        private bool m_Walking;
        private Vector3 m_Destination;

        /// <summary>Creates a resting wander state.</summary>
        /// <param name="random01">Random source: a value from 0 to 1 per call.</param>
        public NpcWander(Func<float> random01)
        {
            m_Random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
        }

        /// <summary>True while the NPC is on its way to <see cref="Destination"/>.</summary>
        public bool IsWalking => m_Walking;

        /// <summary>Point the current walk leads to.</summary>
        public Vector3 Destination => m_Destination;

        /// <summary>
        /// Point around <paramref name="home"/> that is at most <paramref name="wanderCells"/> map
        /// cells away, evenly spread over that area.
        /// </summary>
        /// <param name="home">Home position in world units.</param>
        /// <param name="wanderCells">Wander distance in map cells.</param>
        /// <param name="angle01">Random value from 0 to 1 for the direction.</param>
        /// <param name="distance01">Random value from 0 to 1 for the distance.</param>
        public static Vector3 PickDestination(Vector3 home, float wanderCells, float angle01, float distance01)
        {
            float cells = Mathf.Max(0f, wanderCells) * Mathf.Sqrt(Mathf.Clamp01(distance01));
            Vector2 offset = CellMapSpace.EllipsePoint(cells, Mathf.Clamp01(angle01) * 2f * Mathf.PI);
            return new Vector3(home.x + offset.x, home.y + offset.y, home.z);
        }

        /// <summary>Pause in seconds between two walks for a random value from 0 to 1.</summary>
        public static float PauseSeconds(float random01)
        {
            NpcTuning tuning = NpcTuning.Current;
            return Mathf.Lerp(tuning.WanderMinPauseSeconds, tuning.WanderMaxPauseSeconds, Mathf.Clamp01(random01));
        }

        /// <summary>
        /// Starts over with a random first pause between zero and the longest pause, so NPCs that
        /// spawn together do not start walking together.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        public void Stagger(float now)
        {
            m_Walking = false;
            m_NextStepAt = now + NpcTuning.Current.WanderMaxPauseSeconds * Mathf.Clamp01(m_Random01());
        }

        /// <summary>Ends a walk, wherever the NPC stands, and waits a random pause.</summary>
        /// <param name="now">Current time in seconds.</param>
        public void Rest(float now)
        {
            m_Walking = false;
            m_NextStepAt = now + PauseSeconds(m_Random01());
        }

        /// <summary>True when the pause is over and the next walk may start.</summary>
        /// <param name="now">Current time in seconds.</param>
        public bool IsStepDue(float now)
        {
            return !m_Walking && now >= m_NextStepAt;
        }

        /// <summary>Random destination for the next walk.</summary>
        /// <param name="home">Home position in world units.</param>
        /// <param name="wanderCells">Wander distance in map cells.</param>
        public Vector3 NextDestination(Vector3 home, float wanderCells)
        {
            return PickDestination(home, wanderCells, m_Random01(), m_Random01());
        }

        /// <summary>Starts a walk.</summary>
        /// <param name="destination">Point to walk to.</param>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="travelSeconds">Time the straight line takes at walking speed.</param>
        public void Begin(Vector3 destination, float now, float travelSeconds)
        {
            m_Walking = true;
            m_Destination = destination;
            NpcTuning tuning = NpcTuning.Current;
            m_GiveUpAt = now + Mathf.Max(0f, travelSeconds) * tuning.WanderGiveUpTravelTimeFactor
                + tuning.WanderGiveUpMarginSeconds;
        }

        /// <summary>True when the current walk has taken too long, e.g. because something holds the NPC.</summary>
        /// <param name="now">Current time in seconds.</param>
        public bool ShouldGiveUp(float now)
        {
            return m_Walking && now >= m_GiveUpAt;
        }
    }
}
