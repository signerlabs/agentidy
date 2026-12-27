namespace AgenTidy.Core;

/// <summary>One rule set, skill, MCP server or plugin and the tools that use it.</summary>
public sealed record SetupItem(string Id, string Name, AssetKind Kind, string Location, IReadOnlyList<AITool> Supported, ToolSet Enabled);
