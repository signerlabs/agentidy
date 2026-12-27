namespace AgenTidy.Core;

/// <summary>What has to be reversed when the user clicks Undo.</summary>
public abstract record HistoryAction
{
    private HistoryAction() { }

    /// <summary>Files on this PC. The other actions are for sample data.</summary>
    public sealed record Files(SavedChange Change) : HistoryAction;
    public sealed record Finding(string Id) : HistoryAction;
    public sealed record Install(string Id) : HistoryAction;
    public sealed record Toggle(string ItemID, AITool Tool, bool WasOn) : HistoryAction;
    public sealed record FirstSetup : HistoryAction;
    public sealed record Restore : HistoryAction;
}
