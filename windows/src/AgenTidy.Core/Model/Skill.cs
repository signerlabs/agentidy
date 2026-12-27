namespace AgenTidy.Core;

/// <summary>One skill folder on this PC and the agents that load it.</summary>
/// <param name="Path">Starts with "~" when the folder is in the home folder.</param>
/// <param name="Url">The real folder, where several places link to it.</param>
public sealed record Skill(string Name, string Path, string Url, ToolSet Agents)
{
    /// <summary>Every place that leads to it, and the agents that look there. One of them is `Path`.</summary>
    public IReadOnlyDictionary<string, ToolSet> Places { get; init; } = new Dictionary<string, ToolSet>();
    /// <summary>The project folder it is for. Null for one that works everywhere.</summary>
    public string? Project { get; init; }
    /// <summary>What the agents see of it before they open it.</summary>
    public FrontMatter FrontMatter { get; init; } = new("");
}
