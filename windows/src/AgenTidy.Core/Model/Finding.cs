namespace AgenTidy.Core;

/// <summary>One problem found by the checkup.</summary>
/// <param name="Options">More than one means the user has to decide.</param>
/// <param name="NeedsAI">True when a language model is needed to notice the problem.</param>
/// <param name="IsClearCut">False when the fix is worth a look first. Auto-Fix shows those changes without being asked.</param>
/// <param name="IsHint">True for a hint about something that isn't wrong. Auto-Fix leaves it out.</param>
/// <param name="AllowsSeveral">The options don't exclude each other. The user may pick any number of them.</param>
public sealed record Finding(
    string Id, FindingGroup Group, AssetKind Kind, IReadOnlyList<AITool> Tools, string Title,
    IReadOnlyList<Evidence> Evidence, string Why, IReadOnlyList<FixOption> Options,
    string? SourceTitle = null, Uri? SourceURL = null,
    bool NeedsAI = false, bool IsClearCut = true, bool IsHint = false, bool AllowsSeveral = false)
{
    public bool NeedsDecision => Options.Count > 1 || AllowsSeveral;

    /// <summary>True when the scan had noticed the same thing before AI did.</summary>
    public bool Repeats(Finding known)
    {
        // One quotes the folder of a skill, the other its file. Two skills together only come up when they clash.
        if (Kind == AssetKind.Skill && known.Kind == AssetKind.Skill && Evidence.Count > 1 && known.Group != FindingGroup.Broken && !known.IsHint)
        {
            static string Folder(Evidence quote) => quote.Path.Ends(@"\SKILL.md") ? quote.Path[..^@"\SKILL.md".Length] : quote.Path;
            if (Evidence.Select(Folder).ToHashSet().IsSubsetOf(known.Evidence.Select(Folder))) return true;
        }
        return Evidence.All(quote => known.Evidence.Any(other =>
            other.Path == quote.Path && other.Line == quote.Line && (quote.Line is not null || other.Quote == quote.Quote)));
    }
}
