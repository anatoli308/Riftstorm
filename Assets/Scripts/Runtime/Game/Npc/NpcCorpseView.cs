using System.Collections.Generic;
using Riftstorm.Game.Player;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Client-side display of a dead NPC: the corpse stays for <see cref="CorpseVisibleSeconds"/>
    /// after the death animation, then its renderers and name tag are hidden until the unit lives
    /// again. Driven by the owning <see cref="NpcController"/>; holds one timestamp.
    /// </summary>
    internal sealed class NpcCorpseView
    {
        /// <summary>Seconds a corpse stays visible after its death animation.</summary>
        public static float CorpseVisibleSeconds => NpcTuning.Current.CorpseVisibleSeconds;

        private readonly GameObject m_Root;
        private readonly List<Renderer> m_HiddenRenderers = new();
        private UnitNameTag m_NameTag;
        private float m_HideAt = float.PositiveInfinity;
        private bool m_Hidden;

        /// <summary>Creates the view for the NPC object <paramref name="root"/>.</summary>
        public NpcCorpseView(GameObject root)
        {
            m_Root = root;
        }

        /// <summary>True while the corpse is hidden.</summary>
        public bool IsHidden => m_Hidden;

        /// <summary>The unit died now: keep the corpse for the animation plus the corpse time.</summary>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="deathAnimationSeconds">Length of the death animation, 0 if unknown.</param>
        public void ShowCorpse(float now, float deathAnimationSeconds)
        {
            m_HideAt = now + Mathf.Max(0f, deathAnimationSeconds) + CorpseVisibleSeconds;
        }

        /// <summary>Hides the corpse at once, for a unit whose death this client did not see.</summary>
        public void HideCorpse()
        {
            m_HideAt = float.PositiveInfinity;
            m_Hidden = true;
            Apply();
        }

        /// <summary>The unit lives again: show everything this view has hidden.</summary>
        public void ShowAlive()
        {
            m_HideAt = float.PositiveInfinity;
            if (!m_Hidden)
            {
                return;
            }
            m_Hidden = false;
            for (int index = 0; index < m_HiddenRenderers.Count; index++)
            {
                if (m_HiddenRenderers[index] != null) { m_HiddenRenderers[index].enabled = true; }
            }
            m_HiddenRenderers.Clear();
            if (m_NameTag != null) { m_NameTag.enabled = true; }
        }

        /// <summary>Hides the corpse once its time is over.</summary>
        /// <param name="now">Current time in seconds.</param>
        public void Tick(float now)
        {
            if (now >= m_HideAt)
            {
                HideCorpse();
            }
        }

        /// <summary>Hides renderers that were built after the corpse was hidden (the atlas loads asynchronously).</summary>
        public void Refresh()
        {
            if (m_Hidden)
            {
                Apply();
            }
        }

        private void Apply()
        {
            if (m_Root == null)
            {
                return;
            }
            foreach (Renderer renderer in m_Root.GetComponentsInChildren<Renderer>(true))
            {
                // Only what was visible comes back later; rings and indicators switched off elsewhere stay off.
                if (renderer.enabled)
                {
                    renderer.enabled = false;
                    m_HiddenRenderers.Add(renderer);
                }
            }
            if (m_NameTag == null) { m_Root.TryGetComponent(out m_NameTag); }
            if (m_NameTag != null) { m_NameTag.enabled = false; }
        }
    }
}
