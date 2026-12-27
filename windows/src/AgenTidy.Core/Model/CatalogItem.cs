namespace AgenTidy.Core;

/// <summary>Something that can be installed from Discover.</summary>
/// <param name="Reason">Why it was picked for this user. Null when it is only listed.</param>
/// <param name="Runs">Commands that run on the user's computer. Null for plain-text skills.</param>
/// <param name="SimilarTo">Name of an installed item that already does this job.</param>
public sealed record CatalogItem(
    string Id, string Name, AssetKind Kind, CatalogCategory Category, string Publisher, string Summary,
    IReadOnlyList<AITool> Tools, string Version, string License,
    string? Reason = null, IReadOnlyList<string>? Runs = null, IReadOnlyList<string>? Access = null, bool IsNew = false, string? SimilarTo = null)
{
    public IReadOnlyList<string> Runs { get; init; } = Runs ?? [];
    public IReadOnlyList<string> Access { get; init; } = Access ?? [];
}
