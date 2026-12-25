using System.Globalization;
using System.Text;

namespace Verbalize.Core.Dialogue
{
    /// <summary> A piece of text shown on the screen for a time. </summary>
    /// <param name="Start">When it appears.</param>
    /// <param name="End">When it disappears.</param>
    /// <param name="Text">The text.</param>
    public sealed record Caption(TimeSpan Start, TimeSpan End, string Text);

    /// <summary> Makes the captions of a line as an SRT file, timed by the words in the sound. </summary>
    public sealed class SrtWriter : IOutputWriter
    {
        /// <summary> How many characters fit comfortably on one row of the screen. </summary>
        private const int RowLength = 42;
        /// <summary> The most characters in one caption, which is two rows. </summary>
        private const int CaptionLength = RowLength * 2;
        /// <summary> The marks that end a sentence. </summary>
        private const string SentenceEnds = ".!?…。！？";

        /// <summary> Finds where captions go. </summary>
        /// <param name="patterns">The patterns from the settings.</param>
        /// <returns>The pattern for captions.</returns>
        public string GetPattern(OutputPatterns patterns) => patterns.Captions;

        /// <summary> Makes the SRT file of a line. </summary>
        /// <param name="line">The line.</param>
        /// <param name="voice">Not used.</param>
        /// <param name="visemeSet">Not used.</param>
        /// <param name="spoken">The spoken line.</param>
        /// <returns>The file's contents.</returns>
        public byte[] Create(DialogueLine line, VoiceChoice voice, string visemeSet, SpokenLine spoken)
        {
            //  Number the captions, and give each its times and text.
            StringBuilder text = new();
            int number = 0;
            foreach (Caption caption in Split(line.Text, spoken))
            {
                text.Append(CultureInfo.InvariantCulture, $"{++number}\n{FormatTime(caption.Start)} --> {FormatTime(caption.End)}\n{Wrap(caption.Text)}\n\n");
            }
            return Encoding.UTF8.GetBytes(text.ToString());
        }

        /// <summary> Splits a line into captions that fit on the screen, each shown while its words are spoken. </summary>
        /// <param name="text">The line's words, whose punctuation the captions keep.</param>
        /// <param name="spoken">The spoken line, with the time of each word.</param>
        /// <returns>The captions in order.</returns>
        public static IReadOnlyList<Caption> Split(string text, SpokenLine spoken)
        {
            //  Find each spoken word in the text, going forward; skip one that was said differently from how it is written.
            List<(int Position, WordTiming Word)> found = new();
            int searchFrom = 0;
            foreach (WordTiming word in spoken.Words.Where(word => word.Text.Length > 0))
            {
                int position = text.IndexOf(word.Text, searchFrom, StringComparison.OrdinalIgnoreCase);
                if (position < 0) { continue; }
                found.Add((position, word));
                searchFrom = position + word.Text.Length;
            }

            //  Show the whole text for the whole sound when no word has a time.
            if (found.Count == 0) { return [new Caption(TimeSpan.Zero, spoken.Duration, text)]; }

            List<Caption> captions = new();
            int captionStart = 0;
            TimeSpan startTime = found[0].Word.Start;
            for (int index = 0; index < found.Count; index++)
            {
                //  Go on until the last word, the end of a sentence that is long enough, or a next word that would not fit.
                bool isLast = index == found.Count - 1;
                int pieceEnd = isLast ? text.Length : found[index + 1].Position;
                int nextEnd = index + 2 < found.Count ? found[index + 2].Position : text.Length;
                string caption = text[captionStart..pieceEnd].Trim();
                bool endsSentence = SentenceEnds.Contains(caption.TrimEnd('"', '\'', '»', '”', '’', ')')[^1]);
                bool nextFits = text[captionStart..nextEnd].Trim().Length <= CaptionLength;
                if (!isLast && nextFits && !(endsSentence && caption.Length >= RowLength / 2)) { continue; }

                //  End with the last word, or with the next one's start when the provider does not say when a word ends.
                TimeSpan end = found[index].Word.End ?? (isLast ? spoken.Duration : found[index + 1].Word.Start);
                captions.Add(new Caption(startTime, end, caption));

                //  Start the next caption at the next word.
                if (!isLast)
                {
                    captionStart = pieceEnd;
                    startTime = found[index + 1].Word.Start;
                }
            }
            return captions;
        }

        /// <summary> Splits a long caption into two rows at the space nearest to its middle. </summary>
        /// <param name="text">The caption.</param>
        /// <returns>The caption with at most one line break.</returns>
        private static string Wrap(string text)
        {
            //  Leave a short caption, or one without spaces, on one row.
            if (text.Length <= RowLength) { return text; }
            int space = Enumerable.Range(0, text.Length).Where(index => text[index] == ' ').DefaultIfEmpty(-1).MinBy(index => Math.Abs(index - (text.Length / 2)));
            return space < 0 ? text : text[..space] + "\n" + text[(space + 1)..];
        }

        /// <summary> Writes a time the way SRT files do. </summary>
        /// <param name="time">The time.</param>
        /// <returns>For example "00:00:01,250".</returns>
        private static string FormatTime(TimeSpan time)
        {
            //  Write hours, minutes, seconds and thousandths, with a comma before the last.
            return time.ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);
        }
    }
}
