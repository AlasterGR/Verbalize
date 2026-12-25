namespace Verbalize.Core.Dialogue
{
    /// <summary> What the user asked the tool to do. </summary>
    public enum ToolCommand
    {
        /// <summary> Show how to use the tool. </summary>
        Help,
        /// <summary> Show the tool's version. </summary>
        Version,
        /// <summary> Make the voice files. </summary>
        Generate,
        /// <summary> List the voices. </summary>
        Voices,
    }

    /// <summary> A request to the tool, as typed on the command line. </summary>
    public sealed record ToolRequest
    {
        /// <summary> What to do. </summary>
        public ToolCommand Command { get; init; }
        /// <summary> The script files to read. </summary>
        public IReadOnlyList<string> Inputs { get; init; } = [];
        /// <summary> The folder the files go to. </summary>
        public string? Out { get; init; }
        /// <summary> The settings file, or null for none. </summary>
        public string? Config { get; init; }
        /// <summary> The language to list, or the language to use for every line whatever the script says. </summary>
        public string? Locale { get; init; }
        /// <summary> The provider to use, or null to leave it to the settings. </summary>
        public string? Provider { get; init; }
        /// <summary> True to write captions. </summary>
        public bool Srt { get; init; }
        /// <summary> True to write mouth shapes. </summary>
        public bool Visemes { get; init; }
        /// <summary> True to make every line again, even unchanged and replaced ones. </summary>
        public bool Force { get; init; }
        /// <summary> True to only show what would be made. </summary>
        public bool DryRun { get; init; }
    }

    /// <summary> Understands what was typed on the command line. </summary>
    public static class CommandLine
    {
        /// <summary> How to use the tool. </summary>
        public const string Help = """
            Verbalize makes placeholder voice for game dialogue: one sound file for each line, with captions and lip-sync data.

            verbalize generate --input <strings.csv> --out <folder> [options]
              --input <file>       The strings file from Yarn Spinner, or a table with "id" and "text" columns. Repeat it for more files.
              --out <folder>       Where the files go, such as Assets/VO.
              --srt                Also write captions.
              --visemes            Also write mouth shapes for lip-sync.
              --dry-run            Only show what would be made and how many characters it takes.
              --force              Make every line again, even unchanged ones and sound files you replaced.
              --config <file>      A settings file with voices and paths.
              --provider <name>    auto, windows or azure. "auto" uses Azure if a key is set.
              --locale <code>      Treat every line as this language, whatever the file says.

            verbalize voices [--locale <code>] [--provider <name>]
              Lists the voices and their names for the settings file.

            Azure's voices need the VERBALIZE_SPEECH_KEY environment variable, and VERBALIZE_SPEECH_REGION if it is not westeurope.
            """;

        /// <summary> Turns the typed words into a request. </summary>
        /// <param name="arguments">The words after the tool's name.</param>
        /// <returns>The request.</returns>
        /// <exception cref="FormatException">Something typed is wrong or missing.</exception>
        public static ToolRequest Parse(IReadOnlyList<string> arguments)
        {
            //  Show the help or the version whenever asked, or the help when nothing was typed.
            if (arguments.Count == 0 || arguments[0] == "help" || arguments.Any(argument => argument is "--help" or "-h")) { return new ToolRequest(); }
            if (arguments[0] == "--version") { return new ToolRequest { Command = ToolCommand.Version }; }

            //  Read the command, which always comes first.
            ToolRequest request = new()
            {
                Command = arguments[0] switch
                {
                    "generate" => ToolCommand.Generate,
                    "voices" => ToolCommand.Voices,
                    _ => throw new FormatException($"There is no command called \"{arguments[0]}\". Use generate or voices."),
                },
            };

            //  Read each option, with its value if it takes one.
            bool generates = request.Command == ToolCommand.Generate;
            for (int index = 1; index < arguments.Count; index++)
            {
                string option = arguments[index];

                //  Takes the word after the option as its value.
                string Value()
                {
                    return index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--") && arguments[index + 1].Length > 0
                        ? arguments[++index]
                        : throw new FormatException($"{option} needs a value after it.");
                }
                request = option switch
                {
                    "--locale" => request with { Locale = Value() },
                    "--provider" => request with { Provider = Value() },
                    "--input" when generates => request with { Inputs = [.. request.Inputs, Value()] },
                    "--out" when generates => request with { Out = Value() },
                    "--config" when generates => request with { Config = Value() },
                    "--srt" when generates => request with { Srt = true },
                    "--visemes" when generates => request with { Visemes = true },
                    "--force" when generates => request with { Force = true },
                    "--dry-run" when generates => request with { DryRun = true },
                    _ => throw new FormatException($"\"{arguments[0]}\" has no option called \"{option}\"."),
                };
            }

            //  Check that nothing needed is missing.
            if (generates && request.Inputs.Count == 0) { throw new FormatException("Say which file to read, with --input strings.csv."); }
            if (generates && request.Out == null) { throw new FormatException("Say where the files go, with --out Assets/VO."); }
            if (request.Provider != null && !ProviderChooser.IsKnownRequest(request.Provider)) { throw new FormatException(ProviderChooser.UnknownProvider(request.Provider)); }
            return request;
        }
    }
}
