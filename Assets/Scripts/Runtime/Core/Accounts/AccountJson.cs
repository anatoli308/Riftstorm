using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Core.Accounts
{
    /// <summary>
    /// Writes and reads the bodies of the account service: compact JSON with the snake_case keys of
    /// the DTOs. Reading fails when a field the service always sends is missing or of the wrong
    /// kind, so a half-understood answer is never used.
    /// </summary>
    public static class AccountJson
    {
        private static readonly JsonSerializerSettings s_Settings = new()
        {
            Formatting = Formatting.None,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            DateParseHandling = DateParseHandling.None,
        };

        /// <summary>The request body of <paramref name="request"/>.</summary>
        /// <param name="request">One of the request DTOs.</param>
        public static string Write(object request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }
            return JsonConvert.SerializeObject(request, s_Settings);
        }

        /// <summary>Reads an answer body into <typeparamref name="T"/>.</summary>
        /// <param name="json">Body of the answer.</param>
        /// <param name="value">The answer on success, else <c>null</c>.</param>
        /// <returns>False for empty text, broken JSON, a missing required field or a value of the wrong kind.</returns>
        public static bool TryRead<T>(string json, out T value) where T : class
        {
            value = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }
            try
            {
                value = JsonConvert.DeserializeObject<T>(json, s_Settings);
                return value != null;
            }
            catch (Exception exception) when (exception is JsonException or OverflowException or FormatException or InvalidCastException)
            {
                value = null;
                return false;
            }
        }
    }

    /// <summary>
    /// Keeps a JSON value as text: the character state is an object for the account service, but
    /// only <see cref="Riftstorm.Core.Characters.CharacterSnapshotCodec"/> reads it.
    /// </summary>
    internal sealed class RawJsonConverter : JsonConverter
    {
        /// <inheritdoc/>
        public override bool CanConvert(Type objectType) => objectType == typeof(string);

        /// <inheritdoc/>
        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            return reader.TokenType == JsonToken.Null ? null : JToken.Load(reader).ToString(Formatting.None);
        }

        /// <inheritdoc/>
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value is string json && json.Length > 0)
            {
                writer.WriteRawValue(json);
                return;
            }
            writer.WriteNull();
        }
    }
}
