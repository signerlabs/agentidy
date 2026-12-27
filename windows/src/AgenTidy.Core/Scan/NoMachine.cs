namespace AgenTidy.Core;

/// <summary>Used with `-atHome`: only what comes with every Windows, and nothing the real user installed.</summary>
public sealed class NoMachine : IMachine
{
    internal static readonly IReadOnlyList<string> UsualEndings = [".com", ".exe", ".bat", ".cmd"];

    public IReadOnlyList<string> SearchFolders => [Environment.SystemDirectory];
    public IReadOnlyList<string> ProgramEndings => UsualEndings;
    public string? ProgramFiles => null;
    public string? ProgramData => null;
    public string? Documents => null;
    public string? ClaudePolicy => null;
    public bool HasPackage(string family) => false;
    public InstalledApp? App(string key) => null;
    public bool IsBuiltIn(string root) => false;
}
