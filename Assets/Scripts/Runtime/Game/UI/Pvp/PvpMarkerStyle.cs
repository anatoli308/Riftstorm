using Riftstorm.Game.Combat;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Pvp;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.UI.Pvp
{
    /// <summary>
    /// Skull textures and name colours of the PvP markers, shared by the name tag over a unit and
    /// the unit frames. Everything comes from <see cref="NameTagConfig"/> and is resolved once.
    /// </summary>
    internal static class PvpMarkerStyle
    {
        private static readonly Color s_DefaultAttackable = new(1f, 0.54f, 0.24f, 1f);
        private static readonly Color s_DefaultHardcore = new(0.94f, 0.23f, 0.23f, 1f);
        private static readonly Color s_DefaultGlow = new(1f, 0.13f, 0.13f, 1f);

        private static bool s_Resolved;
        private static Texture2D s_Skull;
        private static Texture2D s_HardcoreSkull;
        private static Color s_Attackable;
        private static Color s_Hardcore;
        private static Color s_Glow;
        private static UnitStats s_Viewer;

        /// <summary>Colour of glow and pulse of the hardcore skull.</summary>
        public static Color Glow
        {
            get
            {
                Resolve();
                return s_Glow;
            }
        }

        /// <summary>Skull of a mode; <c>null</c> for an unflagged player or when the art is missing.</summary>
        /// <param name="mode">Mode of the player.</param>
        public static Texture2D Skull(PvpMode mode)
        {
            if (mode == PvpMode.None)
            {
                return null;
            }
            Resolve();
            return mode == PvpMode.Hardcore && s_HardcoreSkull != null ? s_HardcoreSkull : s_Skull;
        }

        /// <summary>Colour of a name with the given tone.</summary>
        /// <param name="tone">Tone decided by <see cref="PvpHudText.NameTone(ICombatUnit, ICombatUnit, PvpMode)"/>.</param>
        /// <param name="fallback">Colour of the default tone.</param>
        public static Color NameColor(PvpNameTone tone, Color fallback)
        {
            Resolve();
            switch (tone)
            {
                case PvpNameTone.Attackable: return s_Attackable;
                case PvpNameTone.Hardcore: return s_Hardcore;
                default: return fallback;
            }
        }

        /// <summary>Tint of the hardcore skull at <paramref name="time"/>: swings between white and the glow colour.</summary>
        /// <param name="time">Unscaled time in seconds.</param>
        public static Color HardcoreTint(float time)
        {
            float period = Mathf.Max(0.1f, NameTagConfigLoader.Load().pvpSkullPulseSeconds);
            float wave = 0.5f + 0.5f * Mathf.Sin(time / period * 2f * Mathf.PI);
            return Color.Lerp(Color.white, Glow, wave);
        }

        /// <summary>Stats of the local player, the viewer of every name; <c>null</c> until he is spawned.</summary>
        public static UnitStats LocalViewer()
        {
            if (s_Viewer == null)
            {
                NetworkManager manager = NetworkManager.Singleton;
                NetworkObject player = manager != null && manager.IsClient ? manager.LocalClient?.PlayerObject : null;
                s_Viewer = player != null ? player.GetComponent<UnitStats>() : null;
            }
            return s_Viewer;
        }

        private static void Resolve()
        {
            if (s_Resolved)
            {
                return;
            }
            s_Resolved = true;
            NameTagConfig config = NameTagConfigLoader.Load();
            s_Skull = NameTagConfigLoader.LoadTextureOrNull(config.pvpSkullTexture);
            s_HardcoreSkull = NameTagConfigLoader.LoadTextureOrNull(config.pvpSkullHardcoreTexture);
            s_Attackable = Parse(config.pvpAttackableNameColor, s_DefaultAttackable);
            s_Hardcore = Parse(config.pvpHardcoreNameColor, s_DefaultHardcore);
            s_Glow = Parse(config.pvpHardcoreGlowColor, s_DefaultGlow);
        }

        private static Color Parse(string html, Color fallback)
        {
            return !string.IsNullOrEmpty(html) && ColorUtility.TryParseHtmlString(html, out Color color) ? color : fallback;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Resolved = false;
            s_Skull = null;
            s_HardcoreSkull = null;
            s_Viewer = null;
        }
    }
}
