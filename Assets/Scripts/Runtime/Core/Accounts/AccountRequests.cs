using System.Collections.Generic;
using Newtonsoft.Json;

namespace Riftstorm.Core.Accounts
{
    /// <summary>Body of <c>POST /api/register</c> and <c>POST /api/login</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class CredentialsRequest
    {
        /// <summary>Account name.</summary>
        [JsonProperty("username")]
        public string Username { get; set; }

        /// <summary>Password in clear text; only ever sent to the account service.</summary>
        [JsonProperty("password")]
        public string Password { get; set; }
    }

    /// <summary>Body of <c>POST /api/characters</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class CreateCharacterRequest
    {
        /// <summary>Character name.</summary>
        [JsonProperty("name")]
        public string Name { get; set; }

        /// <summary>Index of the gender in the appearance data.</summary>
        [JsonProperty("gender")]
        public int Gender { get; set; }

        /// <summary>Index of the head among the heads of the gender.</summary>
        [JsonProperty("head")]
        public int Head { get; set; }
    }

    /// <summary>Body of <c>POST /api/server/join</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class JoinRequest
    {
        /// <summary>Login token of the player.</summary>
        [JsonProperty("token")]
        public string Token { get; set; }

        /// <summary>Id of the character the player wants to play.</summary>
        [JsonProperty("character_id")]
        public long CharacterId { get; set; }

        /// <summary>Name of the game server.</summary>
        [JsonProperty("server_name")]
        public string ServerName { get; set; }
    }

    /// <summary>Body of <c>PUT /api/server/characters/{id}/state</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SaveStateRequest
    {
        /// <summary>The character snapshot as JSON text; written into the body as an object, not as a string.</summary>
        [JsonProperty("state")]
        [JsonConverter(typeof(RawJsonConverter))]
        public string StateJson { get; set; }

        /// <summary>Level of the character, for the character list.</summary>
        [JsonProperty("level")]
        public int Level { get; set; }

        /// <summary>Name of the map the character stands on; empty when unknown.</summary>
        [JsonProperty("map")]
        public string Map { get; set; }
    }

    /// <summary>Body of <c>POST /api/server/leave</c>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class LeaveRequest
    {
        /// <summary>Id of the character that left.</summary>
        [JsonProperty("character_id")]
        public long CharacterId { get; set; }

        /// <summary>Name of the game server.</summary>
        [JsonProperty("server_name")]
        public string ServerName { get; set; }
    }

    /// <summary>One online character of a <see cref="PresenceRequest"/>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class PresencePlayer
    {
        /// <summary>Id of the character.</summary>
        [JsonProperty("character_id")]
        public long CharacterId { get; set; }

        /// <summary>Name of the character.</summary>
        [JsonProperty("name")]
        public string Name { get; set; }

        /// <summary>Level of the character.</summary>
        [JsonProperty("level")]
        public int Level { get; set; }

        /// <summary>Name of the map the character stands on; empty when unknown.</summary>
        [JsonProperty("map")]
        public string Map { get; set; }
    }

    /// <summary>Body of <c>POST /api/server/presence</c>: every account character online at this server.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class PresenceRequest
    {
        /// <summary>Name of the game server.</summary>
        [JsonProperty("server_name")]
        public string ServerName { get; set; }

        /// <summary>The online characters; the account service replaces its list for this server by them.</summary>
        [JsonProperty("players")]
        public List<PresencePlayer> Players { get; set; } = new();
    }
}
