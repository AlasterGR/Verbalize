namespace Verbalize.Core.Dialogue
{
    /// <summary> What a run should do. </summary>
    /// <param name="OutputFolder">The folder the files go to.</param>
    /// <param name="Writers">The kinds of files to make.</param>
    /// <param name="Locale">The language to use for every line, or null to follow the script.</param>
    /// <param name="Force">True to make every line again, even unchanged and replaced ones.</param>
    /// <param name="DryRun">True to only work out what would be made.</param>
    public sealed record GenerationOptions(string OutputFolder, IReadOnlyList<IOutputWriter> Writers, string? Locale = null, bool Force = false, bool DryRun = false);

    /// <summary> A line that has to be made. </summary>
    /// <param name="Line">The line.</param>
    /// <param name="Voice">How to speak it.</param>
    /// <param name="Files">The files to write, each with its writer.</param>
    /// <param name="MadeFrom">The code of its text and voice settings.</param>
    public sealed record LineJob(DialogueLine Line, VoiceChoice Voice, IReadOnlyList<(IOutputWriter Writer, string Path)> Files, string MadeFrom);

    /// <summary> How a run went. </summary>
    /// <param name="DryRun">True if nothing was really made.</param>
    /// <param name="Made">The lines that were made, or would be.</param>
    /// <param name="Unchanged">How many lines were already up to date.</param>
    /// <param name="Kept">The sound files that were left alone because someone replaced them.</param>
    /// <param name="Failures">Why each failed line failed.</param>
    /// <param name="NotTried">How many lines were not reached because the run stopped early.</param>
    /// <param name="AssumedLocale">The language used for lines whose script gives none, or null if there were none.</param>
    public sealed record GenerationReport(bool DryRun, IReadOnlyList<LineJob> Made, int Unchanged, IReadOnlyList<string> Kept,
        IReadOnlyList<string> Failures, int NotTried, string? AssumedLocale)
    {
        /// <summary> True if every line is in order. </summary>
        public bool Succeeded => Failures.Count == 0 && NotTried == 0;
    }

    /// <summary> Makes the voice files of a script, but only those that are missing or out of date. </summary>
    /// <param name="provider">What speaks the lines.</param>
    /// <param name="config">The settings.</param>
    /// <param name="showProgress">Shows a sentence to the user while the run goes on.</param>
    /// <param name="wait">Waits for a time; tests pass one that does not really wait.</param>
    public sealed class DialogueGenerator(ISpeechProvider provider, DialogueConfig config, Action<string> showProgress, Func<TimeSpan, CancellationToken, Task>? wait = null)
    {
        /// <summary> How long to wait before each new try when the provider is busy. Azure's free tier counts requests by the minute. </summary>
        private static readonly TimeSpan[] Waits = [TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(40)];
        /// <summary> Waits for a time. </summary>
        private readonly Func<TimeSpan, CancellationToken, Task> wait = wait ?? Task.Delay;

        /// <summary> Makes the files of the given lines. </summary>
        /// <param name="lines">The lines.</param>
        /// <param name="options">What to do.</param>
        /// <param name="cancellation">Stops the run between two lines.</param>
        /// <returns>How it went.</returns>
        public async Task<GenerationReport> RunAsync(IReadOnlyList<DialogueLine> lines, GenerationOptions options, CancellationToken cancellation)
        {
            //  Work out what each line needs before speaking any of them.
            IReadOnlyList<ProviderVoice> voices = await provider.GetVoicesAsync(cancellation);
            GenerationManifest manifest = GenerationManifest.Load(options.OutputFolder);
            List<LineJob> jobs = new(), made = new();
            List<string> kept = new(), failures = new();
            HashSet<string> takenPaths = new(StringComparer.OrdinalIgnoreCase);
            int unchanged = 0;
            foreach (DialogueLine line in lines)
            {
                //  Find the line's voice and files, and leave it out if either cannot be decided.
                LineJob? job = Plan(line, options, voices, takenPaths, out string? problem);
                if (job == null) { failures.Add(problem!); continue; }

                //  Sort it by the state of its files: replaced by someone, up to date, or to be made.
                List<FileState> states = job.Files.Select(file => manifest.GetState(options.OutputFolder, file.Path, job.MadeFrom)).ToList();
                if (options.Force) { jobs.Add(job); }
                else if (states.Contains(FileState.NotOurs)) { kept.Add(job.Files[states.IndexOf(FileState.NotOurs)].Path); }
                else if (states.All(state => state == FileState.Current)) { unchanged++; }
                else { jobs.Add(job); }
            }

            //  Make the lines one after another, unless this run only looks.
            int tried = 0;
            if (options.DryRun) { made = jobs; tried = jobs.Count; }
            foreach (LineJob job in jobs.Skip(tried))
            {
                if (cancellation.IsCancellationRequested) { break; }
                tried++;
                try
                {
                    showProgress($"{tried}/{jobs.Count}  {job.Files[0].Path}");
                    SpokenLine spoken = await SpeakPatientlyAsync(job, cancellation);
                    Write(job, spoken, options.OutputFolder, manifest);
                    made.Add(job);
                }
                catch (OperationCanceledException) { tried--; break; }
                catch (Exception exception) when (exception is SpeechProviderException or IOException or UnauthorizedAccessException)
                {
                    //  Note the failure and go on, unless every other line would fail in the same way.
                    failures.Add($"{job.Files[0].Path}: {ToOneLine(exception.Message)}");
                    if (exception is SpeechProviderException { Failure: SpeechFailure.EveryLine }) { break; }
                }
            }

            //  Tell which language was assumed, if any line needed that.
            bool assumed = options.Locale == null && lines.Any(line => line.Locale == null);
            return new GenerationReport(options.DryRun, made, unchanged, kept, failures, jobs.Count - tried, assumed ? config.Locale : null);
        }

        /// <summary> Decides the voice and the files of a line. </summary>
        /// <param name="line">The line.</param>
        /// <param name="options">What the run does.</param>
        /// <param name="voices">The voices to choose from.</param>
        /// <param name="takenPaths">The paths other lines already use; this line's are added.</param>
        /// <param name="problem">Why the line cannot be made, or null if it can.</param>
        /// <returns>The work to do, or null if the line cannot be made.</returns>
        private LineJob? Plan(DialogueLine line, GenerationOptions options, IReadOnlyList<ProviderVoice> voices, HashSet<string> takenPaths, out string? problem)
        {
            //  Pick the voice for the line's language.
            string locale = options.Locale ?? line.Locale ?? config.Locale;
            VoicePick pick = VoicePicker.Pick(config, line.Character, locale, provider, voices);
            problem = pick.Problem == null ? null : $"{line.Id} ({locale}): {pick.Problem}";
            if (pick.Voice == null) { return null; }

            //  Name the files, and refuse a name that another line already uses.
            List<(IOutputWriter Writer, string Path)> files = options.Writers.Select(writer => (writer, OutputPaths.Fill(writer.GetPattern(config.Paths), line, locale))).ToList();
            string? taken = files.Select(file => file.Path).FirstOrDefault(path => !takenPaths.Add(path));
            if (taken != null)
            {
                problem = $"{line.Id} ({locale}): another file already uses the name {taken}. Each line needs its own id in each language.";
                return null;
            }
            return new LineJob(line, pick.Voice, files, GenerationManifest.HashLine(line.Text, pick.Voice));
        }

        /// <summary> Speaks a line, waiting and trying again while the provider is busy. </summary>
        /// <param name="job">The line.</param>
        /// <param name="cancellation">Stops the waiting.</param>
        /// <returns>The spoken line.</returns>
        private async Task<SpokenLine> SpeakPatientlyAsync(LineJob job, CancellationToken cancellation)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return await provider.SpeakAsync(job.Line.Text, job.Voice, cancellation);
                }
                //  Give up after the last wait, and let the caller note the failure.
                catch (SpeechProviderException exception) when (exception.Failure == SpeechFailure.TryLater && attempt < Waits.Length)
                {
                    showProgress($"The voice service is busy. Trying again in {Waits[attempt].TotalSeconds} seconds.");
                    await wait(Waits[attempt], cancellation);
                }
            }
        }

        /// <summary> Writes a line's files and remembers them. </summary>
        /// <param name="job">The line.</param>
        /// <param name="spoken">The spoken line.</param>
        /// <param name="outputFolder">The output folder.</param>
        /// <param name="manifest">The memory to update.</param>
        private void Write(LineJob job, SpokenLine spoken, string outputFolder, GenerationManifest manifest)
        {
            //  Make every file's contents first, so a line is written whole or not at all.
            List<(string Path, byte[] Contents)> files = job.Files.Select(file => (file.Path, file.Writer.Create(job.Line, job.Voice, provider.VisemeSet, spoken))).ToList();
            foreach ((string path, byte[] contents) in files)
            {
                //  Make the folder if needed, then write the file.
                string fullPath = Path.Combine(outputFolder, path);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                File.WriteAllBytes(fullPath, contents);
                manifest.Remember(path, job.MadeFrom, contents);
            }

            //  Save after each line, so a stopped run does not forget what it made.
            manifest.Save(outputFolder);
        }

        /// <summary> Puts a message of several lines on one line. </summary>
        /// <param name="message">The message.</param>
        /// <returns>The message on one line.</returns>
        private static string ToOneLine(string message)
        {
            //  Join the lines that are not blank.
            return string.Join(" ", message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
    }
}
