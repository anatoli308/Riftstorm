using System;
using System.Collections.Generic;

namespace Riftstorm.Game.Input
{
    /// <summary>What a press of <see cref="GameActions.Menu"/> (Escape) can do, in the order it is tried.</summary>
    public enum EscapeStep
    {
        /// <summary>The game menu is open: go back one page or close it.</summary>
        CloseMenu = 0,
        /// <summary>The chat input is open: close it without sending.</summary>
        CloseChat = 1,
        /// <summary>A ground target is being picked: cancel the pick.</summary>
        CancelGroundTarget = 2,
        /// <summary>Character, inventory or spellbook are open: close them.</summary>
        CloseWindows = 3,
        /// <summary>A target is locked or a walk/follow command runs: clear the target and stop.</summary>
        ClearTargetAndStop = 4,
        /// <summary>Nothing else took the press: open the game menu.</summary>
        OpenMenu = 5,
    }

    /// <summary>
    /// The one ordered chain behind Escape. Whoever can react registers for its step; a press goes
    /// to the first step in the order of <see cref="EscapeStep"/> that has something to do, and to
    /// every handler of that step.
    /// </summary>
    public static class EscapeChain
    {
        private const int StepCount = (int)EscapeStep.OpenMenu + 1;

        private sealed class Handler
        {
            public object Owner;
            public EscapeStep Step;
            public Func<bool> CanConsume;
            public Action Consume;
        }

        private static readonly List<Handler> s_Handlers = new(12);
        private static readonly bool[] s_Available = new bool[StepCount];

        /// <summary>Registers a handler of <paramref name="step"/> for <paramref name="owner"/>.</summary>
        /// <param name="owner">Object that removes the handler again (<see cref="Unregister"/>).</param>
        /// <param name="step">Step the handler belongs to.</param>
        /// <param name="canConsume">True while the handler has something to cancel or close.</param>
        /// <param name="consume">Cancels or closes it.</param>
        public static void Register(object owner, EscapeStep step, Func<bool> canConsume, Action consume)
        {
            s_Handlers.Add(new Handler { Owner = owner, Step = step, CanConsume = canConsume, Consume = consume });
        }

        /// <summary>Removes every handler of <paramref name="owner"/>.</summary>
        public static void Unregister(object owner)
        {
            for (int index = s_Handlers.Count - 1; index >= 0; index--)
            {
                if (ReferenceEquals(s_Handlers[index].Owner, owner))
                {
                    s_Handlers.RemoveAt(index);
                }
            }
        }

        /// <summary>The order as a pure function: the first step that has something to do, else <see cref="EscapeStep.OpenMenu"/>.</summary>
        /// <param name="available">One flag per <see cref="EscapeStep"/>, true when that step can consume the press.</param>
        public static EscapeStep Resolve(IReadOnlyList<bool> available)
        {
            for (int step = 0; step < available.Count && step < StepCount; step++)
            {
                if (available[step])
                {
                    return (EscapeStep)step;
                }
            }
            return EscapeStep.OpenMenu;
        }

        /// <summary>Handles one press: runs the handlers of the step that <see cref="Resolve"/> picks.</summary>
        /// <returns>The step that took the press.</returns>
        public static EscapeStep Run()
        {
            Array.Clear(s_Available, 0, s_Available.Length);
            for (int index = 0; index < s_Handlers.Count; index++)
            {
                Handler handler = s_Handlers[index];
                if (!s_Available[(int)handler.Step] && handler.CanConsume())
                {
                    s_Available[(int)handler.Step] = true;
                }
            }
            EscapeStep step = Resolve(s_Available);
            for (int index = s_Handlers.Count - 1; index >= 0; index--)
            {
                Handler handler = s_Handlers[index];
                if (handler.Step == step && handler.CanConsume())
                {
                    handler.Consume();
                }
            }
            return step;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Handlers.Clear();
        }
    }
}
