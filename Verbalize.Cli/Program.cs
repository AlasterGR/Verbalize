using System.Reflection;
using System.Text;
using Verbalize.Core;
using Verbalize.Core.Dialogue;

namespace Verbalize.Cli
{
    /// <summary> The command-line tool: reads what was typed, does it, and shows the outcome. The rules live in Verbalize.Core. </summary>
    internal static class Program
    {
        /// <summary> What the tool returns when everything worked. </summary>
        private const int Success = 0;
        /// <summary> What the tool returns when something could not be done. </summary>
        private const int Failure = 1;
        /// <summary> What the tool returns when it was asked for something it does not understand. </summary>
        private const int WrongUse = 2;

        /// <summary> Starts the tool. </summary>
        /// <param name="arguments">The words typed after the tool's name.</param>
        /// <returns>0 if everything worked, 1 if something failed, 2 if the request was not understood.</returns>
        private static async Task<int> Main(string[] arguments)
        {
            //  Show every language's letters correctly.
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            //  Let Ctrl+C stop the work between two lines instead of cutting a file short.
            using CancellationTokenSource cancellation = new();
            Console.CancelKeyPress += (_, press) => { press.Cancel = true; cancellation.Cancel(); };

            //  Do what was asked, and show any problem as a plain sentence.
            try
            {
                ToolRequest request = CommandLine.Parse(arguments);
                switch (request.Command)
                {
                    case ToolCommand.Generate:
                        return await GenerateAsync(request, cancellation.Token);
                    case ToolCommand.Voices:
                        return await ListVoicesAsync(request, cancellation.Token);
                    case ToolCommand.Version:
                        Console.WriteLine("verbalize " + Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
                        return Success;
                    default:
                        Console.WriteLine(CommandLine.Help);
                        return Success;
                }
            }
            catch (FormatException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return WrongUse;
            }
            catch (Exception exception) when (exception is SpeechProviderException or IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine(exception.Message);
                return Failure;
            }
            catch (OperationCanceledException)
            {
                Console.Error.WriteLine("Stopped.");
                return Failure;
            }
        }

        /// <summary> Makes the voice files of the scripts and shows how it went. </summary>
        /// <param name="request">The request.</param>
        /// <param name="cancellation">Stops the work between two lines.</param>
        /// <returns>0 if every line is in order, otherwise 1.</returns>
        private static async Task<int> GenerateAsync(ToolRequest request, CancellationToken cancellation)
        {
            //  Read the settings and the scripts.
            DialogueConfig config = request.Config == null ? new DialogueConfig() : DialogueConfig.Parse(await File.ReadAllTextAsync(request.Config, cancellation));
            List<DialogueLine> lines = new();
            List<string> skippedRows = new();
            foreach (string input in request.Inputs)
            {
                ScriptReadResult script = ScriptReaders.Read(await File.ReadAllTextAsync(input, cancellation));
                lines.AddRange(script.Lines);
                skippedRows.AddRange(script.Problems);
            }

            //  Choose the kinds of files to make.
            List<IOutputWriter> writers = [new AudioWriter()];
            if (request.Srt) { writers.Add(new SrtWriter()); }
            if (request.Visemes) { writers.Add(new VisemeWriter()); }
            GenerationOptions options = new(request.Out!, writers, request.Locale, request.Force, request.DryRun);

            //  Make the files and show the summary.
            (ISpeechProvider provider, string explanation) = OpenProvider(request.Provider ?? config.Provider);
            using (provider)
            {
                GenerationReport report = await new DialogueGenerator(provider, config, Console.WriteLine).RunAsync(lines, options, cancellation);
                Console.WriteLine(ReportText.Build(report, skippedRows, explanation));
                return report.Succeeded ? Success : Failure;
            }
        }

        /// <summary> Shows the voices of the chosen provider. </summary>
        /// <param name="request">The request, with the language and provider if given.</param>
        /// <param name="cancellation">Stops the work early.</param>
        /// <returns>0 if the voices were listed.</returns>
        private static async Task<int> ListVoicesAsync(ToolRequest request, CancellationToken cancellation)
        {
            //  Ask the provider for its voices and show those of the language.
            (ISpeechProvider provider, string explanation) = OpenProvider(request.Provider ?? ProviderChooser.Auto);
            using (provider)
            {
                Console.WriteLine(VoiceListText.Build(await provider.GetVoicesAsync(cancellation), request.Locale));
                Console.WriteLine();
                Console.WriteLine(explanation);
                return Success;
            }
        }

        /// <summary> Opens the provider that should speak. </summary>
        /// <param name="requested">"auto", "windows" or "azure".</param>
        /// <returns>The provider, and why it was chosen.</returns>
        /// <exception cref="SpeechProviderException">No provider can be used.</exception>
        private static (ISpeechProvider Provider, string Explanation) OpenProvider(string requested)
        {
            //  Look for an Azure key where the Windows app looks too, and mention a damaged settings file.
            string settingsFile = SpeechCredentialsResolver.DefaultSettingsFilePath(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
            SpeechCredentials credentials = SpeechCredentialsResolver.Resolve(Environment.GetEnvironmentVariable, settingsFile, "westeurope");
            if (credentials.Problem != null) { Console.Error.WriteLine(credentials.Problem); }

            //  Open the chosen provider.
            ProviderDecision decision = ProviderChooser.Choose(requested, credentials.HasKey, OperatingSystem.IsWindows());
            if (decision.Provider == ProviderChooser.Windows && OperatingSystem.IsWindows()) { return (new WindowsSpeechProvider(), decision.Explanation); }
            if (decision.Provider == ProviderChooser.Azure) { return (new AzureSpeechProvider(credentials), decision.Explanation); }
            throw new SpeechProviderException(decision.Explanation, SpeechFailure.EveryLine);
        }
    }
}
