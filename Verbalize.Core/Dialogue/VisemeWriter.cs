using System.Text.Encodings.Web;
using System.Text.Json;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Makes the lip-sync file of a line: which mouth shape comes when. </summary>
    public sealed class VisemeWriter : IOutputWriter
    {
        /// <summary> How the file is written: one value on each line, with letters of every language readable. </summary>
        private static readonly JsonSerializerOptions WriteOptions = new()
        {
            WriteIndented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary> One mouth shape in the file. </summary>
        /// <param name="OffsetMs">When it starts, in thousandths of a second.</param>
        /// <param name="VisemeId">Its number in the set.</param>
        private sealed record Entry(int OffsetMs, int VisemeId);

        /// <summary> The whole file. </summary>
        /// <param name="LineId">The line's name.</param>
        /// <param name="Provider">The provider that spoke it.</param>
        /// <param name="VisemeSet">The set the numbers belong to.</param>
        /// <param name="DurationMs">How long the sound is, in thousandths of a second.</param>
        /// <param name="Visemes">The mouth shapes in order.</param>
        private sealed record Layout(string LineId, string Provider, string VisemeSet, int DurationMs, IReadOnlyList<Entry> Visemes);

        /// <summary> Finds where lip-sync files go. </summary>
        /// <param name="patterns">The patterns from the settings.</param>
        /// <returns>The pattern for lip-sync files.</returns>
        public string GetPattern(OutputPatterns patterns) => patterns.Visemes;

        /// <summary> Makes the lip-sync file of a line. </summary>
        /// <param name="line">The line.</param>
        /// <param name="voice">How it was spoken.</param>
        /// <param name="visemeSet">The set the numbers belong to.</param>
        /// <param name="spoken">The spoken line.</param>
        /// <returns>The file's contents.</returns>
        public byte[] Create(DialogueLine line, VoiceChoice voice, string visemeSet, SpokenLine spoken)
        {
            //  Put the shapes in order of time, in whole thousandths of a second.
            List<Entry> entries = spoken.Visemes.OrderBy(viseme => viseme.Offset)
                .Select(viseme => new Entry((int)Math.Round(viseme.Offset.TotalMilliseconds), viseme.VisemeId)).ToList();
            return JsonSerializer.SerializeToUtf8Bytes(new Layout(line.Id, voice.Provider, visemeSet, (int)Math.Round(spoken.Duration.TotalMilliseconds), entries), WriteOptions);
        }
    }
}
