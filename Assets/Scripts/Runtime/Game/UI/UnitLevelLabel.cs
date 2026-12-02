using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Keeps the level badge of a unit frame current: NPCs show <see cref="UnitStats.Level"/>,
    /// players their <see cref="PlayerProgression.Level"/> and follow
    /// <see cref="PlayerProgression.LevelChanged"/> while the unit stays bound.
    /// </summary>
    internal sealed class UnitLevelLabel
    {
        private Label m_Label;
        private PlayerProgression m_Progression;

        /// <summary>Shows the level of <paramref name="stats"/> in <paramref name="label"/> and follows it.</summary>
        /// <param name="label">Level text of the frame.</param>
        /// <param name="stats">Unit the frame shows.</param>
        public void Bind(Label label, UnitStats stats)
        {
            Unbind();
            if (label == null || stats == null)
            {
                return;
            }
            m_Label = label;
            if (stats.TryGetComponent(out PlayerProgression progression))
            {
                m_Progression = progression;
                m_Progression.LevelChanged += OnLevelChanged;
            }
            OnLevelChanged(m_Progression != null ? m_Progression.Level : stats.Level);
        }

        /// <summary>Stops following the bound unit.</summary>
        public void Unbind()
        {
            if (m_Progression != null)
            {
                m_Progression.LevelChanged -= OnLevelChanged;
                m_Progression = null;
            }
            m_Label = null;
        }

        private void OnLevelChanged(int level)
        {
            m_Label.text = level.ToString();
        }
    }
}
