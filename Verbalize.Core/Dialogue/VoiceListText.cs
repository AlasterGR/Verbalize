using System.Text;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Writes a provider's voices as a list to read on the screen. </summary>
    public static class VoiceListText
    {
        /// <summary> Lists the voices of one language, or of every language. </summary>
        /// <param name="voices">The provider's voices.</param>
        /// <param name="locale">The language to list, or null for all.</param>
        /// <returns>One line for each voice: its name, language, gender and styles.</returns>
        public static string Build(IReadOnlyList<ProviderVoice> voices, string? locale)
        {
            //  Keep the voices of the language, in order of language and name.
            List<ProviderVoice> listed = voices.Where(voice => locale == null || Locales.Fit(locale, voice.Locale))
                .OrderBy(voice => voice.Locale, StringComparer.Ordinal).ThenBy(voice => voice.Name, StringComparer.Ordinal).ToList();

            //  Say which languages there are when the asked one has no voice.
            if (listed.Count == 0)
            {
                return voices.Count == 0
                    ? "There are no voices."
                    : $"There is no voice for {locale}. The languages are: " + string.Join(", ", voices.Select(voice => voice.Locale).Distinct().Order(StringComparer.Ordinal)) + ".";
            }

            //  Line the columns up by the longest name.
            int nameWidth = listed.Max(voice => voice.Name.Length), localeWidth = listed.Max(voice => voice.Locale.Length);
            StringBuilder text = new();
            foreach (ProviderVoice voice in listed)
            {
                string styles = voice.Styles.Count == 0 ? string.Empty : "  styles: " + string.Join(", ", voice.Styles);
                text.AppendLine($"{voice.Name.PadRight(nameWidth)}  {voice.Locale.PadRight(localeWidth)}  {voice.Gender.PadRight(7)}{styles}".TrimEnd());
            }
            return text.ToString().TrimEnd();
        }
    }
}
