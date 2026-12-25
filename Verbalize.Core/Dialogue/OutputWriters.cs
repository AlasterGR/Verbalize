namespace Verbalize.Core.Dialogue
{
    /// <summary> Makes one kind of file for a spoken line. </summary>
    public interface IOutputWriter
    {
        /// <summary> Finds where this kind of file goes. </summary>
        /// <param name="patterns">The patterns from the settings.</param>
        /// <returns>The pattern of this kind of file.</returns>
        string GetPattern(OutputPatterns patterns);

        /// <summary> Makes the file's contents. </summary>
        /// <param name="line">The line.</param>
        /// <param name="voice">How it was spoken.</param>
        /// <param name="visemeSet">The set the mouth shape numbers belong to.</param>
        /// <param name="spoken">The spoken line.</param>
        /// <returns>The contents.</returns>
        byte[] Create(DialogueLine line, VoiceChoice voice, string visemeSet, SpokenLine spoken);
    }

    /// <summary> Makes the sound file of a line. </summary>
    public sealed class AudioWriter : IOutputWriter
    {
        /// <summary> Finds where sounds go. </summary>
        /// <param name="patterns">The patterns from the settings.</param>
        /// <returns>The pattern for sounds.</returns>
        public string GetPattern(OutputPatterns patterns) => patterns.Audio;

        /// <summary> Gives the sound as the provider made it. </summary>
        /// <param name="line">Not used.</param>
        /// <param name="voice">Not used.</param>
        /// <param name="visemeSet">Not used.</param>
        /// <param name="spoken">The spoken line.</param>
        /// <returns>The contents of a WAV file.</returns>
        public byte[] Create(DialogueLine line, VoiceChoice voice, string visemeSet, SpokenLine spoken) => spoken.Wav;
    }
}
