using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Datengetriebene Waffen-Definition. Quelle: <c>StreamingAssets/combat/weapons.json</c>.
    /// Modder können neue Einträge ergänzen, ohne den Code anzufassen.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class WeaponDefinition
    {
        /// <summary>
        /// Eindeutiger String-Key (z. B. <c>"sword"</c>, <c>"long_bow"</c>). Muss
        /// auf den FLARE-Atlas-Namen unter <c>StreamingAssets/player_*/</c> matchen,
        /// damit das Visual-System dieselbe Datei laden kann.
        /// </summary>
        [JsonProperty("id")] public string Id;

        /// <summary>Kategorie. Bestimmt die Pose (Swing vs. Shoot) und den Waffen-Skill.</summary>
        [JsonProperty("type")]
        [JsonConverter(typeof(StringEnumConverter))]
        public WeaponType Type;

        /// <summary>
        /// Beidhaendigkeit. Default <see cref="Handedness.OneHanded"/>. Server
        /// verdraengt beim Equip einer <see cref="Handedness.TwoHanded"/>-Waffe
        /// automatisch den Offhand-Slot und lehnt nachtraegliche Offhand-
        /// Equip-Versuche ab. Bows sind in der Regel TwoHanded.
        /// </summary>
        [JsonProperty("handedness")]
        [JsonConverter(typeof(StringEnumConverter))]
        public Handedness Handedness = Handedness.OneHanded;

        /// <summary>
        /// Intervall zwischen zwei Auto-Attacks in Sekunden, vor Stats und Auren
        /// (<see cref="SwingTimerRules"/>).
        /// </summary>
        [JsonProperty("attack_cooldown")] public float AttackCooldown = 1f;

        /// <summary>Basis-Schaden pro Treffer (server-seitig).</summary>
        [JsonProperty("base_damage")] public int BaseDamage = 10;

        /// <summary>True, wenn die Attacke ein Fernkampfschuss ist (Bow / Crossbow / Gun).</summary>
        [JsonIgnore]
        public bool IsRanged => Type is WeaponType.Bow or WeaponType.Crossbow or WeaponType.Gun;

        /// <summary>True, wenn die Waffe beidhaendig gefuehrt wird und damit den Offhand-Slot blockiert.</summary>
        [JsonIgnore]
        public bool IsTwoHanded => Handedness == Handedness.TwoHanded;
    }
}
