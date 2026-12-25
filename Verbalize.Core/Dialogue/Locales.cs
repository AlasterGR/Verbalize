namespace Verbalize.Core.Dialogue
{
    /// <summary> Compares language codes, which scripts write in short ("en") and voices write in full ("en-US"). </summary>
    public static class Locales
    {
        /// <summary> The main region of languages where it is not simply the language's own letters, as "de-DE" is for "de". </summary>
        private static readonly Dictionary<string, string> MainRegions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = "en-US", ["el"] = "el-GR", ["pt"] = "pt-BR", ["zh"] = "zh-CN", ["zh-Hans"] = "zh-CN", ["zh-Hant"] = "zh-TW",
            ["ja"] = "ja-JP", ["ko"] = "ko-KR", ["uk"] = "uk-UA", ["cs"] = "cs-CZ", ["da"] = "da-DK", ["sv"] = "sv-SE",
            ["nb"] = "nb-NO", ["no"] = "nb-NO", ["ar"] = "ar-EG", ["hi"] = "hi-IN", ["he"] = "he-IL", ["vi"] = "vi-VN", ["ca"] = "ca-ES",
        };

        /// <summary> Writes a language code the way voices do: with hyphens, and with its main region if it has none. </summary>
        /// <param name="locale">The code from a script, for example "pt_BR" or "en".</param>
        /// <returns>The full code, for example "pt-BR" or "en-US".</returns>
        public static string Expand(string locale)
        {
            //  Use hyphens, then add the main region when only the language is given.
            string code = locale.Trim().Replace('_', '-');
            if (MainRegions.TryGetValue(code, out string? full)) { return full; }
            return code.Contains('-') ? code : $"{code.ToLowerInvariant()}-{code.ToUpperInvariant()}";
        }

        /// <summary> Tells whether two codes mean the same language and do not name different regions, for example "en" and "en-GB". </summary>
        /// <param name="first">One code.</param>
        /// <param name="second">The other code.</param>
        /// <returns>True if they fit together.</returns>
        public static bool Fit(string first, string second)
        {
            //  Accept equal codes, or the same language when at least one of them names no region.
            string a = first.Trim().Replace('_', '-'), b = second.Trim().Replace('_', '-');
            if (a.Equals(b, StringComparison.OrdinalIgnoreCase)) { return true; }
            return SameLanguage(a, b) && (!a.Contains('-') || !b.Contains('-') || Expand(a).Equals(Expand(b), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary> Tells whether two codes mean the same language, whatever the region. </summary>
        /// <param name="first">One code.</param>
        /// <param name="second">The other code.</param>
        /// <returns>True if the language is the same.</returns>
        public static bool SameLanguage(string first, string second)
        {
            //  Compare only the part before the region.
            return Expand(first).Split('-')[0].Equals(Expand(second).Split('-')[0], StringComparison.OrdinalIgnoreCase);
        }
    }
}
