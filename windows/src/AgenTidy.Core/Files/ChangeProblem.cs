namespace AgenTidy.Core;

/// <summary>Why a change could not be made or taken back. The files are then as they were.</summary>
public abstract record ChangeProblem
{
    private ChangeProblem() { }

    /// <summary>The lines to change are no longer in the file.</summary>
    public sealed record FileChanged(string Url) : ChangeProblem;
    public sealed record NotWritable(string Url) : ChangeProblem;
    /// <summary>Windows only lets some users make a link to a file.</summary>
    public sealed record CannotLink(string Url) : ChangeProblem;
    /// <summary>Without a saved original nothing is changed.</summary>
    public sealed record NoBackup : ChangeProblem;
    /// <summary>`Copy` is the original that was kept.</summary>
    public sealed record CannotUndo(string Url, string? Copy) : ChangeProblem;
    /// <summary>Of several fixes, some could not be made.</summary>
    public sealed record SomeLeft(int Left, int All, ChangeProblem Because) : ChangeProblem;

    public string Title => this switch
    {
        FileChanged problem => $"{Paths.Name(problem.Url)} wasn’t changed",
        NotWritable problem => $"{Paths.Name(problem.Url)} wasn’t changed",
        CannotLink problem => $"{Paths.Name(problem.Url)} wasn’t linked",
        CannotUndo problem => $"{Paths.Name(problem.Url)} can’t be put back here",
        SomeLeft problem when problem.Left < problem.All => $"{problem.Left} of {problem.All} fixes {(problem.Left == 1 ? "wasn’t" : "weren’t")} made",
        _ => "Nothing was changed"
    };

    public string Message => this switch
    {
        FileChanged => "It’s different from what the scan saw. Scan again to get a fix that fits.",
        NotWritable problem => $"AgenTidy can’t write to {Paths.Name(problem.Url)}. It may be read-only, or open in another app.",
        CannotLink => "Windows only allows links to files when Developer Mode is on. Turn it on in Windows Settings and try again.",
        CannotUndo { Copy: null } => "It has changed again since then.",
        CannotUndo => "The same lines have changed again since then. The original is still saved.",
        SomeLeft { Because: FileChanged reason } => $"{Paths.Name(reason.Url)} isn’t what the scan saw anymore. Scan again to get fixes that fit.",
        SomeLeft problem => problem.Because.Message,
        _ => "AgenTidy couldn’t save a copy of the original first, so it left everything as it was."
    };
}

public sealed class ChangeException(ChangeProblem problem) : Exception(problem.Message)
{
    public ChangeProblem Problem { get; } = problem;
}
