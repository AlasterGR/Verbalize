using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Where the files of each line go, inside the output folder. </summary>
    /// <remarks>
    /// Captions and mouth shapes have their own folders because Yarn Spinner takes any file in a language's folder whose name
    /// matches a line as that line's sound, so other files there would hide the sound.
    /// </remarks>
    public sealed record OutputPatterns
    {
        /// <summary> Where the sound goes. </summary>
        public string Audio { get; init; } = "{locale}/{id}.wav";
        /// <summary> Where the captions go. </summary>
        public string Captions { get; init; } = "captions/{locale}/{id}.srt";
        /// <summary> Where the mouth shapes go. </summary>
        public string Visemes { get; init; } = "visemes/{locale}/{id}.visemes.json";
    }

    /// <summary> A voice setting for some of the lines; whatever it leaves out stays as it was. </summary>
    public sealed record VoiceRule
    {
        /// <summary> The character it is for, or null for everyone. </summary>
        public string? Character { get; init; }
        /// <summary> The language it is for, or null for every language. </summary>
        public string? Locale { get; init; }
        /// <summary> The provider it is for, "windows" or "azure", or null for both. </summary>
        public string? Provider { get; init; }
        /// <summary> The voice's name, as the "voices" command prints it. </summary>
        public string? Voice { get; init; }
        /// <summary> The speaking style, such as "cheerful". </summary>
        public string? Style { get; init; }
        /// <summary> How fast to speak, such as "+10%". </summary>
        public string? Rate { get; init; }
        /// <summary> How high to speak, such as "-5%". </summary>
        public string? Pitch { get; init; }
    }

    /// <summary> The optional settings of a run. Everything has a default, so no file is needed. </summary>
    public sealed partial record DialogueConfig
    {
        /// <summary> How the settings file is read: capitals do not matter, comments are allowed, and unknown names are refused so typing mistakes are noticed. </summary>
        private static readonly JsonSerializerOptions ReadOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        /// <summary> Which provider to use: "auto", "windows" or "azure". </summary>
        public string Provider { get; init; } = "auto";
        /// <summary> The language of lines whose script gives none. </summary>
        public string Locale { get; init; } = "en-US";
        /// <summary> Where the files go. </summary>
        public OutputPatterns Paths { get; init; } = new();
        /// <summary> The voice settings, for everyone or for some characters and languages. </summary>
        public IReadOnlyList<VoiceRule> Voices { get; init; } = [];

        /// <summary> Reads the settings from the text of a settings file. </summary>
        /// <param name="json">The file's text.</param>
        /// <returns>The settings.</returns>
        /// <exception cref="FormatException">The text cannot be read, or a setting has a value that cannot work.</exception>
        public static DialogueConfig Parse(string json)
        {
            //  Read the file, and say where it went wrong if it cannot be read.
            DialogueConfig config;
            try
            {
                config = JsonSerializer.Deserialize<DialogueConfig>(json, ReadOptions) ?? new DialogueConfig();
            }
            catch (JsonException exception)
            {
                string place = exception.LineNumber is long line ? $" near line {line + 1}" : string.Empty;
                string setting = string.IsNullOrEmpty(exception.Path) || exception.Path == "$" ? string.Empty : $" at \"{exception.Path.TrimStart('$', '.')}\"";
                throw new FormatException($"The settings file could not be read{place}{setting}. Check the spelling of the names, the quotes and the commas.");
            }

            //  Refuse settings that cannot work, before anything is spoken.
            string? problem = config.FindProblem();
            return problem == null ? config : throw new FormatException(problem);
        }

        /// <summary> Looks for a setting that cannot work. </summary>
        /// <returns>What is wrong, or null if everything is fine.</returns>
        private string? FindProblem()
        {
            //  Treat a setting that was written as null as a mistake.
            if (Provider is null || Locale is null || Paths is null || Voices is null || Voices.Any(rule => rule is null))
            {
                return "The settings file has an empty value. Leave the setting out instead.";
            }

            //  Check the provider's name.
            if (!ProviderChooser.IsKnownRequest(Provider)) { return ProviderChooser.UnknownProvider(Provider); }

            //  Check where the files go.
            foreach (string pattern in new[] { Paths.Audio, Paths.Captions, Paths.Visemes })
            {
                string? problem = OutputPaths.FindProblem(pattern);
                if (problem != null) { return problem; }
            }

            //  Check each voice setting.
            foreach (VoiceRule rule in Voices)
            {
                if (rule.Provider != null && !ProviderChooser.IsProvider(rule.Provider)) { return ProviderChooser.UnknownProvider(rule.Provider); }
                if (rule.Rate != null && !Rate().IsMatch(rule.Rate)) { return $"The rate \"{rule.Rate}\" is not one the voices understand. Write a change such as \"+10%\" or \"-20%\"."; }
                if (rule.Pitch != null && !Rate().IsMatch(rule.Pitch)) { return $"The pitch \"{rule.Pitch}\" is not one the voices understand. Write a change such as \"+10%\" or \"-20%\"."; }
            }
            return null;
        }

        /// <summary> Recognises a change in per cent, with its sign, or the word "default". </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"^(default|[+-]\d{1,3}%)$")]
        private static partial Regex Rate();
    }
}
