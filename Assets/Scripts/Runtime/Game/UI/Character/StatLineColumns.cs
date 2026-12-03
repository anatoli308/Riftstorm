using System.Text;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// Splits stat text into a name column and a value column: every line is "name", the
    /// separator and "value"; a line without the separator (a caption, an empty line) keeps its
    /// text in the name column and an empty line in the value column, so both columns have the
    /// same number of lines. Pure.
    /// </summary>
    public static class StatLineColumns
    {
        /// <summary>Character between the name and the value of a stat line.</summary>
        public const char Separator = '\t';

        private const char LineBreak = '\n';

        /// <summary>Splits <paramref name="text"/> into its two columns.</summary>
        /// <param name="text">Lines separated by line breaks; may be <c>null</c>.</param>
        /// <param name="names">Receives the name column; cleared first.</param>
        /// <param name="values">Receives the value column; cleared first.</param>
        public static void Split(string text, StringBuilder names, StringBuilder values)
        {
            names.Clear();
            values.Clear();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            int lineStart = 0;
            while (lineStart <= text.Length)
            {
                int lineEnd = text.IndexOf(LineBreak, lineStart);
                bool lastLine = lineEnd < 0;
                if (lastLine)
                {
                    lineEnd = text.Length;
                }
                int separator = text.IndexOf(Separator, lineStart, lineEnd - lineStart);
                if (separator < 0)
                {
                    names.Append(text, lineStart, lineEnd - lineStart);
                }
                else
                {
                    names.Append(text, lineStart, separator - lineStart);
                    values.Append(text, separator + 1, lineEnd - separator - 1);
                }
                if (lastLine)
                {
                    break;
                }
                names.Append(LineBreak);
                values.Append(LineBreak);
                lineStart = lineEnd + 1;
            }
        }
    }
}
