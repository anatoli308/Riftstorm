using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Wertet die Offset-Ausdruecke der Kit-Tabelle aus (<c>spranim_y</c>,
    /// <c>spranim_y_2</c>, <c>psystem_y</c>), z. B. <c>-height/2+16</c>.
    /// Das Ergebnis sind Bildschirm-Pixel mit Y nach unten (negativ = aufwaerts).
    /// </summary>
    /// <remarks>
    /// Grammatik: Zahlen, die Bezeichner <c>height</c> (Pixel-Hoehe der Einheit),
    /// <c>heightp</c> (Pixel-Hoehe der Animation) und <c>name</c> (Hoehe der
    /// Namenszeile), <c>+ - * /</c>, unaeres Vorzeichen und Klammern.
    /// </remarks>
    public static class SpellOffsetExpression
    {
        /// <summary>Hoehe der Namenszeile ueber einer Einheit in Pixeln (Bezeichner <c>name</c>).</summary>
        public const float NameLabelHeightPx = 16f;

        private const string k_UnitHeight = "height";
        private const string k_SpriteHeight = "heightp";
        private const string k_NameHeight = "name";

        private static readonly HashSet<string> s_WarnedExpressions = new();

        /// <summary>
        /// Wertet <paramref name="expression"/> aus. Fehlerhafte Ausdruecke ergeben 0
        /// und werden einmal pro Ausdruck gemeldet.
        /// </summary>
        /// <param name="expression">Ausdruck aus der Kit-Tabelle; leer ergibt 0.</param>
        /// <param name="unitHeightPx">Wert von <c>height</c>.</param>
        /// <param name="spriteHeightPx">Wert von <c>heightp</c>.</param>
        public static float Evaluate(string expression, float unitHeightPx, float spriteHeightPx)
        {
            if (TryEvaluate(expression, unitHeightPx, spriteHeightPx, out float pixels))
            {
                return pixels;
            }
            if (s_WarnedExpressions.Add(expression))
            {
                Debug.LogWarning($"[SpellOffsetExpression] Offset-Ausdruck '{expression}' ist nicht auswertbar; es gilt 0.");
            }
            return 0f;
        }

        /// <summary>
        /// Wertet <paramref name="expression"/> aus, ohne zu melden. Liefert
        /// <c>false</c> und 0 Pixel, wenn der Ausdruck nicht zur Grammatik passt.
        /// </summary>
        public static bool TryEvaluate(string expression, float unitHeightPx, float spriteHeightPx, out float pixels)
        {
            pixels = 0f;
            if (string.IsNullOrWhiteSpace(expression))
            {
                return true;
            }
            Parser parser = new(expression, unitHeightPx, spriteHeightPx);
            float value = parser.ParseSum();
            if (parser.Failed || !parser.AtEnd || float.IsNaN(value) || float.IsInfinity(value))
            {
                return false;
            }
            pixels = value;
            return true;
        }

        /// <summary>Rekursiver Abstieg ueber einen Ausdruck.</summary>
        private struct Parser
        {
            private readonly string m_Text;
            private readonly float m_UnitHeightPx;
            private readonly float m_SpriteHeightPx;
            private int m_Position;

            public bool Failed;

            public Parser(string text, float unitHeightPx, float spriteHeightPx)
            {
                m_Text = text;
                m_UnitHeightPx = unitHeightPx;
                m_SpriteHeightPx = spriteHeightPx;
                m_Position = 0;
                Failed = false;
            }

            public bool AtEnd
            {
                get
                {
                    SkipWhitespace();
                    return m_Position >= m_Text.Length;
                }
            }

            public float ParseSum()
            {
                float value = ParseProduct();
                while (!Failed)
                {
                    if (TryConsume('+')) { value += ParseProduct(); }
                    else if (TryConsume('-')) { value -= ParseProduct(); }
                    else { break; }
                }
                return value;
            }

            private float ParseProduct()
            {
                float value = ParseUnary();
                while (!Failed)
                {
                    if (TryConsume('*'))
                    {
                        value *= ParseUnary();
                    }
                    else if (TryConsume('/'))
                    {
                        float divisor = ParseUnary();
                        if (divisor == 0f) { Failed = true; }
                        else { value /= divisor; }
                    }
                    else
                    {
                        break;
                    }
                }
                return value;
            }

            private float ParseUnary()
            {
                if (TryConsume('-')) { return -ParseUnary(); }
                if (TryConsume('+')) { return ParseUnary(); }
                return ParsePrimary();
            }

            private float ParsePrimary()
            {
                if (TryConsume('('))
                {
                    float inner = ParseSum();
                    if (!TryConsume(')')) { Failed = true; }
                    return inner;
                }
                SkipWhitespace();
                if (m_Position < m_Text.Length && char.IsLetter(m_Text[m_Position]))
                {
                    return ParseIdentifier();
                }
                return ParseNumber();
            }

            private float ParseIdentifier()
            {
                int start = m_Position;
                while (m_Position < m_Text.Length && char.IsLetter(m_Text[m_Position]))
                {
                    m_Position++;
                }
                string identifier = m_Text.Substring(start, m_Position - start);
                if (string.Equals(identifier, k_UnitHeight, System.StringComparison.OrdinalIgnoreCase)) { return m_UnitHeightPx; }
                if (string.Equals(identifier, k_SpriteHeight, System.StringComparison.OrdinalIgnoreCase)) { return m_SpriteHeightPx; }
                if (string.Equals(identifier, k_NameHeight, System.StringComparison.OrdinalIgnoreCase)) { return NameLabelHeightPx; }
                Failed = true;
                return 0f;
            }

            private float ParseNumber()
            {
                int start = m_Position;
                while (m_Position < m_Text.Length && (char.IsDigit(m_Text[m_Position]) || m_Text[m_Position] == '.'))
                {
                    m_Position++;
                }
                if (m_Position == start
                    || !float.TryParse(
                        m_Text.Substring(start, m_Position - start),
                        NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out float number))
                {
                    Failed = true;
                    return 0f;
                }
                return number;
            }

            private bool TryConsume(char symbol)
            {
                SkipWhitespace();
                if (m_Position >= m_Text.Length || m_Text[m_Position] != symbol)
                {
                    return false;
                }
                m_Position++;
                return true;
            }

            private void SkipWhitespace()
            {
                while (m_Position < m_Text.Length && char.IsWhiteSpace(m_Text[m_Position]))
                {
                    m_Position++;
                }
            }
        }
    }
}
