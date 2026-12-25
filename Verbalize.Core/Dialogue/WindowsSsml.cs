using System.Xml;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Builds the speech instructions that Windows' own voices understand, which are simpler than Azure's. </summary>
    public static class WindowsSsml
    {
        /// <summary> Wraps a text in its language, voice, speed and pitch. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <returns>The instructions as XML text.</returns>
        public static string Create(string text, VoiceChoice voice)
        {
            //  State the language of the speech.
            XmlDocument document = new();
            XmlElement speak = document.CreateElement("speak", SsmlDocumentFactory.SsmlNamespace);
            speak.SetAttribute("version", "1.0");
            speak.SetAttribute("xml:lang", voice.Locale);
            document.AppendChild(speak);

            //  Choose the voice.
            XmlElement voiceElement = document.CreateElement("voice", SsmlDocumentFactory.SsmlNamespace);
            voiceElement.SetAttribute("name", voice.VoiceName);
            speak.AppendChild(voiceElement);

            //  Set how fast and how high it speaks, and put the words inside.
            XmlElement prosody = document.CreateElement("prosody", SsmlDocumentFactory.SsmlNamespace);
            prosody.SetAttribute("rate", voice.Rate);
            prosody.SetAttribute("pitch", voice.Pitch);
            prosody.InnerText = text;
            voiceElement.AppendChild(prosody);
            return document.OuterXml;
        }
    }
}
