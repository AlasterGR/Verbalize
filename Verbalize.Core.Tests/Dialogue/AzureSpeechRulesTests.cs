using System.Xml;
using Verbalize.Core.Dialogue;

namespace Verbalize.Core.Tests.Dialogue
{
    /// <summary> Checks the parts of speaking with Azure that need no key. </summary>
    public class AzureSpeechRulesTests
    {
        /// <summary> A chosen style is part of the instructions, and without one there is no empty style around the words. </summary>
        /// <param name="style">The style, or null for none.</param>
        /// <param name="expectedStyles">How many style parts to expect.</param>
        [Theory]
        [InlineData("cheerful", 1)]
        [InlineData(null, 0)]
        public void CreateSsml_HasStyleOnlyWhenChosen(string? style, int expectedStyles)
        {
            //  Build the instructions and read them back.
            XmlDocument document = new();
            document.LoadXml(AzureSpeechRules.CreateSsml("Salt & <pepper>", new VoiceChoice("azure", "en-US-JennyNeural", "en-US", style, "+10%", "-5%")));

            //  Check the words, the style and the speed.
            Assert.Equal("Salt & <pepper>", document.InnerText);
            Assert.Equal(expectedStyles, document.GetElementsByTagName("express-as", SsmlDocumentFactory.MicrosoftTtsNamespace).Count);
            Assert.Contains("rate=\"+10%\" pitch=\"-5%\"", document.OuterXml);
        }

        /// <summary> A wrong key stops the run, a busy service is given time, and a bad line fails alone. </summary>
        /// <param name="errorCode">Azure's error code.</param>
        /// <param name="expected">How far it should reach.</param>
        [Theory]
        [InlineData("AuthenticationFailure", SpeechFailure.EveryLine)]
        [InlineData("ConnectionFailure", SpeechFailure.EveryLine)]
        [InlineData("TooManyRequests", SpeechFailure.TryLater)]
        [InlineData("BadRequest", SpeechFailure.ThisLine)]
        public void Classify_KnowsHowFarAnErrorReaches(string errorCode, SpeechFailure expected)
        {
            //  Compare the answer.
            Assert.Equal(expected, AzureSpeechRules.Classify(errorCode));
        }
    }
}
