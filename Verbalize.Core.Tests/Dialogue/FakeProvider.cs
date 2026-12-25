using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> A stand-in for a real voice provider, so tests need neither a key nor Windows' voices. </summary>
    internal sealed class FakeProvider : ISpeechProvider
    {
        /// <summary> The name it goes by. </summary>
        public string Name { get; init; } = "azure";
        /// <summary> The set of its mouth shape numbers. </summary>
        public string VisemeSet => "test";
        /// <summary> Whether its voices can have styles. </summary>
        public bool HasStyles { get; init; } = true;
        /// <summary> The voices it offers. </summary>
        public IReadOnlyList<ProviderVoice> Voices { get; init; } =
        [
            new("en-US-AvaMultilingualNeural", "en-US", "Female", []),
            new("en-US-GuyNeural", "en-US", "Male", ["sad"]),
            new("en-US-JennyNeural", "en-US", "Female", ["cheerful", "sad"]),
            new("en-GB-SoniaNeural", "en-GB", "Female", []),
            new("el-GR-AthinaNeural", "el-GR", "Female", []),
            new("cy-GB-NiaNeural", "cy-GB", "Female", []),
        ];
        /// <summary> The texts it was asked to speak, in order. </summary>
        public List<string> Spoken { get; } = new();
        /// <summary> What happens before a text is spoken, such as a failure. </summary>
        public Action<string>? BeforeSpeaking { get; init; }

        /// <summary> Lists the voices. </summary>
        /// <param name="cancellation">Not used.</param>
        /// <returns>The voices.</returns>
        public Task<IReadOnlyList<ProviderVoice>> GetVoicesAsync(CancellationToken cancellation)
        {
            //  Return the prepared list.
            return Task.FromResult(Voices);
        }

        /// <summary> Pretends to speak, giving a sound made of the text and voice. </summary>
        /// <param name="text">The words.</param>
        /// <param name="voice">How to speak them.</param>
        /// <param name="cancellation">Not used.</param>
        /// <returns>The spoken line, one second long with one word and one mouth shape.</returns>
        public Task<SpokenLine> SpeakAsync(string text, VoiceChoice voice, CancellationToken cancellation)
        {
            //  Note the text, then fail or answer.
            Spoken.Add(text);
            BeforeSpeaking?.Invoke(text);
            byte[] sound = System.Text.Encoding.UTF8.GetBytes(voice + text);
            return Task.FromResult(new SpokenLine(sound, TimeSpan.FromSeconds(1), [new WordTiming(text, TimeSpan.Zero, null)], [new VisemeTiming(TimeSpan.Zero, 0)]));
        }

        /// <summary> Has nothing to clean up. </summary>
        public void Dispose() { }
    }
}
