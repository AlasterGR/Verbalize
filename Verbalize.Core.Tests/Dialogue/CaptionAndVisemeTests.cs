using System.Text;
using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> Checks the captions: their times, their layout, and where long lines are split. </summary>
    public class SrtWriterTests
    {
        /// <summary> Speaks a text at a steady pace: each word lasts 400 milliseconds, with 100 between two words. </summary>
        /// <param name="text">The text.</param>
        /// <param name="withEnds">Whether the provider says when a word ends.</param>
        /// <returns>The spoken line.</returns>
        private static SpokenLine Speak(string text, bool withEnds = true)
        {
            //  Give every word its times, without the punctuation around it.
            List<WordTiming> words = text.Split(' ').Select((word, index) => new WordTiming(word.Trim('.', ',', '!', '?', '"'),
                TimeSpan.FromMilliseconds(index * 500), withEnds ? TimeSpan.FromMilliseconds((index * 500) + 400) : null)).ToList();
            return new SpokenLine([], TimeSpan.FromMilliseconds((words.Count * 500) + 250), words, []);
        }

        /// <summary> Makes the SRT text of a line spoken at a steady pace. </summary>
        /// <param name="text">The line's words.</param>
        /// <param name="spoken">The spoken line.</param>
        /// <returns>The file's text.</returns>
        private static string Write(string text, SpokenLine spoken)
        {
            //  Only the words and times matter for captions.
            return Encoding.UTF8.GetString(new SrtWriter().Create(new DialogueLine("a", text, null, null), new VoiceChoice("azure", "v", "en-US", null, "default", "default"), "azure", spoken));
        }

        /// <summary> A short line is one caption that keeps its punctuation and ends with its last word. </summary>
        [Fact]
        public void Create_ShortLine_IsOneCaption()
        {
            //  Compare the whole file.
            Assert.Equal("1\n00:00:00,000 --> 00:00:01,400\n\"Ah. Hello, you!\"\n\n", Write("\"Ah. Hello, you!\"", Speak("\"Ah. Hello, you!\"")));
        }

        /// <summary> When a word's end is not known, the caption lasts until the next one starts or the sound ends. </summary>
        [Fact]
        public void Create_WithoutWordEnds_LastsUntilNextCaption()
        {
            //  Speak two sentences that are long enough to stand alone.
            const string text = "The storm held us back. We lost a day.";
            Assert.Equal("1\n00:00:00,000 --> 00:00:02,500\nThe storm held us back.\n\n2\n00:00:02,500 --> 00:00:04,750\nWe lost a day.\n\n", Write(text, Speak(text, withEnds: false)));
        }

        /// <summary> A long sentence is split between words, and no caption is longer than two rows. </summary>
        [Fact]
        public void Split_LongSentence_FitsOnScreen()
        {
            //  Split a sentence of forty words.
            string text = string.Join(' ', Enumerable.Range(1, 40).Select(number => $"word{number}")) + ".";
            IReadOnlyList<Caption> captions = SrtWriter.Split(text, Speak(text));

            //  Check the length, that no word is lost, and that no caption overlaps the next.
            Assert.All(captions, caption => Assert.InRange(caption.Text.Length, 1, 84));
            Assert.Equal(text, string.Join(' ', captions.Select(caption => caption.Text)));
            Assert.All(captions.Zip(captions.Skip(1)), pair => Assert.True(pair.First.End <= pair.Second.Start));
        }

        /// <summary> A caption longer than one row is broken in the middle. </summary>
        [Fact]
        public void Create_LongCaption_HasTwoRows()
        {
            //  Write a sentence of more than 42 characters.
            const string text = "We lost a day, maybe two, but everyone is safe.";
            Assert.Contains("\nWe lost a day, maybe two,\nbut everyone is safe.\n", Write(text, Speak(text)));
        }

        /// <summary> A word that is said differently from how it is written does not break the captions. </summary>
        [Fact]
        public void Split_WordSpokenDifferently_KeepsText()
        {
            //  Say a number as words that are not in the text.
            SpokenLine spoken = new([], TimeSpan.FromSeconds(3), [new("You", TimeSpan.Zero, null), new("forty", TimeSpan.FromSeconds(1), null), new("coins", TimeSpan.FromSeconds(2), null)], []);
            Assert.Equal([new Caption(TimeSpan.Zero, TimeSpan.FromSeconds(3), "You owe 40 coins")], SrtWriter.Split("You owe 40 coins", spoken));
        }

        /// <summary> Without any word times, the whole line is shown for the whole sound. </summary>
        [Fact]
        public void Split_NoWords_ShowsEverything()
        {
            //  Use a sound without words.
            SpokenLine spoken = new([], TimeSpan.FromSeconds(2), [], []);
            Assert.Equal([new Caption(TimeSpan.Zero, TimeSpan.FromSeconds(2), "你好")], SrtWriter.Split("你好", spoken));
        }
    }

    /// <summary> Checks the layout of the lip-sync file, which the Unity sample script reads. </summary>
    public class VisemeWriterTests
    {
        /// <summary> The file names the line, the provider and its set, and lists the shapes in order. </summary>
        [Fact]
        public void Create_WritesExpectedLayout()
        {
            //  Write two shapes that arrive in the wrong order.
            SpokenLine spoken = new([], TimeSpan.FromMilliseconds(900), [], [new(TimeSpan.FromMilliseconds(50.4), 20), new(TimeSpan.Zero, 0)]);
            byte[] file = new VisemeWriter().Create(new DialogueLine("mara-01", "Go", "Mara", "en"), new VoiceChoice("azure", "v", "en-US", null, "default", "default"), "azure", spoken);

            //  Compare the whole file, ignoring spaces and line breaks.
            string json = string.Concat(Encoding.UTF8.GetString(file).Where(character => !char.IsWhiteSpace(character)));
            Assert.Equal("{\"lineId\":\"mara-01\",\"provider\":\"azure\",\"visemeSet\":\"azure\",\"durationMs\":900,\"visemes\":[{\"offsetMs\":0,\"visemeId\":0},{\"offsetMs\":50,\"visemeId\":20}]}", json);
        }
    }
}
