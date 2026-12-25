using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> Checks that a run makes the right files, only when needed, and copes with failures. </summary>
    public sealed class DialogueGeneratorTests : IDisposable
    {
        /// <summary> A folder of its own for each test. </summary>
        private readonly string folder = Directory.CreateTempSubdirectory("verbalize-test-").FullName;
        /// <summary> The waits the generator asked for, which tests do not really wait. </summary>
        private readonly List<TimeSpan> waits = new();

        /// <summary> A short script in two languages. </summary>
        private static readonly DialogueLine[] Script =
        [
            new("one", "Hello", "Mara", "en"),
            new("two", "Goodbye", "Tom", "en"),
            new("one", "Γεια", "Mara", "el"),
        ];

        /// <summary> Removes the test's folder. </summary>
        public void Dispose()
        {
            //  Clean up everything the test wrote.
            Directory.Delete(folder, recursive: true);
        }

        /// <summary> Runs the generator with sound files only. </summary>
        /// <param name="provider">The stand-in provider.</param>
        /// <param name="lines">The script.</param>
        /// <param name="force">Whether to make everything again.</param>
        /// <param name="dryRun">Whether to only look.</param>
        /// <param name="config">The settings, or null for the defaults.</param>
        /// <param name="writers">The kinds of files, or none for only the sound.</param>
        /// <returns>How it went.</returns>
        private Task<GenerationReport> Run(FakeProvider provider, IReadOnlyList<DialogueLine> lines, bool force = false, bool dryRun = false, DialogueConfig? config = null, params IOutputWriter[] writers)
        {
            //  Note the waits instead of waiting.
            Task Wait(TimeSpan time, CancellationToken cancellation) { waits.Add(time); return Task.CompletedTask; }
            GenerationOptions options = new(folder, writers.Length == 0 ? [new AudioWriter()] : writers, null, force, dryRun);
            return new DialogueGenerator(provider, config ?? new DialogueConfig(), _ => { }, Wait).RunAsync(lines, options, CancellationToken.None);
        }

        /// <summary> Lists the files in the test's folder. </summary>
        /// <returns>Their paths inside it, in order.</returns>
        private string[] ListFiles()
        {
            //  Use forward slashes on every system.
            return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();
        }

        /// <summary> A first run names the files by language and line, and a second run makes nothing. </summary>
        [Fact]
        public async Task Run_Twice_MakesFilesOnce()
        {
            //  Run and check the files.
            GenerationReport first = await Run(new FakeProvider(), Script);
            Assert.True(first.Succeeded);
            Assert.Equal(["el/one.wav", "en/one.wav", "en/two.wav", "verbalize-manifest.json"], ListFiles());

            //  Run again and check that nothing was spoken.
            FakeProvider provider = new();
            GenerationReport second = await Run(provider, Script);
            Assert.Empty(provider.Spoken);
            Assert.Equal((0, 3), (second.Made.Count, second.Unchanged));
        }

        /// <summary> Only a line whose words, voice settings or files changed is made again. </summary>
        [Fact]
        public async Task Run_AfterChange_MakesOnlyThatLine()
        {
            //  Make everything, then edit one line.
            await Run(new FakeProvider(), Script);
            FakeProvider provider = new();
            DialogueLine[] edited = [Script[0], Script[1] with { Text = "See you" }, Script[2]];
            await Run(provider, edited);
            Assert.Equal(["See you"], provider.Spoken);

            //  Change the voice of one character, who speaks in two languages.
            provider.Spoken.Clear();
            DialogueConfig config = new() { Voices = [new VoiceRule { Character = "Mara", Rate = "+10%" }] };
            await Run(provider, edited, config: config);
            Assert.Equal(["Hello", "Γεια"], provider.Spoken);

            //  Delete one file.
            provider.Spoken.Clear();
            File.Delete(Path.Combine(folder, "en", "one.wav"));
            await Run(provider, edited, config: config);
            Assert.Equal(["Hello"], provider.Spoken);
        }

        /// <summary> A sound that someone replaced is kept even when its line changes, until everything is forced. </summary>
        [Fact]
        public async Task Run_ReplacedSound_IsKeptUnlessForced()
        {
            //  Make everything, then put a recording in place of one sound and edit its line.
            await Run(new FakeProvider(), Script);
            string recording = Path.Combine(folder, "en", "two.wav");
            File.WriteAllText(recording, "a real voice");
            DialogueLine[] edited = [Script[0], Script[1] with { Text = "See you" }, Script[2]];

            //  Check that the recording survives a normal run.
            GenerationReport report = await Run(new FakeProvider(), edited);
            Assert.Equal(["en/two.wav"], report.Kept);
            Assert.Equal("a real voice", File.ReadAllText(recording));

            //  Check that a forced run replaces it.
            Assert.Equal(3, (await Run(new FakeProvider(), edited, force: true)).Made.Count);
            Assert.NotEqual("a real voice", File.ReadAllText(recording));
        }

        /// <summary> A dry run speaks and writes nothing, but says what it would do. </summary>
        [Fact]
        public async Task Run_DryRun_OnlyReports()
        {
            //  Look at a new script.
            FakeProvider provider = new();
            GenerationReport report = await Run(provider, Script, dryRun: true);

            //  Check that nothing happened and the summary has the lines and characters.
            Assert.Empty(provider.Spoken);
            Assert.Empty(ListFiles());
            string text = ReportText.Build(report, [], "Used a test voice.");
            Assert.Contains("en/one.wav  en-US-JennyNeural  \"Hello\"", text);
            Assert.Contains("Would make 3 lines, about 16 characters. This was only a look", text);
        }

        /// <summary> One failed line is reported and the others are still made. </summary>
        [Fact]
        public async Task Run_OneLineFails_GoesOn()
        {
            //  Fail one line, and give another a language nobody speaks.
            FakeProvider provider = new() { BeforeSpeaking = text => { if (text == "Hello") { throw new SpeechProviderException("The line is\n\ntoo odd.", SpeechFailure.ThisLine); } } };
            GenerationReport report = await Run(provider, [.. Script, new DialogueLine("three", "Hei", null, "fi")]);

            //  Check what was made and what was said about the others.
            Assert.False(report.Succeeded);
            Assert.Equal(["Goodbye", "Γεια"], report.Made.Select(job => job.Line.Text));
            Assert.Equal(2, report.Failures.Count);
            Assert.StartsWith("three (fi): There is no azure voice for fi.", report.Failures[0]);
            Assert.Equal("en/one.wav: The line is too odd.", report.Failures[1]);
        }

        /// <summary> A failure that every line would share stops the run instead of repeating itself. </summary>
        [Fact]
        public async Task Run_EveryLineWouldFail_StopsAtOnce()
        {
            //  Refuse the key on the first line.
            FakeProvider provider = new() { BeforeSpeaking = _ => throw new SpeechProviderException("Wrong key.", SpeechFailure.EveryLine) };
            GenerationReport report = await Run(provider, Script);

            //  Check that only one line was tried.
            Assert.Single(provider.Spoken);
            Assert.Equal((1, 2), (report.Failures.Count, report.NotTried));
            Assert.Contains("Stopped before 2 more lines.", ReportText.Build(report, [], string.Empty));
        }

        /// <summary> A busy provider is given time, and the line is tried again. </summary>
        [Fact]
        public async Task Run_ProviderBusy_WaitsAndTriesAgain()
        {
            //  Be busy for the first two tries.
            int tries = 0;
            FakeProvider provider = new() { BeforeSpeaking = _ => { if (++tries <= 2) { throw new SpeechProviderException("Busy.", SpeechFailure.TryLater); } } };
            GenerationReport report = await Run(provider, [Script[0]]);

            //  Check that it worked after two growing waits.
            Assert.True(report.Succeeded);
            Assert.Equal([TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20)], waits);

            //  Check that it gives up in the end.
            FakeProvider alwaysBusy = new() { BeforeSpeaking = _ => throw new SpeechProviderException("Busy.", SpeechFailure.TryLater) };
            Assert.Single((await Run(alwaysBusy, [Script[1]])).Failures);
            Assert.Equal(4, alwaysBusy.Spoken.Count);
        }

        /// <summary> Captions and lip-sync files go to their own folders, are made when first asked for, and are not trusted after a run without them. </summary>
        [Fact]
        public async Task Run_ExtraFiles_StayInStep()
        {
            //  Make only the sound, then ask for the other files too.
            IOutputWriter[] all = [new AudioWriter(), new SrtWriter(), new VisemeWriter()];
            await Run(new FakeProvider(), [Script[0]]);
            Assert.Single((await Run(new FakeProvider(), [Script[0]], writers: all)).Made);
            Assert.Equal(["captions/en/one.srt", "en/one.wav", "verbalize-manifest.json", "visemes/en/one.visemes.json"], ListFiles());

            //  Edit the line and make only its sound, then ask for everything again.
            DialogueLine[] edited = [Script[0] with { Text = "Hi" }];
            await Run(new FakeProvider(), edited);
            GenerationReport report = await Run(new FakeProvider(), edited, writers: all);

            //  Check that the old captions were noticed and replaced.
            Assert.Single(report.Made);
            Assert.Contains("Hi", File.ReadAllText(Path.Combine(folder, "captions", "en", "one.srt")));
            Assert.Equal(1, (await Run(new FakeProvider(), edited, writers: all)).Unchanged);
        }

        /// <summary> Two lines with the same name in one language do not overwrite each other. </summary>
        [Fact]
        public async Task Run_SameNameTwice_ReportsTheSecond()
        {
            //  Use one name twice, with different capitals.
            GenerationReport report = await Run(new FakeProvider(), [Script[0], Script[0] with { Id = "ONE", Text = "Other" }]);
            Assert.Equal("Hello", Assert.Single(report.Made).Line.Text);
            Assert.Contains("already uses the name en/ONE.wav", Assert.Single(report.Failures));
        }

        /// <summary> A damaged memory file stops the run, so recordings are never overwritten by a guess. </summary>
        /// <param name="contents">The damaged contents.</param>
        [Theory]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("{ \"version\": 2, \"files\": {} }")]
        public async Task Run_DamagedManifest_Stops(string contents)
        {
            //  Damage the file and check the explanation.
            File.WriteAllText(Path.Combine(folder, GenerationManifest.FileName), contents);
            FormatException exception = await Assert.ThrowsAsync<FormatException>(() => Run(new FakeProvider(), Script));
            Assert.Contains("--force", exception.Message);
        }

        /// <summary> The summary mentions a guessed language, missing words and rows that were left out. </summary>
        [Fact]
        public async Task Build_MentionsWhatTheUserMayNotExpect()
        {
            //  Make a line without a language and with a value the game fills in.
            GenerationReport report = await Run(new FakeProvider(), [new DialogueLine("one", "You have coins", null, null, HasGap: true)]);
            string text = ReportText.Build(report, ["two: it has no words to speak, so it was left out."], "Used a test voice.");

            //  Check each remark.
            Assert.Contains("Made 1 line, about 14 characters.", text);
            Assert.Contains("so en-US was used", text);
            Assert.Contains("that part is not spoken:" + Environment.NewLine + "  - one", text);
            Assert.Contains("Left out 1 row of the script:", text);
            Assert.EndsWith("Used a test voice.", text);
        }
    }
}
