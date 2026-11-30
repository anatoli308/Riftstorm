using System;
using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Management.FontManagement
{
    /// <summary>
    /// Pure Service, der die UI-Fonts per Name nachschlagbar macht. Wird vom
    /// <c>ApplicationEntryPoint</c> mit dessen serialisierten Font-Assets gebaut,
    /// im <c>ServiceLocator</c> registriert und ueber <see cref="UIFonts"/>
    /// konsumiert.
    /// </summary>
    /// <remarks>
    /// Bewusst schlank gehalten (kein Registry/Loader/Data-Unterbau wie beim
    /// TextureManager): Es gibt nur eine Handvoll Fonts, sie bleiben alle
    /// gleichzeitig im Speicher. Keys sind Asset-Namen (= Dateiname ohne Extension,
    /// z. B. <c>"Friz Quadrata Bold"</c>) — exakt die Werte aus
    /// <c>StreamingAssets/interface/ui_fonts.json</c> (siehe <see cref="UIFontConfig"/>).
    /// <para>
    /// Unity besitzt keine Runtime-API, um aus rohen <c>.ttf</c>-Bytes ein
    /// <see cref="Font"/> zu bauen, daher kommen die Fonts als serialisierte
    /// Asset-Referenzen in den Build.
    /// </para>
    /// </remarks>
    public sealed class FontManager
    {
        private readonly Dictionary<string, Font> m_FontsByName = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Anzahl geladener Fonts. Diagnose-/Logging-Hilfe.</summary>
        public int Count => m_FontsByName.Count;

        /// <summary>Konstruktor — indexiert die uebergebenen Font-Assets nach ihrem Namen.</summary>
        public FontManager(IReadOnlyList<Font> fonts)
        {
            if (fonts != null)
            {
                foreach (Font font in fonts)
                {
                    if (font != null)
                    {
                        m_FontsByName[font.name] = font;
                    }
                }
            }
            Debug.Log($"[FontManager] Initialized. Loaded {m_FontsByName.Count} fonts.");
        }

        /// <summary>
        /// Liefert das Font-Asset zu <paramref name="fontName"/> oder <c>null</c>,
        /// wenn nicht geladen. Aufrufer (<see cref="UIFonts"/>) faellt dann auf den
        /// Unity-Default-Font zurueck.
        /// </summary>
        public Font GetFont(string fontName)
        {
            if (string.IsNullOrEmpty(fontName))
            {
                return null;
            }
            return m_FontsByName.TryGetValue(fontName, out Font font) ? font : null;
        }

        /// <summary>
        /// Leert den Font-Index. Wird vom <c>ServiceLocator.ClearAll()</c> per
        /// Reflection aufgerufen. Die Font-Assets selbst werden NICHT zerstoert —
        /// sie sind geteilte Projekt-Assets.
        /// </summary>
        public void ClearCache() => m_FontsByName.Clear();
    }
}