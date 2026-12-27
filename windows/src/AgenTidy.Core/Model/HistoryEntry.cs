namespace AgenTidy.Core;

public sealed record HistoryEntry(DateTimeOffset Date, string Title, IReadOnlyList<string> Files, HistoryAction Action)
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public bool IsUndone { get; init; }

    public static HistoryEntry Of(SavedChange change, HomeFolder home) =>
        new(change.Date, change.Title, [.. change.Steps.Select(step => step.Shown(home))], new HistoryAction.Files(change)) { Id = change.Id, IsUndone = change.IsUndone };

    public string Symbol => Action switch
    {
        HistoryAction.Files { Change.FindingID: SavedChange.FirstSetup } or HistoryAction.FirstSetup => "person",
        HistoryAction.Files { Change.FindingID: SavedChange.Restore } or HistoryAction.Restore => "arrow.down",
        HistoryAction.Install => "plus",
        HistoryAction.Toggle => "switch.2",
        _ => "checkmark"
    };

    /// <summary>The problem this solved, if any.</summary>
    public string? FindingID => Action switch
    {
        HistoryAction.Files files => files.Change.FindingID,
        HistoryAction.Finding finding => finding.Id,
        _ => null
    };
}
