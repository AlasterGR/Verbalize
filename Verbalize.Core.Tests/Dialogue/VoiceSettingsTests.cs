using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> Checks that the settings file is read, and that mistakes in it are explained. </summary>
    public class DialogueConfigTests
    {
        /// <summary> Without any settings, every default is in place. </summary>
        [Fact]
        public void Parse_EmptySettings_GivesDefaults()
        {
            //  Read an empty file and check the defaults.
            DialogueConfig config = DialogueConfig.Parse("{}");
            Assert.Equal("auto", config.Provider);
            Assert.Equal("en-US", config.Locale);
            Assert.Equal(new OutputPatterns(), config.Paths);
            Assert.Empty(config.Voices);
        }

        /// <summary> A full file with comments is read, and paths that are left out keep their default. </summary>
        [Fact]
        public void Parse_FullSettings_ReadsEveryPart()
        {
            //  Read a file that uses every setting.
            DialogueConfig config = DialogueConfig.Parse("""
                {
                  // Which voices to use.
                  "provider": "azure", "locale": "el-GR", "paths": { "audio": "VO/{character}/{id}.wav" },
                  "voices": [ { "character": "Mara", "locale": "en-US", "provider": "azure", "voice": "en-US-JennyNeural", "style": "sad", "rate": "+10%", "pitch": "-5%" }, ],
                }
                """);

            //  Check the values.
            Assert.Equal("azure", config.Provider);
            Assert.Equal("el-GR", config.Locale);
            Assert.Equal(new OutputPatterns { Audio = "VO/{character}/{id}.wav" }, config.Paths);
            Assert.Equal(new VoiceRule { Character = "Mara", Locale = "en-US", Provider = "azure", Voice = "en-US-JennyNeural", Style = "sad", Rate = "+10%", Pitch = "-5%" }, Assert.Single(config.Voices));
        }

        /// <summary> A mistake is explained with the part that is wrong. </summary>
        /// <param name="json">The settings file.</param>
        /// <param name="expected">A part of the explanation.</param>
        [Theory]
        [InlineData("{ \"voices\": [ { \"charcter\": \"Mara\" } ] }", "near line 1")]
        [InlineData("{ \"provider\": ", "could not be read")]
        [InlineData("{ \"provider\": \"kokoro\" }", "auto, windows or azure")]
        [InlineData("{ \"voices\": null }", "empty value")]
        [InlineData("{ \"voices\": [ { \"provider\": \"auto\" } ] }", "\"auto\"")]
        [InlineData("{ \"voices\": [ { \"rate\": \"10%\" } ] }", "The rate \"10%\"")]
        [InlineData("{ \"voices\": [ { \"pitch\": \"high\" } ] }", "The pitch \"high\"")]
        [InlineData("{ \"paths\": { \"audio\": \"{locale}.wav\" } }", "needs {id}")]
        public void Parse_Mistake_IsExplained(string json, string expected)
        {
            //  Check that the explanation points at the mistake.
            Assert.Contains(expected, Assert.Throws<FormatException>(() => DialogueConfig.Parse(json)).Message);
        }
    }

    /// <summary> Checks which provider is chosen when, and what the user is told. </summary>
    public class ProviderChooserTests
    {
        /// <summary> A key means Azure, no key means Windows' own voices, and a request beats both. </summary>
        /// <param name="requested">What was asked for.</param>
        /// <param name="hasKey">Whether a key is set.</param>
        /// <param name="isWindows">Whether the tool runs on Windows.</param>
        /// <param name="expected">The expected provider, or null for none.</param>
        /// <param name="explanation">A part of the explanation.</param>
        [Theory]
        [InlineData("auto", false, true, "windows", "VERBALIZE_SPEECH_KEY")]
        [InlineData("auto", true, true, "azure", "--provider windows")]
        [InlineData("auto", true, false, "azure", "Azure usage")]
        [InlineData("auto", false, false, null, "VERBALIZE_SPEECH_KEY")]
        [InlineData("Windows", true, true, "windows", "--provider azure")]
        [InlineData("windows", true, false, null, "only on Windows")]
        [InlineData("azure", false, true, null, "need a key")]
        public void Choose_PicksAndExplains(string requested, bool hasKey, bool isWindows, string? expected, string explanation)
        {
            //  Check the choice and its reason.
            ProviderDecision decision = ProviderChooser.Choose(requested, hasKey, isWindows);
            Assert.Equal(expected, decision.Provider);
            Assert.Contains(explanation, decision.Explanation);
        }
    }

    /// <summary> Checks which voice a line gets. </summary>
    public class VoicePickerTests
    {
        /// <summary> The stand-in provider. </summary>
        private static readonly FakeProvider Provider = new();

        /// <summary> Picks a voice for a line of the character Mara. </summary>
        /// <param name="locale">The line's language.</param>
        /// <param name="rules">The voice settings.</param>
        /// <returns>The voice or the problem.</returns>
        private static VoicePick PickForMara(string locale, params VoiceRule[] rules)
        {
            //  Use the stand-in's voices.
            return VoicePicker.Pick(new DialogueConfig { Voices = rules }, "Mara", locale, Provider, Provider.Voices);
        }

        /// <summary> Without settings, each language has a default voice, whichever way the script writes the language. </summary>
        /// <param name="locale">The line's language.</param>
        /// <param name="expected">The expected voice.</param>
        [Theory]
        [InlineData("en", "en-US-JennyNeural")]
        [InlineData("en_US", "en-US-JennyNeural")]
        [InlineData("en-GB", "en-GB-SoniaNeural")]
        [InlineData("en-AU", "en-US-JennyNeural")]
        [InlineData("el", "el-GR-AthinaNeural")]
        [InlineData("cy", "cy-GB-NiaNeural")]
        public void Pick_NoSettings_UsesDefaultOfLanguage(string locale, string expected)
        {
            //  Check the voice and that nothing else is changed.
            VoiceChoice? voice = PickForMara(locale).Voice;
            Assert.Equal(new VoiceChoice("azure", expected, expected[..5], null, "default", "default"), voice);
        }

        /// <summary> A language nobody speaks is a problem, not a wrong voice. </summary>
        [Fact]
        public void Pick_LanguageWithoutVoice_IsAProblem()
        {
            //  Ask for a language the stand-in lacks, from both kinds of provider.
            Assert.Contains("fi", PickForMara("fi").Problem);
            FakeProvider windows = new() { Name = "windows" };
            Assert.Contains("Windows has no voice for fi", VoicePicker.Pick(new DialogueConfig(), null, "fi", windows, windows.Voices).Problem);
        }

        /// <summary> The most particular setting wins, and settings that say different things add up. </summary>
        [Fact]
        public void Pick_SeveralSettings_ParticularOnesWin()
        {
            //  Give a setting for the character, one for the language, one for everyone, and one for somebody else.
            VoicePick pick = PickForMara("en",
                new VoiceRule { Character = "mara", Voice = "en-US-GuyNeural", Style = "sad" },
                new VoiceRule { Locale = "en", Voice = "en-GB-SoniaNeural", Pitch = "-5%" },
                new VoiceRule { Rate = "+10%", Pitch = "+20%" },
                new VoiceRule { Character = "Tom", Rate = "-50%" });

            //  Check where each part came from.
            Assert.Equal(new VoiceChoice("azure", "en-US-GuyNeural", "en-US", "sad", "+10%", "-5%"), pick.Voice);
        }

        /// <summary> A character's voice is not used for a language it does not speak, unless the setting names that language. </summary>
        [Fact]
        public void Pick_VoiceOfAnotherLanguage_IsUsedOnlyWhenAskedFor()
        {
            //  Use an English voice for a Greek line, first without and then with the language named.
            Assert.Equal("el-GR-AthinaNeural", PickForMara("el-GR", new VoiceRule { Character = "Mara", Voice = "en-US-GuyNeural" }).Voice?.VoiceName);
            Assert.Equal(new VoiceChoice("azure", "en-US-AvaMultilingualNeural", "el-GR", null, "default", "default"),
                PickForMara("el", new VoiceRule { Locale = "el", Voice = "en-US-AvaMultilingualNeural" }).Voice);
        }

        /// <summary> A voice or style that does not exist is explained. </summary>
        [Fact]
        public void Pick_UnknownVoiceOrStyle_IsAProblem()
        {
            //  Name a missing voice, a missing style, and a style on a voice without any.
            Assert.Contains("\"Zira\" is not one of the azure voices", PickForMara("en", new VoiceRule { Voice = "Zira" }).Problem);
            Assert.Contains("It has: cheerful, sad.", PickForMara("en", new VoiceRule { Style = "angry" }).Problem);
            Assert.Contains("It has no styles.", PickForMara("el", new VoiceRule { Style = "angry" }).Problem);
        }

        /// <summary> A setting for one provider is ignored by the other, and so are styles where none exist. </summary>
        [Fact]
        public void Pick_OtherProvider_IgnoresItsSettings()
        {
            //  Use Azure settings with a provider that stands in for Windows.
            FakeProvider windows = new() { Name = "windows", HasStyles = false, Voices = [new("Microsoft Zira Desktop", "en-US", "Female", [])] };
            DialogueConfig config = new() { Voices = [new VoiceRule { Provider = "azure", Voice = "en-US-GuyNeural" }, new VoiceRule { Style = "sad" }] };

            //  Check that the plain default is used.
            Assert.Equal(new VoiceChoice("windows", "Microsoft Zira Desktop", "en-US", null, "default", "default"), VoicePicker.Pick(config, null, "en", windows, windows.Voices).Voice);
        }
    }

    /// <summary> Checks the file names of the lines. </summary>
    public class OutputPathsTests
    {
        /// <summary> Every part of a pattern is filled in, and names that are not safe for files are changed. </summary>
        /// <param name="pattern">The pattern.</param>
        /// <param name="id">The line's name.</param>
        /// <param name="character">Who says it.</param>
        /// <param name="expected">The expected path.</param>
        [Theory]
        [InlineData("{locale}/{id}.wav", "tutorial-tom-01", "Tom", "en/tutorial-tom-01.wav")]
        [InlineData("VO\\{character}\\{locale}\\{id}.wav", "a", "Tom", "VO/Tom/en/a.wav")]
        [InlineData("{character}/{id}.wav", "a", null, "narrator/a.wav")]
        [InlineData("{locale}/{id}.wav", "../../a:b", "Tom", "en/.._.._a_b.wav")]
        [InlineData("{character}/{id}.wav", "a", "..", "_/a.wav")]
        [InlineData("{id}/{character}.wav", "{locale}", "Tom", "{locale}/Tom.wav")]
        public void Fill_MakesSafePath(string pattern, string id, string? character, string expected)
        {
            //  Fill in the pattern and compare.
            Assert.Equal(expected, OutputPaths.Fill(pattern, new DialogueLine(id, "Hi", character, null), "en"));
        }

        /// <summary> Patterns that would mix lines up or leave the output folder are refused. </summary>
        /// <param name="pattern">The pattern.</param>
        /// <param name="isFine">Whether it should be accepted.</param>
        [Theory]
        [InlineData("{locale}/{id}.wav", true)]
        [InlineData("Audio-{locale}/{character}_{id}.wav", true)]
        [InlineData("{locale}.wav", false)]
        [InlineData("{id}/{name}.wav", false)]
        [InlineData("../{id}.wav", false)]
        [InlineData("/{id}.wav", false)]
        [InlineData("C:/{id}.wav", false)]
        public void FindProblem_RefusesUnsafePatterns(string pattern, bool isFine)
        {
            //  Check whether a problem is found.
            Assert.Equal(isFine, OutputPaths.FindProblem(pattern) == null);
        }
    }
}
