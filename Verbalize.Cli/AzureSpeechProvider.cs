using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;
using Verbalize.Core;
using Verbalize.Core.Dialogue;

namespace Verbalize.Cli
{
    /// <summary> Speaks with Azure's neural voices, which sound natural and cover many languages but need a key. </summary>
    internal sealed class AzureSpeechProvider : ISpeechProvider
    {
        /// <summary> The connection settings: the key, the region and the kind of sound. </summary>
        private readonly SpeechConfig config;

        /// <summary> The name used in settings and files. </summary>
        public string Name => ProviderChooser.Azure;
        /// <summary> The mouth shape numbers follow Azure's own table. </summary>
        public string VisemeSet => "azure";
        /// <summary> Some of these voices have styles. </summary>
        public bool HasStyles => true;

        /// <summary> Prepares the connection. Nothing is sent yet. </summary>
        /// <param name="credentials">The key and region.</param>
        public AzureSpeechProvider(SpeechCredentials credentials)
        {
            //  Ask for WAV sound: one channel, 24,000 samples each second.
            config = SpeechConfig.FromSubscription(credentials.Key, credentials.Region);
            config.SetSpeechSynthesisOutputFormat(SpeechSynthesisOutputFormat.Riff24Khz16BitMonoPcm);
        }

        /// <summary> Downloads the list of voices, which costs nothing. </summary>
        /// <param name="cancellation">Not used, since the list arrives quickly.</param>
        /// <returns>The voices.</returns>
        public async Task<IReadOnlyList<ProviderVoice>> GetVoicesAsync(CancellationToken cancellation)
        {
            //  Ask Azure for its voices, and explain if it did not send them.
            using SpeechSynthesizer synthesizer = new(config, null as AudioConfig);
            using SynthesisVoicesResult result = await synthesizer.GetVoicesAsync();
            if (result.Reason != ResultReason.VoicesListRetrieved)
            {
                throw new SpeechProviderException("The list of Azure voices could not be downloaded. Check the internet connection, the key and the region. " + result.ErrorDetails, SpeechFailure.EveryLine);
            }
            return result.Voices.Select(voice => new ProviderVoice(voice.ShortName, voice.Locale, voice.Gender.ToString(), voice.StyleList.Where(style => style.Length > 0).ToList())).ToList();
        }

        /// <summary> Speaks a text into a sound, noting when each word and mouth shape comes. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <param name="cancellation">Stops before the speech starts.</param>
        /// <returns>The spoken line.</returns>
        public async Task<SpokenLine> SpeakAsync(string text, VoiceChoice voice, CancellationToken cancellation)
        {
            //  Note each word and mouth shape as it comes. Azure gives their times in steps of 100 nanoseconds.
            cancellation.ThrowIfCancellationRequested();
            using SpeechSynthesizer synthesizer = new(config, null as AudioConfig);
            List<WordTiming> words = new();
            List<VisemeTiming> visemes = new();
            synthesizer.WordBoundary += (_, word) =>
            {
                TimeSpan start = TimeSpan.FromTicks((long)word.AudioOffset);
                if (word.BoundaryType == SpeechSynthesisBoundaryType.Word) { words.Add(new WordTiming(word.Text, start, start + word.Duration)); }
            };
            synthesizer.VisemeReceived += (_, viseme) => visemes.Add(new VisemeTiming(TimeSpan.FromTicks((long)viseme.AudioOffset), (int)viseme.VisemeId));

            //  Speak the line and return it if Azure finished.
            using SpeechSynthesisResult result = await synthesizer.SpeakSsmlAsync(AzureSpeechRules.CreateSsml(text, voice));
            if (result.Reason == ResultReason.SynthesizingAudioCompleted)
            {
                return new SpokenLine(result.AudioData, result.AudioDuration, words, visemes);
            }

            //  Otherwise explain with Azure's own error code and details.
            SpeechSynthesisCancellationDetails details = SpeechSynthesisCancellationDetails.FromResult(result);
            string code = details.ErrorCode.ToString();
            throw new SpeechProviderException(SpeechFailureMessage.Build(true, code, details.ErrorDetails), AzureSpeechRules.Classify(code));
        }

        /// <summary> Has nothing to clean up, since each line cleans up after itself. </summary>
        public void Dispose() { }
    }
}
