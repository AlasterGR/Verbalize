namespace Verbalize.Core.Dialogue
{
    /// <summary> One line of game dialogue, ready to be spoken. </summary>
    /// <param name="Id">The line's own name without Yarn's "line:" in front, for example "tutorial-tom-01".</param>
    /// <param name="Text">The words to speak, without the character's name or any markup.</param>
    /// <param name="Character">Who says the line, or null if the script does not say.</param>
    /// <param name="Locale">The language code from the script, for example "en" or "el-GR", or null if the script gives none.</param>
    /// <param name="HasGap">True if the game fills in part of the line while playing, so that part cannot be spoken ahead of time.</param>
    public sealed record DialogueLine(string Id, string Text, string? Character, string? Locale, bool HasGap = false);

    /// <summary> The dialogue lines found in a script file, and what was wrong with the rows that could not be used. </summary>
    /// <param name="Lines">The usable lines, in the order of the file.</param>
    /// <param name="Problems">Plain-language descriptions of the rows that were left out.</param>
    public sealed record ScriptReadResult(IReadOnlyList<DialogueLine> Lines, IReadOnlyList<string> Problems);
}
