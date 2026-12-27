namespace AgenTidy.Core;

/// <summary>One rule file on this PC and the agents that read it.</summary>
/// <param name="Path">Starts with "~" when the file is in the home folder.</param>
/// <param name="Agents">Several when a link makes one file serve more than one agent.</param>
public sealed record RuleFile(string Path, string Url, ToolSet Agents, string Content)
{
    public string Id => Path;

    /// <summary>Read again. Null when it is gone.</summary>
    public RuleFile? Current => TextFile.Read(Url) is { } file ? this with { Content = file.Text } : null;

    /// <summary>What may leave this PC: the text without keys and passwords.</summary>
    public string SafeContent => SecretRemover.Clean(Content);
}
