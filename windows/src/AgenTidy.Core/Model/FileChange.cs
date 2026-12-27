namespace AgenTidy.Core;

/// <param name="Action">What happens on disk. Null in sample data.</param>
public sealed record FileChange(string Path, IReadOnlyList<DiffLine> Lines, FileAction? Action = null)
{
    /// <summary>What stands in place of a path when a user's environment variable is set.</summary>
    public const string Variables = "Your environment variables";

    public string Id => Path;

    /// <summary>Edits to a text file, shown with the line before and after each one and without any keys.</summary>
    public static FileChange Editing(string path, string url, IReadOnlyList<LineEdit> edits, Func<string, string>? show = null)
    {
        List<(DiffLineKind Kind, string Text)> lines = [];
        foreach (var edit in edits)
        {
            if (edit.Above.LastOrDefault() is { Length: > 0 } above && (lines.Count == 0 || lines[^1].Text != above)) lines.Add((DiffLineKind.Context, above));
            lines.AddRange(edit.Removed.Select(line => (DiffLineKind.Removed, line)));
            lines.AddRange(edit.Added.Select(line => (DiffLineKind.Added, line)));
            if (edit.Below.FirstOrDefault() is { Length: > 0 } below) lines.Add((DiffLineKind.Context, below));
        }
        show ??= SecretRemover.Mask;
        return new(path, [.. lines.Select((line, index) => new DiffLine(index, line.Kind, show(line.Text)))], new FileAction.Edit(url, edits));
    }

    /// <summary>One line that says what comes or goes.</summary>
    public static FileChange Single(string path, DiffLineKind kind, string text, FileAction action) => new(path, [new DiffLine(0, kind, text)], action);
}
