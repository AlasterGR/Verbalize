using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Verbalize.Core.Dialogue
{
    /// <summary> What is remembered about a file the tool made. </summary>
    /// <param name="MadeFrom">A short code of the line's text and voice settings, which changes when any of them does.</param>
    /// <param name="Contents">A short code of the file's contents, which changes when someone replaces the file.</param>
    public sealed record ManifestFile(string MadeFrom, string Contents);

    /// <summary> How a file on disk compares with what the tool would make. </summary>
    public enum FileState
    {
        /// <summary> There is no such file. </summary>
        Missing,
        /// <summary> The tool made it from the same text and settings. </summary>
        Current,
        /// <summary> The tool made it from an older text or other settings. </summary>
        Outdated,
        /// <summary> Someone else made or changed it, for example a voice actor's recording. </summary>
        NotOurs,
    }

    /// <summary> Remembers what each file was made from, so the next run makes only what changed and never overwrites a replaced file. </summary>
    public sealed class GenerationManifest
    {
        /// <summary> The name of the file it is kept in, inside the output folder. </summary>
        public const string FileName = "verbalize-manifest.json";
        /// <summary> The layout of the file, for later versions of the tool. </summary>
        private const int LayoutVersion = 1;
        /// <summary> How the file is written: one value on each line, with letters of every language readable. </summary>
        private static readonly JsonSerializerOptions WriteOptions = new()
        {
            WriteIndented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary> The remembered files, by their path in the output folder. </summary>
        private readonly SortedDictionary<string, ManifestFile> files = new(StringComparer.Ordinal);

        /// <summary> The layout of the file on disk. </summary>
        /// <param name="Version">The layout's version.</param>
        /// <param name="Files">The remembered files.</param>
        private sealed record Layout(int Version, IReadOnlyDictionary<string, ManifestFile> Files);

        /// <summary> Reads what earlier runs remembered. </summary>
        /// <param name="outputFolder">The output folder.</param>
        /// <returns>The memory, which is empty when there was no earlier run.</returns>
        /// <exception cref="FormatException">The file is damaged or from a newer version.</exception>
        public static GenerationManifest Load(string outputFolder)
        {
            //  Start empty when there is no file yet.
            GenerationManifest manifest = new();
            string path = Path.Combine(outputFolder, FileName);
            if (!File.Exists(path)) { return manifest; }

            //  Read the file, and stop if it cannot be trusted, since guessing could overwrite someone's recordings.
            Layout? layout = null;
            try { layout = JsonSerializer.Deserialize<Layout>(File.ReadAllText(path), WriteOptions); }
            catch (JsonException) { }
            if (layout?.Files == null || layout.Version != LayoutVersion || layout.Files.Values.Any(file => file is null))
            {
                throw new FormatException($"The file {path} is damaged or comes from another version of the tool. Restore it, or delete it and run once with --force to make every line again.");
            }
            foreach ((string name, ManifestFile file) in layout.Files) { manifest.files[name] = file; }
            return manifest;
        }

        /// <summary> Saves the memory in the output folder. </summary>
        /// <param name="outputFolder">The output folder.</param>
        public void Save(string outputFolder)
        {
            //  Write a new file beside the old one and then swap them, so a stopped run never leaves half a file.
            string path = Path.Combine(outputFolder, FileName);
            File.WriteAllText(path + ".new", JsonSerializer.Serialize(new Layout(LayoutVersion, files), WriteOptions) + "\n");
            File.Move(path + ".new", path, overwrite: true);
        }

        /// <summary> Remembers a file that was just made. </summary>
        /// <param name="path">Its path in the output folder.</param>
        /// <param name="madeFrom">The code of the text and settings it was made from.</param>
        /// <param name="contents">Its contents.</param>
        public void Remember(string path, string madeFrom, byte[] contents)
        {
            //  Replace whatever was remembered before.
            files[path] = new ManifestFile(madeFrom, HashContents(path, contents));
        }

        /// <summary> Compares a file on disk with what the tool would make now. </summary>
        /// <param name="outputFolder">The output folder.</param>
        /// <param name="path">The file's path in it.</param>
        /// <param name="madeFrom">The code of the text and settings it would be made from.</param>
        /// <returns>How it compares.</returns>
        public FileState GetState(string outputFolder, string path, string madeFrom)
        {
            //  A file the tool does not know, or whose contents changed, belongs to someone else.
            string fullPath = Path.Combine(outputFolder, path);
            if (!File.Exists(fullPath)) { return FileState.Missing; }
            if (!files.TryGetValue(path, out ManifestFile? known) || known.Contents != HashContents(path, File.ReadAllBytes(fullPath))) { return FileState.NotOurs; }
            return known.MadeFrom == madeFrom ? FileState.Current : FileState.Outdated;
        }

        /// <summary> Makes a short code that changes whenever a line would sound different. </summary>
        /// <param name="text">The words to speak.</param>
        /// <param name="voice">How to speak them.</param>
        /// <returns>The code.</returns>
        public static string HashLine(string text, VoiceChoice voice)
        {
            //  Combine the text with every voice setting, kept apart so that no two combinations look the same.
            string[] parts = [text, voice.Provider, voice.VoiceName, voice.Locale, voice.Style ?? string.Empty, voice.Rate, voice.Pitch];
            return Hash(JsonSerializer.SerializeToUtf8Bytes(parts));
        }

        /// <summary> Makes a short code of a file's contents. </summary>
        /// <param name="path">The file's path, whose ending tells what it is.</param>
        /// <param name="contents">The contents.</param>
        /// <returns>The code.</returns>
        private static string HashContents(string path, byte[] contents)
        {
            //  Ignore the kind of line breaks in text files, since Git may change them.
            bool isText = path.EndsWith(".srt", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
            return Hash(isText ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(contents).Replace("\r", string.Empty)) : contents);
        }

        /// <summary> Makes a short code of some data. </summary>
        /// <param name="data">The data.</param>
        /// <returns>The first 32 characters of its SHA-256 code.</returns>
        private static string Hash(byte[] data)
        {
            //  Half of the code is plenty to tell files apart.
            return Convert.ToHexStringLower(SHA256.HashData(data))[..32];
        }
    }
}
