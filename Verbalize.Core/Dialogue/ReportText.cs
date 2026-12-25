using System.Text;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Writes how a run went, in plain words. </summary>
    public static class ReportText
    {
        /// <summary> Builds the summary shown at the end of a run. </summary>
        /// <param name="report">How the run went.</param>
        /// <param name="skippedRows">The rows of the script that could not be used.</param>
        /// <param name="providerExplanation">Which provider was used and how to switch.</param>
        /// <returns>The summary, one sentence on each line.</returns>
        public static string Build(GenerationReport report, IReadOnlyList<string> skippedRows, string providerExplanation)
        {
            StringBuilder text = new();

            //  In a dry run, list each line that would be made with its voice.
            if (report.DryRun)
            {
                foreach (LineJob job in report.Made)
                {
                    text.AppendLine($"{job.Files[0].Path}  {job.Voice.VoiceName}  \"{job.Line.Text}\"");
                }
            }

            //  Count what was made, or would be, and its characters, which is what Azure charges for.
            int characters = report.Made.Sum(job => job.Line.Text.Length);
            text.AppendLine(report.DryRun
                ? $"Would make {Count(report.Made.Count, "line")}, about {Count(characters, "character")}. This was only a look, so nothing was made."
                : report.Made.Count == 0 ? "Made nothing new." : $"Made {Count(report.Made.Count, "line")}, about {Count(characters, "character")}.");
            if (report.Unchanged > 0) { text.AppendLine($"{Count(report.Unchanged, "line")} already up to date."); }

            //  Name the files that belong to someone else.
            if (report.Kept.Count > 0)
            {
                text.AppendLine($"Kept {Count(report.Kept.Count, "line")} whose files were replaced or not made by this tool. Use --force to overwrite them:");
                AppendList(text, report.Kept);
            }

            //  Point out what the user may not expect: a guessed language, and words that are missing from the speech.
            if (report.AssumedLocale != null) { text.AppendLine($"The script gives no language for some lines, so {report.AssumedLocale} was used. Use --locale to change it."); }
            List<string> gaps = report.Made.Where(job => job.Line.HasGap).Select(job => job.Line.Id).ToList();
            if (gaps.Count > 0)
            {
                text.AppendLine($"The game fills in part of {Count(gaps.Count, "line")}, and that part is not spoken:");
                AppendList(text, gaps);
            }

            //  List what went wrong, and how much was not reached.
            if (skippedRows.Count > 0)
            {
                text.AppendLine($"Left out {Count(skippedRows.Count, "row")} of the script:");
                AppendList(text, skippedRows);
            }
            if (report.Failures.Count > 0)
            {
                text.AppendLine($"Could not make {Count(report.Failures.Count, "line")}:");
                AppendList(text, report.Failures);
            }
            if (report.NotTried > 0) { text.AppendLine($"Stopped before {Count(report.NotTried, "more line")}. Run the same command again to go on."); }

            //  End with the provider and how to switch.
            text.Append(providerExplanation);
            return text.ToString();
        }

        /// <summary> Writes a number with its word, in the singular or plural. </summary>
        /// <param name="number">The number.</param>
        /// <param name="word">The word in the singular.</param>
        /// <returns>For example "1 line" or "2 lines".</returns>
        private static string Count(int number, string word)
        {
            //  Add an "s" unless there is exactly one.
            return $"{number} {word}{(number == 1 ? string.Empty : "s")}";
        }

        /// <summary> Adds a list, one item on each line. </summary>
        /// <param name="text">The text to add to.</param>
        /// <param name="items">The items.</param>
        private static void AppendList(StringBuilder text, IEnumerable<string> items)
        {
            //  Indent each item under its sentence.
            foreach (string item in items) { text.AppendLine("  - " + item); }
        }
    }
}
