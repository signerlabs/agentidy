namespace AgenTidy.Core;

/// <summary>The original text behind a finding.</summary>
public sealed record Evidence(string Path, string Quote, AITool? Tool = null, int? Line = null)
{
    public string Id => $"{Path}:{Line ?? 0}:{Quote}";

    public string Location => Line is { } line ? $"{Path}, line {line}" : Path;
}
