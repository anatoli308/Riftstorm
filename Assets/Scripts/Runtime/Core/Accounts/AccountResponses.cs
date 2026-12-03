using System.Collections.Generic;
using Newtonsoft.Json;

namespace Riftstorm.Core.Accounts
{
    /// <summary>Answer of <c>POST /api/register</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class RegisterResponse
    {
        /// <summary>Id of the new account.</summary>
        [JsonProperty("account_id", Required = Required.Always)]
        public long AccountId { get; set; }

        /// <summary>Account name as stored.</summary>
        [JsonProperty("username", Required = Required.Always)]
        public string Username { get; set; }
    }

    /// <summary>Answer of <c>POST /api/login</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class LoginResponse
    {
        /// <summary>Login token; the client sends it as bearer token and in the connection request.</summary>
        [JsonProperty("token", Required = Required.Always)]
        public string Token { get; set; }

        /// <summary>Seconds until the token expires.</summary>
        [JsonProperty("expires_in_seconds", Required = Required.Always)]
        public long ExpiresInSeconds { get; set; }

        /// <summary>Id of the account.</summary>
        [JsonProperty("account_id", Required = Required.Always)]
        public long AccountId { get; set; }

        /// <summary>Account name as stored.</summary>
        [JsonProperty("username", Required = Required.Always)]
        public string Username { get; set; }
    }

    /// <summary>A character of an account as the character list shows it.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class AccountCharacter
    {
        /// <summary>Id of the character; goes into the connection request.</summary>
        [JsonProperty("id", Required = Required.Always)]
        public long Id { get; set; }

        /// <summary>Character name.</summary>
        [JsonProperty("name", Required = Required.Always)]
        public string Name { get; set; }

        /// <summary>Index of the gender in the appearance data.</summary>
        [JsonProperty("gender", Required = Required.Always)]
        public int Gender { get; set; }

        /// <summary>Index of the head among the heads of the gender.</summary>
        [JsonProperty("head", Required = Required.Always)]
        public int Head { get; set; }

        /// <summary>Level at the last save.</summary>
        [JsonProperty("level", Required = Required.Always)]
        public int Level { get; set; }

        /// <summary>Map at the last save; empty for a character that never played.</summary>
        [JsonProperty("map", Required = Required.Always)]
        public string Map { get; set; }

        /// <summary>Time of the last change in Unix seconds.</summary>
        [JsonProperty("updated_at", Required = Required.Always)]
        public long UpdatedAt { get; set; }
    }

    /// <summary>Answer of <c>GET /api/characters</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class CharacterListResponse
    {
        /// <summary>The characters of the account.</summary>
        [JsonProperty("characters", Required = Required.Always)]
        public List<AccountCharacter> Characters { get; set; } = new();

        /// <summary>Most characters an account may have.</summary>
        [JsonProperty("max_characters", Required = Required.Always)]
        public int MaxCharacters { get; set; }
    }

    /// <summary>The character of a <see cref="JoinResponse"/>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class JoinCharacter
    {
        /// <summary>Id of the character.</summary>
        [JsonProperty("id", Required = Required.Always)]
        public long Id { get; set; }

        /// <summary>Character name.</summary>
        [JsonProperty("name", Required = Required.Always)]
        public string Name { get; set; }

        /// <summary>Index of the gender in the appearance data.</summary>
        [JsonProperty("gender", Required = Required.Always)]
        public int Gender { get; set; }

        /// <summary>Index of the head among the heads of the gender.</summary>
        [JsonProperty("head", Required = Required.Always)]
        public int Head { get; set; }

        /// <summary>Level at the last save.</summary>
        [JsonProperty("level", Required = Required.Always)]
        public int Level { get; set; }

        /// <summary>The saved character snapshot as JSON text; <c>null</c> for a character that never played.</summary>
        [JsonProperty("state", Required = Required.AllowNull)]
        [JsonConverter(typeof(RawJsonConverter))]
        public string StateJson { get; set; }
    }

    /// <summary>Answer of <c>POST /api/server/join</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class JoinResponse
    {
        /// <summary>Id of the account that owns the character.</summary>
        [JsonProperty("account_id", Required = Required.Always)]
        public long AccountId { get; set; }

        /// <summary>Account name.</summary>
        [JsonProperty("username", Required = Required.Always)]
        public string Username { get; set; }

        /// <summary>Access level of the account, 0..3.</summary>
        [JsonProperty("gm_level", Required = Required.Always)]
        public int GmLevel { get; set; }

        /// <summary>The character with its saved state.</summary>
        [JsonProperty("character", Required = Required.Always)]
        public JoinCharacter Character { get; set; }
    }

    /// <summary>One game server of a <see cref="StatusResponse"/>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class ServerPopulation
    {
        /// <summary>Name of the game server.</summary>
        [JsonProperty("name", Required = Required.Always)]
        public string Name { get; set; }

        /// <summary>Account characters online there.</summary>
        [JsonProperty("players", Required = Required.Always)]
        public int Players { get; set; }
    }

    /// <summary>Answer of <c>GET /api/status</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class StatusResponse
    {
        /// <summary>Account characters online on all game servers.</summary>
        [JsonProperty("online", Required = Required.Always)]
        public int Online { get; set; }

        /// <summary>The game servers that reported lately.</summary>
        [JsonProperty("servers", Required = Required.Always)]
        public List<ServerPopulation> Servers { get; set; } = new();

        /// <summary>Version of the account service.</summary>
        [JsonProperty("version", Required = Required.Always)]
        public string Version { get; set; }
    }

    /// <summary>Body of every failure answer of the account service.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class ErrorResponse
    {
        /// <summary>Machine-readable code, see <see cref="AccountErrorCodes"/>.</summary>
        [JsonProperty("error", Required = Required.Always)]
        public string Error { get; set; }

        /// <summary>English sentence for the player.</summary>
        [JsonProperty("message")]
        public string Message { get; set; }
    }
}
