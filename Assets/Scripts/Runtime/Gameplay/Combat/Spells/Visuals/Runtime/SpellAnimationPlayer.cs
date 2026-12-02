using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Spielt eine <see cref="SpellAnimationDefinition"/> auf einem
    /// <see cref="SpriteRenderer"/> ab. Tickt frame-genau im <c>Update</c>
    /// per akkumuliertem Zeitdelta (kein Polling, keine Coroutines).
    /// Bietet One-Shot- und Loop-Wiedergabe (<see cref="SpellAnimationLoop"/>);
    /// das Ende einer Wiedergabe meldet <see cref="IsFinished"/>.
    /// </summary>
    /// <remarks>
    /// Kennt selbst keinerlei Spell-Logik — wird vom <see cref="SpellKitPlayback"/>
    /// instanziiert und gesteuert. So bleibt der Player wiederverwendbar für
    /// jede Phase (Casting/Travel/Impact/Aura).
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpellAnimationPlayer : SpellLayerPlayer
    {
        private SpriteRenderer m_Renderer;
        private SpellAnimationDefinition m_Anim;
        private bool m_Loop;
        private int m_LoopStart;
        private int m_LoopEnd;
        private float m_FrameDuration;
        private float m_Accumulator;
        private int m_FrameIndex;
        private bool m_Finished = true;

        /// <inheritdoc/>
        public override bool IsFinished => m_Finished;

        /// <inheritdoc/>
        public override bool IsShowing => m_Anim != null;

        /// <summary>Aktuell laufende Animationsdefinition (oder <c>null</c>).</summary>
        public SpellAnimationDefinition CurrentAnim => m_Anim;

        /// <inheritdoc/>
        public override SpriteRenderer Renderer
        {
            get
            {
                EnsureRenderer();
                return m_Renderer;
            }
        }

        /// <summary>
        /// Startet die Wiedergabe von <paramref name="anim"/>. Setzt Frame 0 sofort.
        /// </summary>
        /// <param name="anim">Animationsdefinition; bei <c>null</c> beendet sich der Player sofort.</param>
        /// <param name="loop">Wiederholungs-Art.</param>
        public void Play(SpellAnimationDefinition anim, SpellAnimationLoop loop)
        {
            EnsureRenderer();
            m_Anim = anim;
            m_FrameIndex = 0;
            m_Accumulator = 0f;
            m_Finished = false;

            if (anim == null || anim.FramesCount <= 0)
            {
                Stop();
                return;
            }

            ConfigureLoop(anim, loop);
            m_FrameDuration = Mathf.Max(anim.DelayMs, 1) / 1000f;
            ApplyFrame(0);
        }

        /// <inheritdoc/>
        public override void StopLooping()
        {
            m_Loop = false;
        }

        /// <inheritdoc/>
        public override bool ResumeLooping(SpellAnimationLoop loop)
        {
            if (m_Finished || m_Anim == null)
            {
                return false;
            }
            ConfigureLoop(m_Anim, loop);
            return true;
        }

        /// <inheritdoc/>
        public override void Stop()
        {
            m_Anim = null;
            m_Finished = true;
            if (m_Renderer != null)
            {
                m_Renderer.sprite = null;
            }
        }

        void Awake()
        {
            EnsureRenderer();
        }

        void Update()
        {
            // Ein einzelner wiederholter Frame aendert sich nie.
            if (m_Finished || m_Anim == null || (m_Loop && m_LoopEnd == m_LoopStart && m_FrameIndex == m_LoopStart))
            {
                return;
            }

            m_Accumulator += Time.deltaTime;
            while (m_Accumulator >= m_FrameDuration)
            {
                m_Accumulator -= m_FrameDuration;
                AdvanceFrame();
                if (m_Finished)
                {
                    return;
                }
            }
        }

        private void ConfigureLoop(SpellAnimationDefinition anim, SpellAnimationLoop loop)
        {
            int lastFrame = anim.FramesCount - 1;
            if (anim.HasLoop)
            {
                m_LoopStart = Mathf.Clamp(anim.LoopStart, 0, lastFrame);
                m_LoopEnd = Mathf.Clamp(anim.LoopEnd, m_LoopStart, lastFrame);
                m_Loop = loop != SpellAnimationLoop.Once;
                return;
            }
            m_LoopStart = 0;
            m_LoopEnd = lastFrame;
            m_Loop = loop == SpellAnimationLoop.Whole;
        }

        private void AdvanceFrame()
        {
            int next = m_FrameIndex + 1;

            if (m_Loop && next > m_LoopEnd)
            {
                next = m_LoopStart;
            }
            else if (next >= m_Anim.FramesCount)
            {
                // Letzten Frame stehen lassen, fertig melden.
                m_Finished = true;
                return;
            }

            m_FrameIndex = next;
            ApplyFrame(next);
        }

        private void ApplyFrame(int index)
        {
            Sprite s = SpellSpriteCache.GetSprite(m_Anim, index);
            m_Renderer.sprite = s;
        }

        private void EnsureRenderer()
        {
            if (m_Renderer == null)
            {
                m_Renderer = GetComponent<SpriteRenderer>();
            }
        }
    }
}
