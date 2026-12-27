namespace AgenTidy.Core;

/// <summary>One MCP server as it stands in a settings file.</summary>
/// <param name="Path">The settings file, starting with "~" when it is in the home folder.</param>
/// <param name="Command">The program it runs. Null for a server on the web.</param>
/// <param name="Project">The folder it is limited to. Null for one that works everywhere.</param>
/// <param name="Settings">Everything that is set for it, as JSON. May hold keys, so this never leaves the PC.</param>
public sealed record MCPServer(
    string Name, AITool Agent, string Path, string Url, string? Command = null, bool IsOn = true, string? Project = null, string Settings = "{}")
{
    /// <summary>The key of the project in Claude Code's own notes, which may be spelled in another way.</summary>
    public string? ProjectKey { get; init; }

    public JsonTable Table => Json.Table(Settings) ?? [];

    /// <summary>The whole command or address without keys, to show or to send.</summary>
    public string Runs => KeyStripper.ReplacingMarks(ServerEntry.Runs(new KeyStripper(Name).Strip(Table)), _ => SecretRemover.Placeholder);
}
