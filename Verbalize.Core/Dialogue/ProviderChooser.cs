namespace Verbalize.Core.Dialogue
{
    /// <summary> Which provider to use, or why none can be used. </summary>
    /// <param name="Provider">The provider's name, or null if none can be used.</param>
    /// <param name="Explanation">Why, and how to change it, in plain words.</param>
    public sealed record ProviderDecision(string? Provider, string Explanation);

    /// <summary> Decides which provider speaks the lines, so nothing has to be set up first. </summary>
    public static class ProviderChooser
    {
        /// <summary> The name that leaves the choice to the tool. </summary>
        public const string Auto = "auto";
        /// <summary> The name of Windows' own voices. </summary>
        public const string Windows = "windows";
        /// <summary> The name of Azure's voices. </summary>
        public const string Azure = "azure";

        /// <summary> Picks a provider: the one asked for, else Azure if a key is set, else Windows' own voices. </summary>
        /// <param name="requested">"auto", "windows" or "azure".</param>
        /// <param name="hasKey">True if an Azure key is set.</param>
        /// <param name="isWindows">True if the tool runs on Windows.</param>
        /// <returns>The provider and the reason, or no provider and what to do.</returns>
        public static ProviderDecision Choose(string requested, bool hasKey, bool isWindows)
        {
            //  Use Azure when it was asked for, or when a key is set and nothing else was asked for.
            const string setKey = "set the " + SpeechCredentialsResolver.KeyVariable + " environment variable to an Azure Speech key";
            bool auto = Is(requested, Auto);
            if (Is(requested, Azure) || (auto && hasKey))
            {
                return hasKey
                    ? new ProviderDecision(Azure, "Used Azure's voices, which count towards your Azure usage." + (isWindows ? " To use Windows' own free voices, add --provider windows." : string.Empty))
                    : new ProviderDecision(null, "Azure's voices need a key: " + setKey + ".");
            }

            //  Otherwise use Windows' own voices, which exist only there.
            return isWindows
                ? new ProviderDecision(Windows, "Used Windows' own voices, which are free but sound robotic. For natural voices, " + (hasKey ? "add --provider azure." : setKey + "."))
                : new ProviderDecision(null, (auto ? "This computer has no built-in voices the tool can use, so it needs Azure's: " : "Windows' own voices work only on Windows. To use Azure's, ") + setKey + ".");
        }

        /// <summary> Tells whether a name can be asked for. </summary>
        /// <param name="name">The name; capitals do not matter.</param>
        /// <returns>True for "auto" and every provider.</returns>
        public static bool IsKnownRequest(string name)
        {
            //  Accept the automatic choice and the real providers.
            return Is(name, Auto) || IsProvider(name);
        }

        /// <summary> Tells whether a name is a provider's. </summary>
        /// <param name="name">The name; capitals do not matter.</param>
        /// <returns>True if it is.</returns>
        public static bool IsProvider(string name)
        {
            //  Compare with each provider's name.
            return Is(name, Windows) || Is(name, Azure);
        }

        /// <summary> Explains which provider names exist. </summary>
        /// <param name="name">The name that is not one of them.</param>
        /// <returns>The message.</returns>
        public static string UnknownProvider(string name)
        {
            //  Name the wrong one and the right ones.
            return $"There is no voice provider called \"{name}\". Use auto, windows or azure.";
        }

        /// <summary> Compares two names regardless of capitals. </summary>
        /// <param name="first">One name.</param>
        /// <param name="second">The other name.</param>
        /// <returns>True if they are the same.</returns>
        private static bool Is(string first, string second)
        {
            //  Ignore capitals.
            return first.Equals(second, StringComparison.OrdinalIgnoreCase);
        }
    }
}
