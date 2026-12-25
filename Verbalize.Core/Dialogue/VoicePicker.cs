namespace Verbalize.Core.Dialogue
{
    /// <summary> The voice for a line, or why there is none. </summary>
    /// <param name="Voice">The voice and how it speaks, or null if there is none.</param>
    /// <param name="Problem">What is wrong, or null if nothing is.</param>
    public sealed record VoicePick(VoiceChoice? Voice, string? Problem);

    /// <summary> Decides which voice speaks a line, from the settings if they say so and otherwise with a default for each language. </summary>
    public static class VoicePicker
    {
        /// <summary> The default voice of common languages, fixed here so that a new voice in Azure's list never changes lines that are already made. </summary>
        private static readonly HashSet<string> PreferredVoices =
        [
            "en-US-JennyNeural", "en-GB-SoniaNeural", "el-GR-AthinaNeural", "de-DE-KatjaNeural", "fr-FR-DeniseNeural", "es-ES-ElviraNeural",
            "es-MX-DaliaNeural", "it-IT-ElsaNeural", "pt-BR-FranciscaNeural", "pt-PT-RaquelNeural", "nl-NL-ColetteNeural", "pl-PL-ZofiaNeural",
            "ru-RU-SvetlanaNeural", "uk-UA-PolinaNeural", "tr-TR-EmelNeural", "ja-JP-NanamiNeural", "ko-KR-SunHiNeural", "zh-CN-XiaoxiaoNeural",
        ];

        /// <summary> Picks the voice for a line. </summary>
        /// <param name="config">The settings.</param>
        /// <param name="character">Who says the line, or null if nobody is named.</param>
        /// <param name="locale">The line's language, for example "en" or "el-GR".</param>
        /// <param name="provider">The provider that will speak.</param>
        /// <param name="voices">The voices the provider offers.</param>
        /// <returns>The voice, or what is wrong.</returns>
        public static VoicePick Pick(DialogueConfig config, string? character, string locale, ISpeechProvider provider, IReadOnlyList<ProviderVoice> voices)
        {
            //  Go through the settings that fit the line, from the most general to the most particular, so the particular ones win.
            ProviderVoice? voice = null;
            string? style = null, rate = null, pitch = null;
            foreach (VoiceRule rule in config.Voices.Where(rule => Applies(rule, character, locale, provider.Name)).OrderBy(Particularity))
            {
                style = rule.Style ?? style;
                rate = rule.Rate ?? rate;
                pitch = rule.Pitch ?? pitch;
                if (rule.Voice == null) { continue; }

                //  Point out a voice the provider does not have.
                ProviderVoice? named = voices.FirstOrDefault(candidate => candidate.Name.Equals(rule.Voice, StringComparison.OrdinalIgnoreCase));
                if (named == null)
                {
                    return new VoicePick(null, $"\"{rule.Voice}\" is not one of the {provider.Name} voices. Run \"verbalize voices\" to see their names, or give the setting a \"provider\" if the voice belongs to another one.");
                }

                //  Skip a voice that speaks another language, unless the setting asks for it in this language.
                if (rule.Locale != null || Locales.SameLanguage(named.Locale, locale)) { voice = named; }
            }

            //  Use the language's default voice when the settings name none.
            voice ??= FindDefault(locale, voices);
            if (voice == null)
            {
                return new VoicePick(null, provider.Name == ProviderChooser.Windows
                    ? $"Windows has no voice for {locale} that the tool can use. Azure has voices for many languages."
                    : $"There is no {provider.Name} voice for {locale}. Run \"verbalize voices\" to see the languages.");
            }

            //  Drop the style where styles do not exist, and point out one this voice does not know.
            if (!provider.HasStyles) { style = null; }
            if (style != null && !voice.Styles.Contains(style, StringComparer.OrdinalIgnoreCase))
            {
                return new VoicePick(null, $"The voice {voice.Name} has no style called \"{style}\". " + (voice.Styles.Count == 0 ? "It has no styles." : "It has: " + string.Join(", ", voice.Styles) + "."));
            }

            //  Speak in the voice's own variety of the language when the languages match, otherwise in the line's.
            string spokenLocale = Locales.SameLanguage(voice.Locale, locale) ? voice.Locale : Locales.Expand(locale);
            return new VoicePick(new VoiceChoice(provider.Name, voice.Name, spokenLocale, style, rate ?? "default", pitch ?? "default"), null);
        }

        /// <summary> Finds the default voice of a language. </summary>
        /// <param name="locale">The language.</param>
        /// <param name="voices">The voices to choose from.</param>
        /// <returns>The voice, or null if none speaks the language.</returns>
        private static ProviderVoice? FindDefault(string locale, IReadOnlyList<ProviderVoice> voices)
        {
            //  Prefer the right region, then the fixed default, then a voice made for one language, then the list's order.
            string wanted = Locales.Expand(locale);
            return voices.Where(voice => Locales.SameLanguage(voice.Locale, locale))
                .OrderBy(voice => voice.Locale.Equals(wanted, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(voice => PreferredVoices.Contains(voice.Name) ? 0 : 1)
                .ThenBy(voice => voice.Name.Contains("Multilingual", StringComparison.OrdinalIgnoreCase) || voice.Name.Contains(':') ? 1 : 0)
                .FirstOrDefault();
        }

        /// <summary> Tells whether a voice setting is for a line. </summary>
        /// <param name="rule">The setting.</param>
        /// <param name="character">Who says the line.</param>
        /// <param name="locale">The line's language.</param>
        /// <param name="provider">The provider that will speak.</param>
        /// <returns>True if everything the setting names matches.</returns>
        private static bool Applies(VoiceRule rule, string? character, string locale, string provider)
        {
            //  Whatever the setting leaves out fits every line.
            return (rule.Character == null || rule.Character.Trim().Equals(character, StringComparison.OrdinalIgnoreCase))
                && (rule.Locale == null || Locales.Fit(rule.Locale, locale))
                && (rule.Provider == null || rule.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary> Ranks how particular a voice setting is. </summary>
        /// <param name="rule">The setting.</param>
        /// <returns>A higher number for a more particular one: a character counts most, then a language, then a provider.</returns>
        private static int Particularity(VoiceRule rule)
        {
            //  Add up what the setting names.
            return (rule.Character == null ? 0 : 4) + (rule.Locale == null ? 0 : 2) + (rule.Provider == null ? 0 : 1);
        }
    }
}
