using System.Runtime.Versioning;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using Verbalize.Core.Dialogue;

namespace Verbalize.Cli
{
    /// <summary> Speaks with the voices built into Windows, which are free and need no account or internet. </summary>
    [SupportedOSPlatform("windows")]
    internal sealed class WindowsSpeechProvider : ISpeechProvider
    {
        /// <summary> How many sound samples the files hold per second. This is what these voices make by themselves; with any other number, Windows gives wrong times for the words and mouth shapes. </summary>
        private const int SamplesPerSecond = 16000;

        /// <summary> The name used in settings and files. </summary>
        public string Name => ProviderChooser.Windows;
        /// <summary> The mouth shape numbers follow Microsoft's older speech system, SAPI 5. </summary>
        public string VisemeSet => "sapi5";
        /// <summary> These voices have no styles. </summary>
        public bool HasStyles => false;

        /// <summary> Lists the voices that are installed and switched on. </summary>
        /// <param name="cancellation">Not used, since this takes no time.</param>
        /// <returns>The voices.</returns>
        public Task<IReadOnlyList<ProviderVoice>> GetVoicesAsync(CancellationToken cancellation)
        {
            //  Ask Windows for its voices.
            using SpeechSynthesizer synthesizer = new();
            IReadOnlyList<ProviderVoice> voices = synthesizer.GetInstalledVoices().Where(voice => voice.Enabled)
                .Select(voice => new ProviderVoice(voice.VoiceInfo.Name, voice.VoiceInfo.Culture.Name, voice.VoiceInfo.Gender.ToString(), []))
                .ToList();
            return Task.FromResult(voices);
        }

        /// <summary> Speaks a text into a sound, noting when each word and mouth shape comes. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <param name="cancellation">Stops before the speech starts.</param>
        /// <returns>The spoken line.</returns>
        public Task<SpokenLine> SpeakAsync(string text, VoiceChoice voice, CancellationToken cancellation)
        {
            //  Speak away from the main thread, since Windows only returns when it is done.
            return Task.Run(() => Speak(text, voice), cancellation);
        }

        /// <summary> Speaks a text and waits until it is done. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <returns>The spoken line.</returns>
        private static SpokenLine Speak(string text, VoiceChoice voice)
        {
            //  Receive the word and mouth shape notes at once and in order, not whenever a thread is free.
            SynchronizationContext.SetSynchronizationContext(new ImmediateContext());
            try
            {
                using SpeechSynthesizer synthesizer = new();
                using MemoryStream sound = new();
                synthesizer.SetOutputToAudioStream(sound, new SpeechAudioFormatInfo(SamplesPerSecond, AudioBitsPerSample.Sixteen, AudioChannel.Mono));

                //  Note each word and mouth shape as it comes.
                List<WordTiming> words = new();
                List<VisemeTiming> visemes = new();
                synthesizer.SpeakProgress += (_, progress) => words.Add(new WordTiming(progress.Text, progress.AudioPosition, null));
                synthesizer.VisemeReached += (_, viseme) => visemes.Add(new VisemeTiming(viseme.AudioPosition, viseme.Viseme));
                synthesizer.SpeakSsml(WindowsSsml.Create(text, voice));
                synthesizer.SetOutputToNull();

                //  Put the sound into a WAV file's contents.
                byte[] samples = sound.ToArray();
                return new SpokenLine(WavFile.Create(samples, SamplesPerSecond), WavFile.GetDuration(samples.Length, SamplesPerSecond), words, visemes);
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException)
            {
                throw new SpeechProviderException("Windows could not speak this line: " + exception.Message, SpeechFailure.ThisLine);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(null);
            }
        }

        /// <summary> Has nothing to clean up, since each line cleans up after itself. </summary>
        public void Dispose() { }

        /// <summary> Runs every piece of work immediately, so the notes of a line arrive in order and before it ends. </summary>
        private sealed class ImmediateContext : SynchronizationContext
        {
            /// <summary> Runs the work now. </summary>
            /// <param name="work">The work.</param>
            /// <param name="state">What the work needs.</param>
            public override void Post(SendOrPostCallback work, object? state)
            {
                //  Do not wait for another thread.
                work(state);
            }
        }
    }
}
