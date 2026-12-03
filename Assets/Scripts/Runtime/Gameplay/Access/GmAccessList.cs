using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Gameplay.Access
{
    /// <summary>
    /// Access levels of the server's <c>gm.json</c>: a default level and levels per character
    /// name (letter case is ignored). A guest's level is only as trustworthy as its name: whoever
    /// connects with a listed name first gets its level. An account character also gets the level
    /// of its account (<see cref="LevelOf(string, GmLevel)"/>).
    /// </summary>
    public sealed class GmAccessList
    {
        private const string DefaultLevelKey = "default_level";
        private const string CharactersKey = "characters";

        private readonly Dictionary<string, GmLevel> m_Characters;

        /// <summary>List that gives nobody a level; also the result of a broken file.</summary>
        public static GmAccessList Closed { get; } = new(GmLevel.Player, new Dictionary<string, GmLevel>());

        /// <summary>Level of every character that is not listed.</summary>
        public GmLevel DefaultLevel { get; }

        /// <summary>Number of listed character names.</summary>
        public int CharacterCount => m_Characters.Count;

        private GmAccessList(GmLevel defaultLevel, Dictionary<string, GmLevel> characters)
        {
            DefaultLevel = defaultLevel;
            m_Characters = characters;
        }

        /// <summary>
        /// List of a server without <c>gm.json</c>: everybody is administrator in the editor and
        /// in development builds, nobody has a level in a release build.
        /// </summary>
        /// <param name="isDevelopmentEnvironment">True in the Unity editor and in development builds.</param>
        public static GmAccessList WithoutFile(bool isDevelopmentEnvironment)
        {
            return new GmAccessList(isDevelopmentEnvironment ? GmLevels.Highest : GmLevel.Player, new Dictionary<string, GmLevel>());
        }

        /// <summary>Level of the character <paramref name="characterName"/>; the default level when it is not listed.</summary>
        /// <param name="characterName">Character name; surrounding white space and letter case are ignored.</param>
        public GmLevel LevelOf(string characterName)
        {
            if (characterName != null && m_Characters.TryGetValue(characterName.Trim(), out GmLevel level))
            {
                return level;
            }
            return DefaultLevel;
        }

        /// <summary>
        /// Level of an account character: the higher of the list's level for its name and the
        /// level of its account at the account service.
        /// </summary>
        /// <param name="characterName">Character name, looked up as in <see cref="LevelOf(string)"/>.</param>
        /// <param name="accountLevel">Access level of the account; <see cref="GmLevel.Player"/> for a guest.</param>
        public GmLevel LevelOf(string characterName, GmLevel accountLevel)
        {
            GmLevel listed = LevelOf(characterName);
            return listed >= accountLevel ? listed : accountLevel;
        }

        /// <summary>
        /// Parses <c>gm.json</c>: <c>{ "default_level": 0, "characters": { "name": level } }</c>,
        /// levels 0..3, keys starting with <c>_</c> are comments. A missing <c>default_level</c>
        /// is 0. A broken document gives <see cref="Closed"/>; an invalid entry is skipped. Every
        /// problem is reported through <paramref name="warn"/>.
        /// </summary>
        /// <param name="json">Text of the file.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static GmAccessList FromJson(string json, Action<string> warn)
        {
            JObject root;
            try
            {
                root = JToken.Parse(json ?? string.Empty) as JObject;
            }
            catch (JsonException exception)
            {
                warn?.Invoke($"invalid JSON ({exception.Message}); nobody gets an access level");
                return Closed;
            }
            if (root == null)
            {
                warn?.Invoke("the document must be an object; nobody gets an access level");
                return Closed;
            }

            GmLevel defaultLevel = GmLevel.Player;
            JToken defaultToken = root[DefaultLevelKey];
            if (defaultToken != null && !TryLevel(defaultToken, out defaultLevel))
            {
                warn?.Invoke($"'{DefaultLevelKey}' must be a whole number 0..{(int)GmLevels.Highest}; 0 is used");
                defaultLevel = GmLevel.Player;
            }

            Dictionary<string, GmLevel> characters = new(StringComparer.OrdinalIgnoreCase);
            if (root[CharactersKey] is JObject entries)
            {
                foreach (JProperty entry in entries.Properties())
                {
                    string name = entry.Name.Trim();
                    if (name.StartsWith("_", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (name.Length == 0 || !TryLevel(entry.Value, out GmLevel level))
                    {
                        warn?.Invoke($"'{CharactersKey}': the entry '{entry.Name}' needs a name and a level 0..{(int)GmLevels.Highest} and is skipped");
                        continue;
                    }
                    characters[name] = level;
                }
            }
            else if (root[CharactersKey] != null)
            {
                warn?.Invoke($"'{CharactersKey}' must be an object of name: level and is ignored");
            }
            return new GmAccessList(defaultLevel, characters);
        }

        private static bool TryLevel(JToken token, out GmLevel level)
        {
            level = GmLevel.Player;
            if (token.Type != JTokenType.Integer || !GmLevels.IsDefined((long)token))
            {
                return false;
            }
            level = (GmLevel)(long)token;
            return true;
        }
    }
}
