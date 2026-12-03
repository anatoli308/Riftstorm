using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Core.Configuration
{
    /// <summary>
    /// Reads the numbers of a grouped tuning document (<c>{ "group": { "key": number } }</c>).
    /// Every read names its default and its allowed range: a missing key, a wrong type or a
    /// value outside the range keeps the default and reports one warning. Keys and groups that
    /// start with <see cref="IgnoredPrefix"/> are documentation and are never read. Values at
    /// the top level of the document are read with <see cref="RootGroup"/> as group.
    /// </summary>
    public sealed class TuningJson
    {
        /// <summary>Prefix of keys that hold comments, e.g. <c>_comment</c>.</summary>
        public const string IgnoredPrefix = "_";

        /// <summary>Group name of values that sit at the top level of the document.</summary>
        public const string RootGroup = "";

        private readonly JObject m_Root;
        private readonly Action<string> m_Warn;
        private readonly HashSet<string> m_ReadKeys = new(StringComparer.Ordinal);
        private readonly HashSet<string> m_RequestedGroups = new(StringComparer.Ordinal);

        private TuningJson(JObject root, Action<string> warn)
        {
            m_Root = root;
            m_Warn = warn;
        }

        /// <summary>Source without a document: every read returns its default and nothing is reported.</summary>
        public static TuningJson DefaultsOnly { get; } = new(null, null);

        /// <summary>
        /// Parses <paramref name="json"/>. Returns <c>null</c> and reports one warning when the
        /// text is not a JSON object.
        /// </summary>
        /// <param name="json">Text of the tuning document.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static TuningJson Parse(string json, Action<string> warn)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(json) && JToken.Parse(json) is JObject root)
                {
                    return new TuningJson(root, warn);
                }
                warn?.Invoke("document is not a JSON object; all defaults stay active");
            }
            catch (JsonException exception)
            {
                warn?.Invoke($"invalid JSON ({exception.Message}); all defaults stay active");
            }
            return null;
        }

        /// <summary>Whole number <c>group.key</c> within <paramref name="min"/>..<paramref name="max"/> (inclusive).</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the value inside the group.</param>
        /// <param name="fallback">Default that stays when the value is missing or rejected.</param>
        /// <param name="min">Smallest allowed value.</param>
        /// <param name="max">Largest allowed value.</param>
        public int Int(string group, string key, int fallback, int min, int max = int.MaxValue)
        {
            JToken token = Find(group, key);
            if (token == null)
            {
                return fallback;
            }
            if (token.Type != JTokenType.Integer || ((JValue)token).Value is not long value)
            {
                Reject(group, key, token, "a whole number is expected", fallback);
                return fallback;
            }
            if (value < min || value > max)
            {
                Reject(group, key, token, FormattableString.Invariant($"allowed range is {min}..{max}"), fallback);
                return fallback;
            }
            return (int)value;
        }

        /// <summary>Number <c>group.key</c> within <paramref name="min"/>..<paramref name="max"/> (inclusive).</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the value inside the group.</param>
        /// <param name="fallback">Default that stays when the value is missing or rejected.</param>
        /// <param name="min">Smallest allowed value.</param>
        /// <param name="max">Largest allowed value.</param>
        public float Float(string group, string key, float fallback, float min, float max = float.MaxValue)
        {
            return ReadFloat(group, key, fallback, min, max, minExclusive: false);
        }

        /// <summary>Number <c>group.key</c> that must be greater than zero, e.g. because the rule divides by it.</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the value inside the group.</param>
        /// <param name="fallback">Default that stays when the value is missing or rejected.</param>
        /// <param name="max">Largest allowed value.</param>
        public float PositiveFloat(string group, string key, float fallback, float max = float.MaxValue)
        {
            return ReadFloat(group, key, fallback, 0f, max, minExclusive: true);
        }

        /// <summary>Switch <c>group.key</c>: <c>true</c> or <c>false</c>.</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the value inside the group.</param>
        /// <param name="fallback">Default that stays when the value is missing or rejected.</param>
        public bool Bool(string group, string key, bool fallback)
        {
            JToken token = Find(group, key);
            if (token == null)
            {
                return fallback;
            }
            if (token.Type != JTokenType.Boolean)
            {
                Reject(group, key, token, "true or false is expected", fallback);
                return fallback;
            }
            return (bool)token;
        }

        /// <summary>List of whole numbers <c>group.key</c>, each at least <paramref name="min"/>.</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the list inside the group.</param>
        /// <param name="fallback">Default that stays when the list is missing or rejected.</param>
        /// <param name="min">Smallest allowed element.</param>
        public int[] IntList(string group, string key, int[] fallback, int min)
        {
            if (Find(group, key) is not JToken token)
            {
                return fallback;
            }
            if (token is not JArray array)
            {
                RejectList(group, key, "a list of whole numbers is expected");
                return fallback;
            }
            int[] values = new int[array.Count];
            for (int index = 0; index < values.Length; index++)
            {
                JToken element = array[index];
                if (element.Type != JTokenType.Integer || ((JValue)element).Value is not long value
                    || value < min || value > int.MaxValue)
                {
                    RejectList(group, key, FormattableString.Invariant($"every element must be a whole number of at least {min}"));
                    return fallback;
                }
                values[index] = (int)value;
            }
            return values;
        }

        /// <summary>List of texts <c>group.key</c>.</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the list inside the group.</param>
        /// <param name="fallback">Default that stays when the list is missing or rejected.</param>
        public string[] StringList(string group, string key, string[] fallback)
        {
            if (Find(group, key) is not JToken token)
            {
                return fallback;
            }
            if (token is not JArray array)
            {
                RejectList(group, key, "a list of texts is expected");
                return fallback;
            }
            string[] values = new string[array.Count];
            for (int index = 0; index < values.Length; index++)
            {
                if (array[index].Type != JTokenType.String)
                {
                    RejectList(group, key, "every element must be a text");
                    return fallback;
                }
                values[index] = (string)array[index];
            }
            return values;
        }

        /// <summary>Non-empty text <c>group.key</c>.</summary>
        /// <param name="group">Name of the group object.</param>
        /// <param name="key">Name of the value inside the group.</param>
        /// <param name="fallback">Default that stays when the value is missing or rejected.</param>
        public string Text(string group, string key, string fallback)
        {
            JToken token = Find(group, key);
            if (token == null)
            {
                return fallback;
            }
            if (token.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
            {
                Reject(group, key, token, "a non-empty text is expected", fallback);
                return fallback;
            }
            return (string)token;
        }

        /// <summary>Reports a problem that spans several values, e.g. a minimum above its maximum.</summary>
        /// <param name="message">Message without log tag.</param>
        public void Warn(string message)
        {
            m_Warn?.Invoke(message);
        }

        /// <summary>Reports every group and key of the document that no read asked for.</summary>
        public void WarnUnknownKeys()
        {
            if (m_Root == null)
            {
                return;
            }
            foreach (JProperty groupProperty in m_Root.Properties())
            {
                if (IsIgnored(groupProperty.Name) || m_ReadKeys.Contains(groupProperty.Name))
                {
                    continue;
                }
                if (!m_RequestedGroups.Contains(groupProperty.Name) || groupProperty.Value is not JObject groupObject)
                {
                    Warn($"unknown group '{groupProperty.Name}' is ignored");
                    continue;
                }
                foreach (JProperty valueProperty in groupObject.Properties())
                {
                    string fullKey = FullKey(groupProperty.Name, valueProperty.Name);
                    if (!IsIgnored(valueProperty.Name) && !m_ReadKeys.Contains(fullKey))
                    {
                        Warn($"unknown key '{fullKey}' is ignored");
                    }
                }
            }
        }

        private float ReadFloat(string group, string key, float fallback, float min, float max, bool minExclusive)
        {
            JToken token = Find(group, key);
            if (token == null)
            {
                return fallback;
            }
            if (!TryGetNumber(token, out float value))
            {
                Reject(group, key, token, "a finite number is expected", fallback);
                return fallback;
            }
            bool belowMin = minExclusive ? value <= min : value < min;
            if (belowMin || value > max)
            {
                string lower = minExclusive ? "greater than" : "at least";
                Reject(group, key, token, FormattableString.Invariant($"allowed is {lower} {min} and at most {max}"), fallback);
                return fallback;
            }
            return value;
        }

        private static bool TryGetNumber(JToken token, out float value)
        {
            object raw = token is JValue jsonValue ? jsonValue.Value : null;
            double number = raw is long whole ? whole : raw is double fraction ? fraction : double.NaN;
            value = (float)number;
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>Token of <c>group.key</c>; <c>null</c> without a document or when the key is missing.</summary>
        private JToken Find(string group, string key)
        {
            if (m_Root == null)
            {
                return null;
            }
            JObject groupObject = FindGroup(group);
            if (groupObject == null)
            {
                return null;
            }
            m_ReadKeys.Add(FullKey(group, key));
            if (!groupObject.TryGetValue(key, out JToken token))
            {
                Warn($"missing key '{FullKey(group, key)}'; the default stays active");
                return null;
            }
            return token;
        }

        /// <summary>Object of <paramref name="group"/>; the document itself for <see cref="RootGroup"/>.</summary>
        private JObject FindGroup(string group)
        {
            if (group.Length == 0)
            {
                return m_Root;
            }
            bool firstRequest = m_RequestedGroups.Add(group);
            if (m_Root[group] is JObject groupObject)
            {
                return groupObject;
            }
            if (firstRequest)
            {
                Warn($"missing group '{group}'; the defaults of all its keys stay active");
            }
            return null;
        }

        private void RejectList(string group, string key, string reason)
        {
            Warn($"invalid list '{FullKey(group, key)}' ({reason}); the default stays active");
        }

        private void Reject(string group, string key, JToken token, string reason, object fallback)
        {
            string shown = token.ToString(Formatting.None);
            Warn(FormattableString.Invariant(
                $"invalid value {shown} for '{FullKey(group, key)}' ({reason}); the default {fallback} stays active"));
        }

        private static bool IsIgnored(string name) => name.StartsWith(IgnoredPrefix, StringComparison.Ordinal);

        private static string FullKey(string group, string key) => group.Length == 0 ? key : group + "." + key;
    }
}
