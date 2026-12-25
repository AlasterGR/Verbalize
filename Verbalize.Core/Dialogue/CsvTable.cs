using System.Text;

namespace Verbalize.Core.Dialogue
{
    /// <summary> One row of a table file, with the line it starts on so problems can be pointed out. </summary>
    /// <param name="FileLine">The line of the file the row starts on, counting from 1.</param>
    /// <param name="Cells">The row's values, in column order.</param>
    public sealed record CsvRow(int FileLine, IReadOnlyList<string> Cells);

    /// <summary> A table read from a CSV file: named columns, and rows of values. </summary>
    public sealed class CsvTable
    {
        /// <summary> The characters that may separate the columns; spreadsheets in many European languages use semicolons. </summary>
        private static readonly char[] Separators = [',', ';', '\t'];
        /// <summary> Where each column sits in a row, by its name. </summary>
        private readonly Dictionary<string, int> columns = new(StringComparer.OrdinalIgnoreCase);

        /// <summary> How many columns the first row names. </summary>
        private readonly int columnCount;

        /// <summary> The rows under the column names. </summary>
        public IReadOnlyList<CsvRow> Rows { get; }

        /// <summary> Keeps the column names and the rows under them. </summary>
        /// <param name="header">The column names.</param>
        /// <param name="rows">The rows under the column names.</param>
        private CsvTable(IReadOnlyList<string> header, IReadOnlyList<CsvRow> rows)
        {
            //  Remember where each named column is, keeping the first one when a name repeats.
            for (int index = 0; index < header.Count; index++)
            {
                columns.TryAdd(header[index].Trim(), index);
            }
            columnCount = header.Count;
            Rows = rows;
        }

        /// <summary> Reads a table from the text of a CSV file, whose first row must hold the column names. </summary>
        /// <param name="content">The file's text.</param>
        /// <returns>The table, which has no columns and no rows if the text is empty.</returns>
        public static CsvTable Parse(string content)
        {
            //  Skip the invisible mark some programs put at the start of a file.
            string text = content.TrimStart('\uFEFF');

            //  Split the text into rows, and use the first one as the column names.
            List<CsvRow> rows = ReadRows(text, FindSeparator(text));
            return rows.Count == 0 ? new CsvTable([], []) : new CsvTable(rows[0].Cells, rows.Skip(1).ToList());
        }

        /// <summary> Tells whether the table has a column. </summary>
        /// <param name="column">The column's name; capitals do not matter.</param>
        /// <returns>True if the table has it.</returns>
        public bool HasColumn(string column)
        {
            //  Look the name up among the columns.
            return columns.ContainsKey(column);
        }

        /// <summary> Tells whether a row has more values than there are columns, which happens when a text with a comma is not in quotes. </summary>
        /// <param name="row">The row to check.</param>
        /// <returns>True if it has too many.</returns>
        public bool HasExtraValues(CsvRow row)
        {
            //  Count the values against the columns.
            return row.Cells.Count > columnCount;
        }

        /// <summary> Reads one value from a row. </summary>
        /// <param name="row">The row to read from.</param>
        /// <param name="column">The column's name; capitals do not matter.</param>
        /// <returns>The value, or an empty text if the column is missing or the row is too short.</returns>
        public string GetValue(CsvRow row, string column)
        {
            //  Return the value only if the row reaches that column.
            return columns.TryGetValue(column, out int index) && index < row.Cells.Count ? row.Cells[index] : string.Empty;
        }

        /// <summary> Finds which character separates the columns by looking at the column names. </summary>
        /// <param name="text">The file's text.</param>
        /// <returns>The separator that appears most in the first line, or a comma if there is none.</returns>
        private static char FindSeparator(string text)
        {
            //  Count each separator in the first line and take the most common one, preferring the comma.
            int end = text.IndexOfAny(['\r', '\n']);
            string firstLine = end < 0 ? text : text[..end];
            return Separators.MaxBy(separator => firstLine.Count(character => character == separator));
        }

        /// <summary> Splits the text into rows of values, following the usual CSV rules for quotes. </summary>
        /// <param name="text">The file's text.</param>
        /// <param name="separator">The character between two values.</param>
        /// <returns>The rows, without the blank ones.</returns>
        private static List<CsvRow> ReadRows(string text, char separator)
        {
            List<CsvRow> rows = new();
            List<string> cells = new();
            StringBuilder cell = new();
            bool insideQuotes = false;
            int fileLine = 1, rowStart = 1;

            //  Closes the current row, keeping it only if it holds something.
            void EndRow()
            {
                cells.Add(cell.ToString());
                cell.Clear();
                if (cells.Any(value => value.Length > 0)) { rows.Add(new CsvRow(rowStart, cells)); }
                cells = new List<string>();
            }

            //  Go through the text one character at a time.
            for (int index = 0; index < text.Length; index++)
            {
                char character = text[index];
                if (character == '\n') { fileLine++; }

                //  Inside quotes, keep everything until the closing quote; two quotes in a row stand for one.
                if (insideQuotes)
                {
                    if (character != '"') { cell.Append(character); }
                    else if (index + 1 < text.Length && text[index + 1] == '"') { cell.Append('"'); index++; }
                    else { insideQuotes = false; }
                }
                //  A quote at the start of a value opens a quoted value.
                else if (character == '"' && cell.Length == 0) { insideQuotes = true; }
                //  A separator ends the value.
                else if (character == separator) { cells.Add(cell.ToString()); cell.Clear(); }
                //  A line break ends the row.
                else if (character is '\r' or '\n')
                {
                    if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n') { index++; fileLine++; }
                    EndRow();
                    rowStart = fileLine;
                }
                else { cell.Append(character); }
            }

            //  Close the last row, which may not end with a line break.
            EndRow();
            return rows;
        }
    }
}
