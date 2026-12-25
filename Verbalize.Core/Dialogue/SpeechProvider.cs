namespace Verbalize.Core.Dialogue
{
    /// <summary> A voice that a provider offers. </summary>
    /// <param name="Name">The name the provider knows it by, for example "en-US-JennyNeural".</param>
    /// <param name="Locale">The language it speaks, for example "en-US".</param>
    /// <param name="Gender">The voice's gender, for example "Female".</param>
    /// <param name="Styles">The speaking styles it knows, such as "cheerful", or none.</param>
    public sealed record ProviderVoice(string Name, string Locale, string Gender, IReadOnlyList<string> Styles);

    /// <summary> Everything that decides how a line sounds. </summary>
    /// <param name="Provider">The provider that speaks it, for example "azure".</param>
    /// <param name="VoiceName">The voice's name.</param>
    /// <param name="Locale">The language to speak, for example "en-US".</param>
    /// <param name="Style">The speaking style, or null for the voice's normal one.</param>
    /// <param name="Rate">How fast to speak, for example "default" or "+10%".</param>
    /// <param name="Pitch">How high to speak, for example "default" or "-5%".</param>
    public sealed record VoiceChoice(string Provider, string VoiceName, string Locale, string? Style, string Rate, string Pitch);

    /// <summary> When a word starts and ends in the sound. </summary>
    /// <param name="Text">The word.</param>
    /// <param name="Start">When it starts.</param>
    /// <param name="End">When it ends, or null if the provider does not say.</param>
    public sealed record WordTiming(string Text, TimeSpan Start, TimeSpan? End);

    /// <summary> When the mouth takes a new shape in the sound. </summary>
    /// <param name="Offset">When the shape starts.</param>
    /// <param name="VisemeId">The number of the mouth shape in the provider's set.</param>
    public sealed record VisemeTiming(TimeSpan Offset, int VisemeId);

    /// <summary> A line after it was spoken: its sound, and when each word and mouth shape comes. </summary>
    /// <param name="Wav">The sound as the contents of a WAV file.</param>
    /// <param name="Duration">How long the sound is.</param>
    /// <param name="Words">The words with their times.</param>
    /// <param name="Visemes">The mouth shapes with their times.</param>
    public sealed record SpokenLine(byte[] Wav, TimeSpan Duration, IReadOnlyList<WordTiming> Words, IReadOnlyList<VisemeTiming> Visemes);

    /// <summary> Something that can turn text into speech, such as Windows' own voices or Azure. </summary>
    public interface ISpeechProvider : IDisposable
    {
        /// <summary> The short name used in settings and files, for example "windows". </summary>
        string Name { get; }

        /// <summary> The name of the set its mouth shape numbers belong to. </summary>
        string VisemeSet { get; }

        /// <summary> True if its voices can have speaking styles. </summary>
        bool HasStyles { get; }

        /// <summary> Lists the voices it offers. </summary>
        /// <param name="cancellation">Stops the work early.</param>
        /// <returns>The voices.</returns>
        /// <exception cref="SpeechProviderException">The voices could not be listed.</exception>
        Task<IReadOnlyList<ProviderVoice>> GetVoicesAsync(CancellationToken cancellation);

        /// <summary> Speaks a text. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <param name="cancellation">Stops the work early.</param>
        /// <returns>The spoken line.</returns>
        /// <exception cref="SpeechProviderException">The text could not be spoken.</exception>
        Task<SpokenLine> SpeakAsync(string text, VoiceChoice voice, CancellationToken cancellation);
    }

    /// <summary> How far a failure reaches. </summary>
    public enum SpeechFailure
    {
        /// <summary> Only this line failed; the next one may work. </summary>
        ThisLine,
        /// <summary> The provider is busy; the same line may work after a wait. </summary>
        TryLater,
        /// <summary> Every line would fail in the same way, for example because the key is wrong. </summary>
        EveryLine,
    }

    /// <summary> Says in plain words why a provider could not speak. </summary>
    /// <param name="message">What happened and what to do about it.</param>
    /// <param name="failure">How far the failure reaches.</param>
    public sealed class SpeechProviderException(string message, SpeechFailure failure) : Exception(message)
    {
        /// <summary> How far the failure reaches. </summary>
        public SpeechFailure Failure { get; } = failure;
    }
}
