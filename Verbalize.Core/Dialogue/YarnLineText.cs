using System.Text.RegularExpressions;

namespace Verbalize.Core.Dialogue
{
    /// <summary> A line's words split from its speaker. </summary>
    /// <param name="Character">Who says the line, or null if the line does not say.</param>
    /// <param name="Text">The words to speak.</param>
    /// <param name="HasGap">True if the game fills in part of the line while playing.</param>
    public sealed record SpokenText(string? Character, string Text, bool HasGap);

    /// <summary> Works out who says a line and which words to speak, following the way Yarn Spinner writes dialogue. </summary>
    public static partial class YarnLineText
    {
        /// <summary> Splits a line such as "Mara: Hello [b]there[/b]" into the character and the words to speak. </summary>
        /// <param name="line">The line as written in the script.</param>
        /// <param name="readCharacter">False if the character is given elsewhere, so a name and colon at the start are words to speak.</param>
        /// <returns>The character, the plain words, and whether the game fills in part of the line.</returns>
        public static SpokenText Parse(string line, bool readCharacter = true)
        {
            string? character = null;
            string text = line;

            //  Read the character from its markup if the line uses it, otherwise from the start of the line up to the first colon.
            if (readCharacter)
            {
                Match match = CharacterMarkup().Match(text);
                if (!match.Success) { match = CharacterPrefix().Match(text); }
                if (match.Success)
                {
                    character = Clean(match.Groups["name"].Value);
                    text = text[match.Length..];
                }
            }

            //  Leave out the values the game fills in, since they are not known yet.
            string withoutGaps = Placeholder().Replace(text, " ");
            return new SpokenText(string.IsNullOrEmpty(character) ? null : character, Clean(withoutGaps), withoutGaps != text);
        }

        /// <summary> Removes markup, escape marks and extra spaces from a piece of text. </summary>
        /// <param name="text">The text as written in the script.</param>
        /// <returns>The plain text.</returns>
        private static string Clean(string text)
        {
            //  Remove the markup tags, then the marks that protect special characters, then repeated spaces and unreadable characters.
            string plain = Markup().Replace(text, string.Empty);
            plain = Escape().Replace(plain, "$1");
            plain = Whitespace().Replace(plain, " ").Trim();

            //  Close the space a removed value leaves before a punctuation mark.
            return SpaceBeforePunctuation().Replace(plain, "$1");
        }

        /// <summary> Finds a character given in markup, such as [character name="Mara"]Mara: [/character]. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex("""^\s*\[character\s+name\s*=\s*"(?<name>[^"]*)"\s*\](?:.*?\[/character\])?""", RegexOptions.Singleline)]
        private static partial Regex CharacterMarkup();

        /// <summary> Finds a character's name at the start of a line, up to the first colon that is not protected by a backslash. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"^(?<name>(?:[^:\\]|\\.)*):\s*", RegexOptions.Singleline)]
        private static partial Regex CharacterPrefix();

        /// <summary> Finds a markup tag in square brackets that is not protected by a backslash. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"(?<!\\)\[[^\]]*\]")]
        private static partial Regex Markup();

        /// <summary> Finds a value the game fills in, such as {0} or {$name}. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"(?<!\\)\{[^}]*\}")]
        private static partial Regex Placeholder();

        /// <summary> Finds a backslash that protects the character after it. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"\\([:\[\]{}\\#<>/])")]
        private static partial Regex Escape();

        /// <summary> Finds runs of spaces, line breaks and unreadable characters. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"[\s\p{Cc}\uFFFE\uFFFF]+")]
        private static partial Regex Whitespace();

        /// <summary> Finds a space in front of a mark that never has one in front of it. </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@" ([,.])(?![.\w])")]
        private static partial Regex SpaceBeforePunctuation();
    }
}
