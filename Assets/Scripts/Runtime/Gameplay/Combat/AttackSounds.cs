using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Sound files of melee auto-attacks: the swing of each weapon type and the impact of a hit.
    /// Immutable; the defaults in code are the lists <c>StreamingAssets/combat/_attack_sounds.json</c> ships.
    /// </summary>
    public sealed class AttackSounds
    {
        private const string SwingGroup = "swing";
        private const string ImpactKey = "impact";
        private const string DefaultKey = "default";

        private static readonly string[] s_None = Array.Empty<string>();
        private static AttackSounds s_Current;

        private readonly Dictionary<WeaponType, string[]> m_Swing;
        private readonly string[] m_DefaultSwing;
        private readonly string[] m_Impact;

        /// <summary>Sounds with the defaults in code; used when no file was loaded.</summary>
        public static AttackSounds Default { get; } = new(
            new Dictionary<WeaponType, string[]>
            {
                { WeaponType.Sword, new[] { "attack_sword_normal_m.ogg", "attack_sword_normal_m2.ogg", "attack_sword_normal_h.ogg" } },
                { WeaponType.Axe, new[] { "attack_sword_normal_h.ogg", "attack_sword_normal_m2.ogg" } },
                { WeaponType.Mace, new[] { "attack_sword_normal_h.ogg" } },
                { WeaponType.Polearm, new[] { "attack_sword_normal_h.ogg", "attack_sword_normal_m.ogg" } },
                { WeaponType.Dagger, new[] { "attack_sword_normal_s.ogg" } },
                { WeaponType.Staff, new[] { "attack_book_normal_m.ogg" } },
                { WeaponType.Wand, new[] { "attack_book_normal_m.ogg" } },
            },
            new[] { "attack_sword_normal_s.ogg" },
            new[]
            {
                "attack_hit_var01.wav", "attack_hit_var02.wav", "attack_hit_var03.wav", "attack_hit_var04.wav",
                "attack_hit_var05.wav",
            });

        /// <summary>
        /// Sounds the attack presentation reads. The loader assigns the file once at startup;
        /// <c>null</c> selects the defaults.
        /// </summary>
        public static AttackSounds Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        private AttackSounds(Dictionary<WeaponType, string[]> swing, string[] defaultSwing, string[] impact)
        {
            m_Swing = swing;
            m_DefaultSwing = defaultSwing;
            m_Impact = impact;
        }

        /// <summary>Every sound file the lists name, for data checks.</summary>
        public IEnumerable<string> AllFiles
        {
            get
            {
                foreach (string[] list in m_Swing.Values)
                {
                    foreach (string file in list) { yield return file; }
                }
                foreach (string file in m_DefaultSwing) { yield return file; }
                foreach (string file in m_Impact) { yield return file; }
            }
        }

        /// <summary>Swing sounds of <paramref name="type"/>; the default list for a type without its own.</summary>
        /// <param name="type">Weapon type of the attacker.</param>
        public IReadOnlyList<string> SwingsOf(WeaponType type)
        {
            return m_Swing.TryGetValue(type, out string[] list) && list.Length > 0 ? list : m_DefaultSwing;
        }

        /// <summary>Impact sounds of a melee hit.</summary>
        public IReadOnlyList<string> Impacts => m_Impact;

        /// <summary>One swing sound of <paramref name="type"/>, or <c>null</c> when there is none.</summary>
        /// <param name="type">Weapon type of the attacker.</param>
        /// <param name="roll">Any non-negative number; picks the entry.</param>
        public string Swing(WeaponType type, int roll) => Pick(SwingsOf(type), roll);

        /// <summary>One impact sound, or <c>null</c> when there is none.</summary>
        /// <param name="roll">Any non-negative number; picks the entry.</param>
        public string Impact(int roll) => Pick(m_Impact, roll);

        /// <summary>
        /// Reads the lists from <paramref name="json"/>. A broken document gives the defaults; an
        /// unknown weapon type or a value that is not a list of names is reported through
        /// <paramref name="warn"/> and skipped.
        /// </summary>
        /// <param name="json">Text of <c>combat/_attack_sounds.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static AttackSounds FromJson(string json, Action<string> warn)
        {
            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException exception)
            {
                warn?.Invoke("not valid JSON (" + exception.Message + "); the defaults stay active.");
                return Default;
            }

            Dictionary<WeaponType, string[]> swing = new();
            string[] defaultSwing = s_None;
            if (root[SwingGroup] is JObject swingGroup)
            {
                foreach (JProperty property in swingGroup.Properties())
                {
                    string[] files = ReadNames(property.Value, SwingGroup + "." + property.Name, warn);
                    if (property.Name == DefaultKey)
                    {
                        defaultSwing = files;
                    }
                    else if (Enum.TryParse(property.Name, out WeaponType type) && Enum.IsDefined(typeof(WeaponType), type))
                    {
                        swing[type] = files;
                    }
                    else if (!property.Name.StartsWith("_", StringComparison.Ordinal))
                    {
                        warn?.Invoke("unknown weapon type '" + property.Name + "' in " + SwingGroup + ".");
                    }
                }
            }
            return new AttackSounds(swing, defaultSwing, ReadNames(root[ImpactKey], ImpactKey, warn));
        }

        private static string[] ReadNames(JToken token, string key, Action<string> warn)
        {
            if (token is not JArray array)
            {
                if (token != null)
                {
                    warn?.Invoke(key + " is not a list of file names.");
                }
                return s_None;
            }
            List<string> names = new(array.Count);
            foreach (JToken item in array)
            {
                string name = item.Type == JTokenType.String ? item.Value<string>() : null;
                if (!string.IsNullOrEmpty(name))
                {
                    names.Add(name);
                }
            }
            return names.ToArray();
        }

        private static string Pick(IReadOnlyList<string> files, int roll)
        {
            return files.Count == 0 ? null : files[Math.Abs(roll % files.Count)];
        }
    }
}
