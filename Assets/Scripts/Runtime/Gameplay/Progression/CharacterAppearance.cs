using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Riftstorm.Core.Characters;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>A head a character of one gender may wear.</summary>
    public sealed class HeadOption
    {
        /// <summary>Atlas of the head layer in the gender's atlas folder.</summary>
        public string Atlas { get; }

        /// <summary>Label in the character creation.</summary>
        public string Name { get; }

        /// <summary>Creates a head option.</summary>
        public HeadOption(string atlas, string name)
        {
            Atlas = atlas;
            Name = string.IsNullOrEmpty(name) ? atlas : name;
        }
    }

    /// <summary>A gender from <c>progression/appearance.json</c>: where its sprites live and which heads it has.</summary>
    public sealed class GenderOption
    {
        /// <summary>Label in the character creation.</summary>
        public string Name { get; }

        /// <summary>Folder below <c>StreamingAssets</c> with the atlas JSON files.</summary>
        public string AtlasFolder { get; }

        /// <summary>Folder with the textures, relative to the parent of <c>Art</c> (e.g. <c>Art/player_male</c>).</summary>
        public string TextureFolder { get; }

        /// <summary>Heads of the gender; at least one.</summary>
        public IReadOnlyList<HeadOption> Heads { get; }

        /// <summary>Creates a gender option.</summary>
        public GenderOption(string name, string atlasFolder, string textureFolder, IReadOnlyList<HeadOption> heads)
        {
            Name = name;
            AtlasFolder = atlasFolder;
            TextureFolder = textureFolder;
            Heads = heads;
        }

        /// <summary>Head with <paramref name="index"/>; the first head when the index is out of range.</summary>
        public HeadOption HeadOrFirst(int index) => Heads[index >= 0 && index < Heads.Count ? index : 0];
    }

    /// <summary>
    /// Bodies a player character can have (<c>StreamingAssets/progression/appearance.json</c>).
    /// A gender is its index in the list. Without a usable file <see cref="Default"/> applies.
    /// </summary>
    public sealed class CharacterAppearance
    {
        private static CharacterAppearance s_Current;

        private readonly GenderOption[] m_Genders;

        /// <summary>The shipped bodies: male (short hair, bald) and female (long hair).</summary>
        public static CharacterAppearance Default { get; } = new(new[]
        {
            new GenderOption("Male", "player_male", "Art/player_male",
                new[] { new HeadOption("head_short", "Short hair"), new HeadOption("head_bald", "Bald") }),
            new GenderOption("Female", "player_female", "Art/player_female",
                new[] { new HeadOption("head_long", "Long hair") }),
        });

        /// <summary>Appearance data in use; the loader assigns the file at startup, <c>null</c> selects <see cref="Default"/>.</summary>
        public static CharacterAppearance Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>All genders; never empty.</summary>
        public IReadOnlyList<GenderOption> Genders => m_Genders;

        private CharacterAppearance(GenderOption[] genders)
        {
            m_Genders = genders;
        }

        /// <summary>Gender with <paramref name="index"/>; the first gender when the index is out of range.</summary>
        public GenderOption GenderOrFirst(int index) => m_Genders[index >= 0 && index < m_Genders.Length ? index : 0];

        /// <summary>Lists a <see cref="CharacterChoice"/> is validated against: these genders and the classes of <paramref name="tables"/>.</summary>
        /// <param name="tables">Source of the class ids.</param>
        public CharacterOptions ToOptions(ProgressionTables tables)
        {
            int[] classIds = new int[tables.Classes.Count];
            for (int index = 0; index < classIds.Length; index++)
            {
                classIds[index] = tables.Classes[index].Id;
            }
            int[] headCounts = new int[m_Genders.Length];
            for (int index = 0; index < headCounts.Length; index++)
            {
                headCounts[index] = m_Genders[index].Heads.Count;
            }
            return new CharacterOptions(classIds, headCounts);
        }

        /// <summary>
        /// Parses the document. A broken document or a gender without atlas folder or head makes
        /// the whole result <see cref="Default"/>, because a gender is addressed by its position.
        /// </summary>
        /// <param name="json">Text of <c>progression/appearance.json</c>; may be <c>null</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static CharacterAppearance FromJson(string json, Action<string> warn)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return Default;
            }
            try
            {
                if (JToken.Parse(json) is JObject root && root["genders"] is JArray rows && rows.Count > 0)
                {
                    return ParseGenders(rows, warn) ?? Default;
                }
                warn?.Invoke("appearance: the document must be an object with a non-empty 'genders' list");
            }
            catch (JsonException exception)
            {
                warn?.Invoke($"appearance: invalid JSON ({exception.Message})");
            }
            return Default;
        }

        private static CharacterAppearance ParseGenders(JArray rows, Action<string> warn)
        {
            GenderOption[] genders = new GenderOption[rows.Count];
            for (int index = 0; index < genders.Length; index++)
            {
                genders[index] = rows[index] is JObject row ? ParseGender(row) : null;
                if (genders[index] == null)
                {
                    warn?.Invoke($"appearance: gender {index + 1} needs name, atlas_folder and at least one head with an atlas; the built-in bodies are used");
                    return null;
                }
            }
            return new CharacterAppearance(genders);
        }

        private static GenderOption ParseGender(JObject row)
        {
            string name = Text(row, "name");
            string atlasFolder = Text(row, "atlas_folder");
            if (name == null || atlasFolder == null || row["heads"] is not JArray headRows)
            {
                return null;
            }
            List<HeadOption> heads = new(headRows.Count);
            foreach (JToken headRow in headRows)
            {
                string atlas = headRow is JObject head ? Text(head, "atlas") : null;
                if (atlas == null)
                {
                    return null;
                }
                heads.Add(new HeadOption(atlas, Text((JObject)headRow, "name")));
            }
            return heads.Count == 0 ? null : new GenderOption(name, atlasFolder, Text(row, "texture_folder") ?? string.Empty, heads);
        }

        private static string Text(JObject row, string key)
        {
            JToken token = row[key];
            string text = token != null && token.Type == JTokenType.String ? ((string)token).Trim() : null;
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }
}
