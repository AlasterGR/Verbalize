using System.Xml;

namespace Verbalize.Core.Dialogue
{
    /// <summary> The parts of speaking with Azure that need no connection: the instructions sent, and what its errors mean for a run. </summary>
    public static class AzureSpeechRules
    {
        /// <summary> The loudness to ask for, which is Azure's normal one. </summary>
        private const int NormalVolume = 100;

        /// <summary> Builds the speech instructions for a line. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <returns>The instructions as XML text.</returns>
        public static string CreateSsml(string text, VoiceChoice voice)
        {
            //  Build the same instructions as the Windows app.
            XmlDocument document = SsmlDocumentFactory.Create(text, new SsmlVoiceSettings(voice.Locale, voice.VoiceName, voice.Rate, voice.Pitch, NormalVolume, voice.Style ?? string.Empty));

            //  Take out the empty style when none was chosen, keeping the words.
            if (voice.Style == null)
            {
                XmlNode style = document.GetElementsByTagName("express-as", SsmlDocumentFactory.MicrosoftTtsNamespace)[0]!;
                style.ParentNode!.InnerText = text;
            }
            return document.OuterXml;
        }

        /// <summary> Decides how far one of Azure's errors reaches. </summary>
        /// <param name="errorCode">Azure's error code, such as "TooManyRequests".</param>
        /// <returns>Whether only this line failed, a wait may help, or every line would fail.</returns>
        public static SpeechFailure Classify(string errorCode)
        {
            //  A wrong key or a missing connection fails every line; a busy service only needs time.
            return errorCode switch
            {
                "AuthenticationFailure" or "Forbidden" or "ConnectionFailure" => SpeechFailure.EveryLine,
                "TooManyRequests" or "ServiceUnavailable" or "ServiceTimeout" => SpeechFailure.TryLater,
                _ => SpeechFailure.ThisLine,
            };
        }
    }
}
