using UnityEngine;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Reports physics queries whose fixed candidate buffer came back full, which means further
    /// candidates were dropped. At most one warning per interval, so a crowded spot does not
    /// flood the log.
    /// </summary>
    public static class CandidateBufferWarning
    {
        /// <summary>Seconds between two warnings.</summary>
        public const float IntervalSeconds = 10f;

        private static float s_NextWarningAt;

        /// <summary>Whether a query that returned <paramref name="hits"/> results filled its buffer.</summary>
        public static bool IsFull(int hits, int capacity)
        {
            return capacity > 0 && hits >= capacity;
        }

        /// <summary>Logs a warning when the buffer of a query is full and the last warning is old enough.</summary>
        /// <param name="query">Name of the query for the log.</param>
        /// <param name="hits">Number of results the query returned.</param>
        /// <param name="capacity">Size of the buffer.</param>
        public static void ReportIfFull(string query, int hits, int capacity)
        {
            if (!IsFull(hits, capacity))
            {
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (now < s_NextWarningAt)
            {
                return;
            }
            s_NextWarningAt = now + IntervalSeconds;
            Debug.LogWarning($"[{query}] candidate buffer is full ({capacity}); further candidates were ignored.");
        }

        // Without a domain reload the timestamp would survive play mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetWarningTime()
        {
            s_NextWarningAt = 0f;
        }
    }
}
