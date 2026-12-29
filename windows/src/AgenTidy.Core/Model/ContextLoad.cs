using System.Globalization;

namespace AgenTidy.Core;

/// <summary>
/// How many tokens of the user's own setup an agent reads, and when it reads them.
/// What an agent brings itself, like its system prompt, is left out: nobody can change that.
/// </summary>
/// <param name="Tokens">In a change, how many more. Negative for fewer.</param>
/// <param name="IsEstimate">True for a number worked out on this PC. False once the maker of the model has counted.</param>
public sealed record ContextLoad(AITool Tool, LoadScope Scope, int Tokens, bool IsEstimate = false)
{
    /// <summary>
    /// A change of fewer tokens than this is about one short line. It is called about the same size
    /// rather than given as a number.
    /// </summary>
    public const int LeastChange = 10;

    public string Id => $"{Tool.RawValue} {Scope.Title}";

    /// <summary>False for a change too small to give as a number.</summary>
    public bool IsNoticeable => Math.Abs(Tokens) >= LeastChange;

    /// <summary>
    /// The same number as an estimate. It keeps its digits: rounded, a small change to a large number
    /// would be lost, or look like a hundred tokens when it is two.
    /// </summary>
    public ContextLoad Estimated => this with { IsEstimate = true };

    /// <summary>"1,480", or "~1,480" for an estimate. Nothing is nothing either way.</summary>
    public string Text => (IsEstimate && Tokens != 0 ? "~" : "") + Digits;

    /// <summary>The number as a change: "+1,480", "−17", "~+1,480".</summary>
    public string SignedText => (IsEstimate ? "~" : "") + (Tokens < 0 ? "−" : "+") + Digits;

    private string Digits => Math.Abs((long)Tokens).ToString("N0", CultureInfo.InvariantCulture);
}

public static class ContextLoads
{
    /// <summary>What is read once these changes are made. Lines about the same agent and the same time are added up.</summary>
    public static IReadOnlyList<ContextLoad> Applying(this IReadOnlyList<ContextLoad> loads, IEnumerable<ContextLoad> changes)
    {
        List<ContextLoad> all = [.. loads];
        foreach (var change in changes)
        {
            var index = all.FindIndex(load => load.Id == change.Id);
            if (index < 0) all.Add(change); else all[index] = all[index] with { Tokens = all[index].Tokens + change.Tokens };
        }
        return all;
    }
}
