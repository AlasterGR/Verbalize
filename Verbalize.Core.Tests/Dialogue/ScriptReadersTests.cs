using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> Checks that dialogue lines are read correctly from Yarn Spinner's strings file and from a plain table. </summary>
    public class ScriptReadersTests
    {
        /// <summary> The first row of a real Yarn Spinner export. </summary>
        private const string YarnHeader = "language,id,text,file,node,lineNumber,lock,comment\n";

        /// <summary> A Yarn row gives the line's name without "line:", its language, its character and its words. </summary>
        [Fact]
        public void Read_YarnExport_ReadsEveryPart()
        {
            //  Read a row laid out like a real export.
            ScriptReadResult result = ScriptReaders.Read(YarnHeader + "de,line:0967160,NPC: Klar und deutlich.,Assets/Test.yarn,Start,8,5b494822,Line metadata: lastline\n");

            //  Check every part of the line.
            Assert.Equal([new DialogueLine("0967160", "Klar und deutlich.", "NPC", "de")], result.Lines);
            Assert.Empty(result.Problems);
        }

        /// <summary> A Yarn line without a name at its start has no character. </summary>
        [Fact]
        public void Read_YarnLineWithoutCharacter_HasNoCharacter()
        {
            //  Read a line that is only words.
            ScriptReadResult result = ScriptReaders.Read(YarnHeader + "en,line:a,Again!,Test.yarn,Start,11,bb5a3bc4,");

            //  Check that nobody is named.
            Assert.Equal([new DialogueLine("a", "Again!", null, "en")], result.Lines);
        }

        /// <summary> A plain table needs only names and texts. </summary>
        [Fact]
        public void Read_PlainTableWithTwoColumns_ReadsCharacterFromText()
        {
            //  Read the smallest accepted table.
            ScriptReadResult result = ScriptReaders.Read("id,text\r\nhello,Mara: Hello there\r\n");

            //  Check that the character came from the text and no language is given.
            Assert.Equal([new DialogueLine("hello", "Hello there", "Mara", null)], result.Lines);
        }

        /// <summary> With a character column, a colon in the text is part of the words. </summary>
        [Fact]
        public void Read_PlainTableWithCharacterColumn_LeavesColonInText()
        {
            //  Read a table that names the character and the language in columns, in another order and with capitals.
            ScriptReadResult result = ScriptReaders.Read("Locale,Character,ID,Text\nel-GR,Mara,l1,\"Ώρα: 12:30, πάμε\"\n");

            //  Check that the text is whole.
            Assert.Equal([new DialogueLine("l1", "Ώρα: 12:30, πάμε", "Mara", "el-GR")], result.Lines);
        }

        /// <summary> Quoted values may hold commas, quotes and line breaks. </summary>
        [Fact]
        public void Read_QuotedText_KeepsCommasAndQuotes()
        {
            //  Read a text with every special case in it.
            ScriptReadResult result = ScriptReaders.Read("\uFEFFid,text\na,\"Well, \"\"hello\"\"\nyou\"\nb,Bye\n");

            //  Check that the quotes were undone and the next row still reads correctly.
            Assert.Equal(["Well, \"hello\" you", "Bye"], result.Lines.Select(line => line.Text));
        }

        /// <summary> Tables saved with semicolons, as spreadsheets do in many European languages, are read too. </summary>
        [Fact]
        public void Read_SemicolonTable_IsAccepted()
        {
            //  Read a table separated by semicolons, with a comma in its text.
            ScriptReadResult result = ScriptReaders.Read("id;text\na;Yes, now\n");

            //  Check the whole text.
            Assert.Equal("Yes, now", Assert.Single(result.Lines).Text);
        }

        /// <summary> Rows without a name or without words are left out and explained, and the others are kept. </summary>
        [Fact]
        public void Read_UnusableRows_AreReported()
        {
            //  Read two bad rows, a blank one and a good one.
            ScriptReadResult result = ScriptReaders.Read("id,text\n,No name\n\nb,...\nc,Fine\n");

            //  Check that only the good one is kept and both problems are named.
            Assert.Equal("c", Assert.Single(result.Lines).Id);
            Assert.Equal(["Row at line 2: it has no id, so it was left out.", "b: it has no words to speak, so it was left out."], result.Problems);
        }

        /// <summary> A text with a comma but no quotes is left out and explained, instead of being cut at the comma. </summary>
        [Fact]
        public void Read_CommaWithoutQuotes_IsReported()
        {
            //  Read a row whose text was typed without quotes.
            ScriptReadResult result = ScriptReaders.Read("id,text\na,Come inside, quickly!\nb,Fine\n");
            Assert.Equal("b", Assert.Single(result.Lines).Id);
            Assert.Contains("Put a text with commas in quotes", Assert.Single(result.Problems));
        }

        /// <summary> A file without the needed columns, such as Yarn's metadata file, is refused with an explanation. </summary>
        /// <param name="content">The file's text.</param>
        [Theory]
        [InlineData("")]
        [InlineData("id,node,lineNumber,tags\nline:a,Start,3,happy\n")]
        public void Read_UnknownLayout_ExplainsWhatIsNeeded(string content)
        {
            //  Check that the message names the needed columns.
            FormatException exception = Assert.Throws<FormatException>(() => ScriptReaders.Read(content));
            Assert.Contains("\"id\" and \"text\"", exception.Message);
        }
    }

    /// <summary> Checks how a line is split into its character and its words. </summary>
    public class YarnLineTextTests
    {
        /// <summary> The character and words are found the way Yarn Spinner finds them, and markup is not spoken. </summary>
        /// <param name="line">The line as written.</param>
        /// <param name="character">The expected character.</param>
        /// <param name="text">The expected words.</param>
        [Theory]
        [InlineData("Mae: Wow!", "Mae", "Wow!")]
        [InlineData("Mae: Incredible: Wow!", "Mae", "Incredible: Wow!")]
        [InlineData("Mae\\: Wow!: Yes", "Mae: Wow!", "Yes")]
        [InlineData("[character name=\"Mae\"]Mae: [/character]Wow!", "Mae", "Wow!")]
        [InlineData("[character name=\"Mae\"]Wow!", "Mae", "Wow!")]
        [InlineData("Mae: [b]Wow[/b], [wave speed=2]you[/wave]!", "Mae", "Wow, you!")]
        [InlineData("It is 12\\:30.", null, "It is 12:30.")]
        [InlineData("Read \\[this\\]", null, "Read [this]")]
        [InlineData(": Hello", null, "Hello")]
        [InlineData("Hmm ...", null, "Hmm ...")]
        public void Parse_SplitsCharacterFromWords(string line, string? character, string text)
        {
            //  Split the line and compare both parts.
            SpokenText result = YarnLineText.Parse(line);
            Assert.Equal(new SpokenText(character, text, false), result);
        }

        /// <summary> A value the game fills in is left out of the speech and pointed out. </summary>
        [Fact]
        public void Parse_LineWithValue_LeavesGap()
        {
            //  Split a line with a value in it.
            SpokenText result = YarnLineText.Parse("Mae: You have {0} coins {1}.");

            //  Check the remaining words and the mark.
            Assert.Equal(new SpokenText("Mae", "You have coins.", true), result);
        }
    }
}
