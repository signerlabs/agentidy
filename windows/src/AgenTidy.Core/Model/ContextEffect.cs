namespace AgenTidy.Core;

/// <summary>What a fix does to what the agents read.</summary>
/// <param name="Changes">How many tokens more or fewer each agent reads. Empty when nothing changes size.</param>
/// <param name="Gain">What an agent can read or use after the fix and couldn't before, as a sentence.</param>
/// <param name="Note">For when the numbers alone would mislead, or there are none.</param>
public sealed partial record ContextEffect(IReadOnlyList<ContextLoad> Changes, string? Gain = null, string? Note = null)
{
    /// <summary>The changes that are given as numbers.</summary>
    public IReadOnlyList<ContextLoad> Noticeable => [.. Changes.Where(change => change.IsNoticeable)];

    /// <summary>
    /// The change in what each agent reads with every request: anywhere, and in the project where that
    /// changes most. An agent works in one project at a time, so a line that goes into five of them
    /// isn't read five times. An agent whose share is too small to give as a number is left out.
    /// </summary>
    public IReadOnlyList<ContextLoad> EveryRequest =>
    [
        .. Changes.GroupBy(change => change.Tool).Select(own =>
        {
            var always = own.Where(change => change.Scope is LoadScope.Always).Sum(change => change.Tokens);
            var places = own.Where(change => change.Scope is LoadScope.Project).Select(change => always + change.Tokens).Prepend(always);
            return new ContextLoad(own.Key, new LoadScope.Always(), places.MaxBy(tokens => Math.Abs(tokens)));
        }).Where(load => load.IsNoticeable)
    ];

    /// <summary>Said where there is no number to give. Null where there is one.</summary>
    public string? SameSize => Noticeable.Count > 0 ? null
        : Changes.Count == 0 ? "Nothing your agents read changes size." : "What your agents read stays about the same size.";

    /// <summary>Several fixes made in one go. Null when there are none.</summary>
    public static ContextEffect? Joining(IReadOnlyList<ContextEffect> effects)
    {
        if (effects.Count < 2) return effects.FirstOrDefault();
        static string? Sentences(IEnumerable<string?> parts) => parts.OfType<string>().ToList() is { Count: > 0 } said ? string.Join(' ', said) : null;
        return new(
            effects.Aggregate((IReadOnlyList<ContextLoad>)[], (loads, effect) => loads.Applying(effect.Changes)),
            Sentences(effects.Select(effect => effect.Gain)), Sentences(effects.Select(effect => effect.Note)));
    }

    public bool Equals(ContextEffect? other) => other is not null && Changes.SequenceEqual(other.Changes) && Gain == other.Gain && Note == other.Note;

    public override int GetHashCode() => HashCode.Combine(Changes.Count, Gain, Note);
}
