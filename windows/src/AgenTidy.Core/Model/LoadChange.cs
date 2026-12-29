namespace AgenTidy.Core;

/// <summary>One line of a before-and-after picture: what an agent read at one time, and what it reads after a change.</summary>
public sealed record LoadChange(ContextLoad Before, ContextLoad After)
{
    public string Id => After.Id;

    /// <summary>A line for everything that differs by enough to give as a number, agent by agent.</summary>
    public static IReadOnlyList<LoadChange> Lines(IReadOnlyList<ContextLoad> before, IReadOnlyList<ContextLoad> after)
    {
        List<LoadChange> lines = [];
        foreach (var load in after.Concat(before.Where(old => !after.Any(now => now.Id == old.Id))))
        {
            var nothing = load with { Tokens = 0 };
            var old = before.FirstOrDefault(one => one.Id == load.Id) ?? nothing;
            var now = after.FirstOrDefault(one => one.Id == load.Id) ?? nothing;
            if (Math.Abs(now.Tokens - old.Tokens) >= ContextLoad.LeastChange) lines.Add(new(old, now));
        }
        // By agent, then what is always read, then project by project, then what is read when used.
        return [.. lines.OrderBy(line => line.After.Tool).ThenBy(line => line.After.Scope switch { LoadScope.Always => 0, LoadScope.Project => 1, _ => 2 })
            .ThenBy(line => (line.After.Scope as LoadScope.Project)?.Name ?? "", StringComparer.Ordinal)];
    }

    /// <summary>More lines than this are too many to take in at once.</summary>
    public const int MostShown = 8;

    /// <summary>The lines that change most, in the order they came in. All of them when there aren't too many.</summary>
    public static IReadOnlyList<LoadChange> Largest(IReadOnlyList<LoadChange> lines) => lines.Count <= MostShown ? lines :
        [.. lines.Index().OrderByDescending(line => Math.Abs(line.Item.After.Tokens - line.Item.Before.Tokens)).Take(MostShown).OrderBy(line => line.Index).Select(line => line.Item)];
}
