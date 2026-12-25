namespace Verbalize.Core.Dialogue
{
    /// <summary> Reads dialogue lines from one kind of script file. </summary>
    public interface IScriptReader
    {
        /// <summary> Tells whether this reader understands a table, judging by its columns. </summary>
        /// <param name="table">The table to check.</param>
        /// <returns>True if it does.</returns>
        bool CanRead(CsvTable table);

        /// <summary> Reads one row as a dialogue line. </summary>
        /// <param name="table">The table the row belongs to.</param>
        /// <param name="row">The row to read.</param>
        /// <returns>The line, which may still have an empty name or text.</returns>
        DialogueLine ReadRow(CsvTable table, CsvRow row);
    }

    /// <summary> Reads the strings file that Yarn Spinner's "Export Strings as CSV" makes. </summary>
    /// <remarks>
    /// The columns are language, id, text, file, node, lineNumber, lock and comment, as written by Yarn Spinner for Unity in
    /// https://github.com/YarnSpinnerTool/YarnSpinner-Unity/blob/main/Runtime/YarnProject/StringTableEntry.cs
    /// </remarks>
    public sealed class YarnStringsReader : IScriptReader
    {
        /// <summary> Recognises a Yarn file by the columns that only Yarn writes. </summary>
        /// <param name="table">The table to check.</param>
        /// <returns>True if it has them.</returns>
        public bool CanRead(CsvTable table)
        {
            //  Look for the language, id and text, plus the place in the Yarn script.
            return table.HasColumn("language") && table.HasColumn("id") && table.HasColumn("text") && table.HasColumn("node");
        }

        /// <summary> Reads a line whose character, if any, is written at the start of its text. </summary>
        /// <param name="table">The table the row belongs to.</param>
        /// <param name="row">The row to read.</param>
        /// <returns>The line.</returns>
        public DialogueLine ReadRow(CsvTable table, CsvRow row)
        {
            //  Split the text into the character and the words.
            SpokenText spoken = YarnLineText.Parse(table.GetValue(row, "text"));
            return new DialogueLine(ScriptReaders.CleanId(table.GetValue(row, "id")), spoken.Text, spoken.Character,
                ScriptReaders.BlankToNull(table.GetValue(row, "language")), spoken.HasGap);
        }
    }

    /// <summary> Reads a simple table with "id" and "text" columns, and optionally "character" and "locale". </summary>
    public sealed class PlainCsvReader : IScriptReader
    {
        /// <summary> Recognises any table that has a name and a text for each line. </summary>
        /// <param name="table">The table to check.</param>
        /// <returns>True if it has both columns.</returns>
        public bool CanRead(CsvTable table)
        {
            //  Look for the two columns that are always needed.
            return table.HasColumn("id") && table.HasColumn("text");
        }

        /// <summary> Reads a line whose character comes from its own column, or from the start of the text if there is no such column. </summary>
        /// <param name="table">The table the row belongs to.</param>
        /// <param name="row">The row to read.</param>
        /// <returns>The line.</returns>
        public DialogueLine ReadRow(CsvTable table, CsvRow row)
        {
            //  Leave a name and colon in the text alone when the table has a column for the character.
            bool hasCharacterColumn = table.HasColumn("character");
            SpokenText spoken = YarnLineText.Parse(table.GetValue(row, "text"), readCharacter: !hasCharacterColumn);
            string? character = hasCharacterColumn ? ScriptReaders.BlankToNull(table.GetValue(row, "character")) : spoken.Character;

            //  Accept "language" as another name for the "locale" column.
            string? locale = ScriptReaders.BlankToNull(table.GetValue(row, "locale")) ?? ScriptReaders.BlankToNull(table.GetValue(row, "language"));
            return new DialogueLine(ScriptReaders.CleanId(table.GetValue(row, "id")), spoken.Text, character, locale, spoken.HasGap);
        }
    }

    /// <summary> Reads a script file with whichever reader understands it. </summary>
    public static class ScriptReaders
    {
        /// <summary> The known readers, with the most particular one first. </summary>
        private static readonly IScriptReader[] Readers = [new YarnStringsReader(), new PlainCsvReader()];

        /// <summary> Reads the dialogue lines from the text of a script file. </summary>
        /// <param name="content">The file's text.</param>
        /// <returns>The usable lines, and what was wrong with the others.</returns>
        /// <exception cref="FormatException">The file has none of the known layouts.</exception>
        public static ScriptReadResult Read(string content)
        {
            //  Pick the first reader that knows the file's columns, and explain what is needed if none does.
            CsvTable table = CsvTable.Parse(content);
            IScriptReader reader = Readers.FirstOrDefault(candidate => candidate.CanRead(table))
                ?? throw new FormatException("The file needs a first row with at least the columns \"id\" and \"text\". "
                    + "From Yarn Spinner, use the strings file, not the one whose name ends in \"-metadata\".");

            List<DialogueLine> lines = new();
            List<string> problems = new();
            foreach (CsvRow row in table.Rows)
            {
                //  Leave out a line without a name, since its sound file could not be named.
                DialogueLine line = reader.ReadRow(table, row);
                if (line.Id.Length == 0)
                {
                    problems.Add($"Row at line {row.FileLine}: it has no id, so it was left out.");
                }
                //  Leave out a row whose text was cut at a comma, instead of speaking half of it.
                else if (table.HasExtraValues(row))
                {
                    problems.Add($"{line.Id}: its row has more values than there are columns, so it was left out. Put a text with commas in quotes.");
                }
                //  Leave out a line without words, since there is nothing to speak.
                else if (!line.Text.Any(char.IsLetterOrDigit))
                {
                    problems.Add($"{line.Id}: it has no words to speak, so it was left out.");
                }
                else { lines.Add(line); }
            }
            return new ScriptReadResult(lines, problems);
        }

        /// <summary> Removes the "line:" that Yarn puts in front of every line's name, as Yarn itself does when it looks for a line's sound file. </summary>
        /// <param name="id">The name from the script.</param>
        /// <returns>The name without it.</returns>
        internal static string CleanId(string id)
        {
            //  Drop the prefix and any spaces around the name.
            string trimmed = id.Trim();
            return trimmed.StartsWith("line:", StringComparison.OrdinalIgnoreCase) ? trimmed["line:".Length..].Trim() : trimmed;
        }

        /// <summary> Treats a blank value as no value. </summary>
        /// <param name="value">The value from the script.</param>
        /// <returns>The value without spaces around it, or null if it is blank.</returns>
        internal static string? BlankToNull(string value)
        {
            //  Return nothing for a blank value.
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
