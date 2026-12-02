using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>Strict value readers shared by the parsers of the progression data files.</summary>
    internal static class ProgressionJson
    {
        /// <summary>Parses <paramref name="json"/> as an object; reports a problem and returns <c>null</c> otherwise.</summary>
        /// <param name="json">Text of the document; may be <c>null</c>.</param>
        /// <param name="name">Name of the document in messages.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static JObject ReadObject(string json, string name, Action<string> warn)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            try
            {
                if (JToken.Parse(json) is JObject root)
                {
                    return root;
                }
                warn?.Invoke($"{name}: the document must be an object");
            }
            catch (JsonException exception)
            {
                warn?.Invoke($"{name}: invalid JSON ({exception.Message})");
            }
            return null;
        }

        /// <summary>Reads a whole number within <paramref name="min"/>..<paramref name="max"/>.</summary>
        public static bool TryInt(JObject row, string key, int min, int max, out int value)
        {
            value = 0;
            if (row[key] is not JValue token || token.Type != JTokenType.Integer)
            {
                return false;
            }
            long number = (long)token;
            if (number < min || number > max)
            {
                return false;
            }
            value = (int)number;
            return true;
        }

        /// <summary>Reads a finite number above 0.</summary>
        public static bool TryPositiveNumber(JObject row, string key, out float value)
        {
            value = 0f;
            if (row[key] is not JValue token || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
            {
                return false;
            }
            value = (float)token;
            return value > 0f && !float.IsInfinity(value);
        }
    }
}
