using System.Xml;
using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> Checks that what is typed on the command line is understood. </summary>
    public class CommandLineTests
    {
        /// <summary> A full request keeps every option, and the input can be repeated. </summary>
        [Fact]
        public void Parse_FullRequest_ReadsEveryOption()
        {
            //  Type every option once and the input twice.
            ToolRequest request = CommandLine.Parse("generate --input a.csv --input b.csv --config v.json --out Assets/VO --srt --visemes --force --dry-run --locale el-GR --provider azure".Split(' '));

            //  Check each one.
            Assert.Equal(["a.csv", "b.csv"], request.Inputs);
            Assert.Equal(new ToolRequest
            {
                Command = ToolCommand.Generate, Inputs = request.Inputs, Config = "v.json", Out = "Assets/VO",
                Srt = true, Visemes = true, Force = true, DryRun = true, Locale = "el-GR", Provider = "azure",
            }, request);
        }

        /// <summary> Short requests are understood too. </summary>
        /// <param name="typed">What was typed.</param>
        /// <param name="expected">The expected command.</param>
        [Theory]
        [InlineData("", ToolCommand.Help)]
        [InlineData("generate --help", ToolCommand.Help)]
        [InlineData("--version", ToolCommand.Version)]
        [InlineData("voices", ToolCommand.Voices)]
        [InlineData("voices --locale el-GR", ToolCommand.Voices)]
        public void Parse_ShortRequest_FindsCommand(string typed, ToolCommand expected)
        {
            //  Check the command.
            Assert.Equal(expected, CommandLine.Parse(typed.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Command);
        }

        /// <summary> A mistake is explained instead of ignored. </summary>
        /// <param name="typed">What was typed.</param>
        /// <param name="expected">A part of the explanation.</param>
        [Theory]
        [InlineData("speak", "\"speak\"")]
        [InlineData("generate --out VO", "--input")]
        [InlineData("generate --input a.csv", "--out")]
        [InlineData("generate --input --out VO", "--input needs a value")]
        [InlineData("generate --input a.csv --out VO --subtitles", "\"--subtitles\"")]
        [InlineData("voices --srt", "\"--srt\"")]
        [InlineData("voices --provider siri", "\"siri\"")]
        public void Parse_Mistake_IsExplained(string typed, string expected)
        {
            //  Check that the explanation points at the mistake.
            Assert.Contains(expected, Assert.Throws<FormatException>(() => CommandLine.Parse(typed.Split(' '))).Message);
        }
    }

    /// <summary> Checks the list of voices that is shown on the screen. </summary>
    public class VoiceListTextTests
    {
        /// <summary> Only the asked language is listed, with its styles, and a short code covers every region. </summary>
        [Fact]
        public void Build_ListsVoicesOfLanguage()
        {
            //  List all the English voices of the stand-in.
            string text = VoiceListText.Build(new FakeProvider().Voices, "en");
            Assert.Equal(4, text.Split('\n').Length);
            Assert.Matches("en-US-JennyNeural +en-US  Female +styles: cheerful, sad", text);
            Assert.DoesNotContain("el-GR", text);
        }

        /// <summary> A language without voices is answered with the languages that have some. </summary>
        [Fact]
        public void Build_UnknownLanguage_NamesTheOthers()
        {
            //  Ask for a language the stand-in lacks.
            Assert.Equal("There is no voice for fi. The languages are: cy-GB, el-GR, en-GB, en-US.", VoiceListText.Build(new FakeProvider().Voices, "fi"));
        }
    }

    /// <summary> Checks the parts that Windows' own voices need: their instructions and the sound file around their samples. </summary>
    public class WindowsSpeechPartsTests
    {
        /// <summary> The instructions name the voice and settings, and special characters in the text do no harm. </summary>
        [Fact]
        public void Create_WrapsTextSafely()
        {
            //  Build the instructions and read them back.
            XmlDocument document = new();
            document.LoadXml(WindowsSsml.Create("Salt & <pepper>", new VoiceChoice("windows", "Microsoft Zira Desktop", "en-US", null, "+10%", "default")));

            //  Check the text and the settings around it.
            Assert.Equal("Salt & <pepper>", document.InnerText);
            Assert.Equal("en-US", document.DocumentElement!.GetAttribute("xml:lang"));
            XmlElement voice = (XmlElement)document.DocumentElement.FirstChild!;
            Assert.Equal("Microsoft Zira Desktop", voice.GetAttribute("name"));
            Assert.Equal("+10%", ((XmlElement)voice.FirstChild!).GetAttribute("rate"));
        }

        /// <summary> A sound file has the usual 44 bytes in front of its samples, with the right sizes in them. </summary>
        [Fact]
        public void WavFile_DescribesItsSamples()
        {
            //  Wrap one second of silence.
            byte[] wav = WavFile.Create(new byte[44100], 22050);

            //  Check the sizes, the speed and the length.
            Assert.Equal(44 + 44100, wav.Length);
            Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
            Assert.Equal(22050, BitConverter.ToInt32(wav, 24));
            Assert.Equal(44100, BitConverter.ToInt32(wav, 40));
            Assert.Equal(TimeSpan.FromSeconds(1), WavFile.GetDuration(44100, 22050));
        }
    }
}
