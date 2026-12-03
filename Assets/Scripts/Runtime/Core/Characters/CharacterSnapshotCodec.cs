using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Core.Characters
{
    /// <summary>
    /// Writes and reads a <see cref="CharacterSnapshot"/> as the JSON object the account service
    /// stores. Unknown keys are ignored, missing parts keep their defaults; a snapshot of a newer
    /// format is refused, so the caller does not overwrite what it cannot read.
    /// </summary>
    public static class CharacterSnapshotCodec
    {
        /// <summary>Largest state the account service accepts, in UTF-8 bytes.</summary>
        public const int MaxStateBytes = 256 * 1024;

        private const string VersionKey = "version";

        private static readonly JsonSerializerSettings s_Settings = new()
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            Formatting = Formatting.None,
        };

        /// <summary>The snapshot as compact JSON.</summary>
        /// <param name="snapshot">Snapshot to write.</param>
        public static string ToJson(CharacterSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            return JsonConvert.SerializeObject(snapshot, s_Settings);
        }

        /// <summary>Size of <paramref name="json"/> as the account service counts it.</summary>
        /// <param name="json">Text from <see cref="ToJson"/>.</param>
        public static int SizeInBytes(string json)
        {
            return string.IsNullOrEmpty(json) ? 0 : Encoding.UTF8.GetByteCount(json);
        }

        /// <summary>
        /// Reads a snapshot. Fails for text that is no JSON object, has no valid version, has a
        /// newer version than <see cref="CharacterSnapshot.CurrentVersion"/> or holds a value of
        /// the wrong kind; the stored state must then be left untouched.
        /// </summary>
        /// <param name="json">Text of the stored state.</param>
        /// <param name="snapshot">The snapshot on success, else <c>null</c>.</param>
        /// <param name="error">Reason of a failure, else <c>null</c>.</param>
        public static bool TryFromJson(string json, out CharacterSnapshot snapshot, out string error)
        {
            snapshot = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "The character state is empty.";
                return false;
            }
            try
            {
                if (JToken.Parse(json) is not JObject root)
                {
                    error = "The character state is not a JSON object.";
                    return false;
                }
                if (!TryReadVersion(root, out int version, out error))
                {
                    return false;
                }
                CharacterSnapshot read = root.ToObject<CharacterSnapshot>(JsonSerializer.Create(s_Settings));
                read.Version = version;
                FillMissingParts(read);
                snapshot = read;
                return true;
            }
            catch (Exception exception) when (exception is JsonException or OverflowException or FormatException)
            {
                error = $"The character state cannot be read: {exception.Message}";
                return false;
            }
        }

        private static bool TryReadVersion(JObject root, out int version, out string error)
        {
            version = 0;
            JToken token = root[VersionKey];
            if (token == null || token.Type != JTokenType.Integer || (long)token < 1 || (long)token > int.MaxValue)
            {
                error = "The character state has no valid version.";
                return false;
            }
            version = (int)token;
            if (version > CharacterSnapshot.CurrentVersion)
            {
                error = $"The character state has version {version}; this build reads up to version {CharacterSnapshot.CurrentVersion}.";
                return false;
            }
            error = null;
            return true;
        }

        // An explicit JSON null replaces the default list of a property.
        private static void FillMissingParts(CharacterSnapshot snapshot)
        {
            snapshot.SpentStats ??= new Dictionary<string, int>();
            snapshot.Spells ??= new List<SnapshotSpell>();
            snapshot.Bags ??= new List<SnapshotSlotItem>();
            snapshot.Inventory ??= new List<SnapshotStack>();
            snapshot.Equipment ??= new List<SnapshotSlotItem>();
            snapshot.Spells.RemoveAll(spell => spell == null);
            snapshot.Bags.RemoveAll(entry => entry == null || entry.Item == null);
            snapshot.Inventory.RemoveAll(entry => entry == null || entry.Item == null);
            snapshot.Equipment.RemoveAll(entry => entry == null || entry.Item == null);
        }
    }
}
