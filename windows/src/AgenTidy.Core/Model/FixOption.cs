namespace AgenTidy.Core;

/// <param name="Input">Something only the user knows, and the fix can't be made without.</param>
public sealed record FixOption(string Id, string Title, IReadOnlyList<FileChange> Changes, FixInput? Input = null)
{
    /// <summary>Several options made in one go. Null when there are none.</summary>
    public static FixOption? Joining(IReadOnlyList<FixOption> options) =>
        options.Count < 2 ? options.FirstOrDefault()
            : new(string.Join('\n', options.Select(option => option.Id)), $"{options.Count} chosen", [.. options.SelectMany(option => option.Changes)]);

    /// <summary>With the user's text where the fix needs it.</summary>
    public FixOption Filled(string value) =>
        Input is not { } input ? this
            : new(Id, Title, [.. Changes.Select(change => change with { Action = change.Action is { } action ? input.Fill(action, value) : null })]);

    /// <summary>What it does on disk. Nothing in sample data.</summary>
    public IReadOnlyList<FileAction> Actions => [.. Changes.Select(change => change.Action).OfType<FileAction>()];
}
