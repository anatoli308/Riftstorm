using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Spielt ein FLARE-Power-Sheet (<see cref="PowerSheetDefinition"/>) auf einem
    /// <see cref="SpriteRenderer"/> ab. Der Hotspot jedes Frames liegt auf dem Transform des Layers.
    /// </summary>
    /// <remarks>
    /// Regeln (<see cref="PowerSheetRules"/>): ein Sheet mit acht gezeichneten Richtungen zeigt die
    /// gemeldete Richtung, jedes andere Richtung 0. <c>looped</c> wiederholt sich, solange die
    /// Phase wiederholt, sonst spielt es einen Durchgang; <c>play_once</c> spielt einmal,
    /// <c>back_forth</c> einmal vor und zurueck. Nach dem letzten Durchgang ist der Layer leer.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PowerSheetPlayer : SpellLayerPlayer
    {
        private SpriteRenderer m_Renderer;
        private PowerSheetDefinition m_Sheet;
        private Sprite[][] m_Sprites;
        private int m_Direction;
        private int m_Step;
        private int m_PassSteps;
        private float m_StepSeconds;
        private float m_Accumulator;
        private bool m_Repeat;
        private bool m_Finished = true;

        /// <inheritdoc/>
        public override bool IsFinished => m_Finished;

        /// <inheritdoc/>
        public override bool IsShowing => m_Renderer != null && m_Renderer.sprite != null;

        /// <inheritdoc/>
        public override SpriteRenderer Renderer
        {
            get
            {
                if (m_Renderer == null)
                {
                    m_Renderer = GetComponent<SpriteRenderer>();
                }
                return m_Renderer;
            }
        }

        /// <summary>Startet die Wiedergabe von <paramref name="sheet"/> mit dem ersten Frame.</summary>
        /// <param name="sheet">Das Sheet; <c>null</c> oder ohne ladbare Textur beendet sofort.</param>
        /// <param name="screenDirection">Flug- oder Blickrichtung auf dem Bildschirm.</param>
        /// <param name="phaseLoops"><c>true</c>, wenn die Phase wiederholt (Flug, Aura, Boden mit Dauer).</param>
        public void Play(PowerSheetDefinition sheet, Vector2 screenDirection, bool phaseLoops)
        {
            m_Sheet = sheet;
            m_Sprites = PowerSheetSprites.Get(sheet);
            if (m_Sprites == null || sheet.FramesCount <= 0)
            {
                Stop();
                return;
            }
            m_Direction = PowerSheetRules.DirectionFor(sheet, screenDirection);
            m_PassSteps = PowerSheetRules.PassSteps(sheet.PlayMode, sheet.FramesCount);
            m_StepSeconds = sheet.FrameSeconds;
            m_Repeat = PowerSheetRules.Repeats(sheet.PlayMode, phaseLoops);
            m_Step = 0;
            m_Accumulator = 0f;
            m_Finished = false;
            ApplyStep();
        }

        /// <inheritdoc/>
        public override void SetDirection(Vector2 screenDirection)
        {
            if (m_Finished || m_Sheet == null || !m_Sheet.IsDirectional)
            {
                return;
            }
            int direction = PowerSheetRules.DirectionIndex(screenDirection);
            if (direction != m_Direction)
            {
                m_Direction = direction;
                ApplyStep();
            }
        }

        /// <inheritdoc/>
        public override void StopLooping()
        {
            m_Repeat = false;
        }

        /// <inheritdoc/>
        public override bool ResumeLooping(SpellAnimationLoop loop)
        {
            if (m_Finished || m_Sheet == null)
            {
                return false;
            }
            m_Repeat = PowerSheetRules.Repeats(m_Sheet.PlayMode, loop != SpellAnimationLoop.Once);
            return true;
        }

        /// <inheritdoc/>
        public override void Stop()
        {
            m_Finished = true;
            Renderer.sprite = null;
        }

        private void Update()
        {
            // Ein einzelner wiederholter Frame aendert sich nie.
            if (m_Finished || (m_Repeat && m_PassSteps == 1))
            {
                return;
            }
            m_Accumulator += Time.deltaTime;
            while (m_Accumulator >= m_StepSeconds && !m_Finished)
            {
                m_Accumulator -= m_StepSeconds;
                Advance();
            }
        }

        private void Advance()
        {
            int next = m_Step + 1;
            if (next >= m_PassSteps)
            {
                if (!m_Repeat)
                {
                    Stop();
                    return;
                }
                next = 0;
            }
            m_Step = next;
            ApplyStep();
        }

        private void ApplyStep()
        {
            int frame = PowerSheetRules.FrameAt(m_Sheet.PlayMode, m_Sheet.FramesCount, m_Step);
            Renderer.sprite = m_Sprites[frame][m_Direction];
        }
    }
}
