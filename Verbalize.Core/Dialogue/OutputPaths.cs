using System.Text.RegularExpressions;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Works out the file names of a line from a pattern such as "{locale}/{id}.wav". </summary>
    public static partial class OutputPaths
    {
        /// <summary> The characters that at least one system refuses in a file name. </summary>
        private const string Refused = "<>:\"/\\|?*";

        /// <summary> Fills in a pattern for one line. </summary>
        /// <param name="pattern">The pattern, with {id}, {locale} and {character} where those parts go.</param>
        /// <param name="line">The line.</param>
        /// <param name="locale">The line's language.</param>
        /// <returns>The path inside the output folder, with forward slashes.</returns>
        public static string Fill(string pattern, DialogueLine line, string locale)
        {
            //  Put each part in its place, made safe for a file name, in one go so a part cannot bring in another placeholder.
            return Placeholder().Replace(pattern.Replace('\\', '/'), match => match.Value switch
            {
                "{id}" => MakeSafe(line.Id),
                "{locale}" => MakeSafe(locale),
                _ => MakeSafe(line.Character ?? "narrator"),
            });
        }

        /// <summary> Checks that a pattern gives each line its own file, inside the output folder. </summary>
        /// <param name="pattern">The pattern.</param>
        /// <returns>What is wrong with it, or null if it is fine.</returns>
        public static string? FindProblem(string? pattern)
        {
            //  Each line needs its own file.
            if (pattern == null || !pattern.Contains("{id}")) { return $"The path \"{pattern}\" needs {{id}} in it, so each line gets its own file."; }

            //  Only the known placeholders can be filled in.
            string rest = Placeholder().Replace(pattern, "x");
            if (rest.IndexOfAny(['{', '}']) >= 0) { return $"The path \"{pattern}\" may only use {{id}}, {{locale}} and {{character}}."; }

            //  Files must stay inside the output folder and have names every system accepts.
            string[] parts = rest.Replace('\\', '/').Split('/');
            return parts.Any(part => part.Trim(' ', '.').Length == 0 || part.Any(character => character < ' ' || Refused.Contains(character)))
                ? $"The path \"{pattern}\" must be a plain path inside the output folder, such as \"{{locale}}/{{id}}.wav\"."
                : null;
        }

        /// <summary> Replaces whatever a file name cannot hold, so a name from the script can never point outside the output folder. </summary>
        /// <param name="name">The name from the script.</param>
        /// <returns>The safe name.</returns>
        private static string MakeSafe(string name)
        {
            //  Swap refused characters for underscores, and never leave a name of only dots or ending in one.
            string safe = string.Concat(name.Select(character => character < ' ' || Refused.Contains(character) ? '_' : character)).Trim();
            return safe.TrimEnd('.').Length == 0 ? "_" : safe.EndsWith('.') ? safe.TrimEnd('.') + "_" : safe;
        }

        /// <summary> Finds the parts of a pattern that are filled in. </summary>
        /// <returns>The pattern to search with.</returns>
        [GeneratedRegex(@"\{(id|locale|character)\}")]
        private static partial Regex Placeholder();
    }
}
