using System.Collections.Generic;

namespace Riftstorm.Game.Persistence
{
    /// <summary>
    /// Outcome of applying a <see cref="Riftstorm.Core.Characters.CharacterSnapshot"/> to a player.
    /// A refused snapshot changed nothing and must not be overwritten by a later save; an applied
    /// one lists every entry that had to be repaired, dropped or lost.
    /// </summary>
    public sealed class SnapshotApplyResult
    {
        /// <summary>Creates the result of an applied snapshot without warnings.</summary>
        public SnapshotApplyResult()
        {
            Applied = true;
        }

        private SnapshotApplyResult(string error)
        {
            Error = error;
        }

        /// <summary>True when the snapshot was applied; false when it was refused as a whole.</summary>
        public bool Applied { get; }

        /// <summary>Reason of a refusal; <c>null</c> when applied.</summary>
        public string Error { get; }

        /// <summary>One message per entry that was repaired, dropped or lost.</summary>
        public List<string> Warnings { get; } = new();

        /// <summary>Items dropped because their template no longer exists.</summary>
        public int DroppedItems { get; private set; }

        /// <summary>Stacks lost because the inventory had no free slot for them.</summary>
        public int LostItems { get; private set; }

        /// <summary>Result of a snapshot that was not applied.</summary>
        /// <param name="error">Reason.</param>
        public static SnapshotApplyResult Refused(string error) => new(error);

        /// <summary>Records a repaired entry.</summary>
        /// <param name="message">What happened.</param>
        public void Warn(string message)
        {
            Warnings.Add(message);
        }

        /// <summary>Records an item whose template no longer exists.</summary>
        /// <param name="message">What happened.</param>
        public void Dropped(string message)
        {
            DroppedItems++;
            Warnings.Add(message);
        }

        /// <summary>Records a stack that found no slot.</summary>
        /// <param name="message">What happened.</param>
        public void Lost(string message)
        {
            LostItems++;
            Warnings.Add(message);
        }
    }
}
