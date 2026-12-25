using System.Text;

namespace Verbalize.Core.Dialogue
{
    /// <summary> Builds WAV files from plain sound samples: one channel, 16 bits for each sample. </summary>
    public static class WavFile
    {
        /// <summary> How many bytes one sample takes. </summary>
        private const int BytesPerSample = 2;

        /// <summary> Puts sound samples into the contents of a WAV file. </summary>
        /// <param name="samples">The samples.</param>
        /// <param name="samplesPerSecond">How many samples make one second.</param>
        /// <returns>The file's contents.</returns>
        public static byte[] Create(byte[] samples, int samplesPerSecond)
        {
            //  Start with the file's kind and size.
            using MemoryStream file = new();
            using BinaryWriter writer = new(file, Encoding.ASCII);
            writer.Write("RIFF"u8);
            writer.Write(36 + samples.Length);
            writer.Write("WAVE"u8);

            //  Describe the sound: plain samples, one channel, its speed and its sample size.
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(samplesPerSecond);
            writer.Write(samplesPerSecond * BytesPerSample);
            writer.Write((short)BytesPerSample);
            writer.Write((short)(BytesPerSample * 8));

            //  End with the sound itself.
            writer.Write("data"u8);
            writer.Write(samples.Length);
            writer.Write(samples);
            writer.Flush();
            return file.ToArray();
        }

        /// <summary> Works out how long some sound lasts. </summary>
        /// <param name="sampleBytes">The size of the samples in bytes.</param>
        /// <param name="samplesPerSecond">How many samples make one second.</param>
        /// <returns>The length.</returns>
        public static TimeSpan GetDuration(int sampleBytes, int samplesPerSecond)
        {
            //  Divide the number of samples by the speed.
            return TimeSpan.FromSeconds((double)sampleBytes / BytesPerSample / samplesPerSecond);
        }
    }
}
