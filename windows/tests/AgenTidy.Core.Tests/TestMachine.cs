namespace AgenTidy.Core.Tests;

/// <summary>A PC with only what a test puts there.</summary>
public sealed class TestMachine : IMachine
{
    public IReadOnlyList<string> SearchFolders { get; init; } = [];
    public IReadOnlyList<string> ProgramEndings { get; init; } = [".com", ".exe", ".bat", ".cmd"];
    public string? ProgramFiles { get; init; }
    public string? ProgramData { get; init; }
    public string? Documents { get; init; }
    public string? ClaudePolicy { get; init; }
    public HashSet<string> Packages { get; init; } = [];
    public bool HasPackage(string family) => Packages.Contains(family);
    public InstalledApp? App(string key) => null;
    public bool IsBuiltIn(string root) => true;
}
