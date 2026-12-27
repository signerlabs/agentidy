namespace AgenTidy.Core;

/// <summary>What there is on this PC outside of the home folder. Only looks, and never starts anything.</summary>
public interface IMachine
{
    /// <summary>Where Windows looks for programs, in order.</summary>
    IReadOnlyList<string> SearchFolders { get; }
    /// <summary>What a program can end in, such as ".exe".</summary>
    IReadOnlyList<string> ProgramEndings { get; }
    /// <summary>Such as "C:\Program Files". Null when nothing outside the home folder counts.</summary>
    string? ProgramFiles { get; }
    string? ProgramData { get; }
    /// <summary>The user's documents, which OneDrive may have moved.</summary>
    string? Documents { get; }
    /// <summary>What an administrator set for Claude Code in the registry, as JSON.</summary>
    string? ClaudePolicy { get; }

    bool HasPackage(string family);
    /// <summary>What the list of installed apps says about the first one whose key starts like this. Null when it isn't there.</summary>
    InstalledApp? App(string key);
    /// <summary>True for a drive that is built in. False for one that can be unplugged, and for another computer.</summary>
    bool IsBuiltIn(string root);
}

public sealed record InstalledApp(string? Version);
