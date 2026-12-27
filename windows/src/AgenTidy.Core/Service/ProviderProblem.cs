namespace AgenTidy.Core;

/// <summary>Why a provider gave no answer to a check.</summary>
public abstract record ProviderProblem
{
    private ProviderProblem() { }

    public sealed record BadKey : ProviderProblem;
    public sealed record NoCredit : ProviderProblem;
    public sealed record Busy : ProviderProblem;
    public sealed record TooLarge : ProviderProblem;
    public sealed record NoAnswer : ProviderProblem;
    public sealed record Offline : ProviderProblem;
    /// <summary>The key can't use this model. Another one may do.</summary>
    public sealed record NoAccess : ProviderProblem;
    /// <summary>The answer doesn't fit what was asked for. Asking once more helps.</summary>
    public sealed record NotAsAsked : ProviderProblem;
    /// <summary>The provider's own words.</summary>
    public sealed record Other(string Message) : ProviderProblem;
}

public sealed class ProviderException(ProviderProblem problem) : Exception(problem.ToString())
{
    public ProviderProblem Problem { get; } = problem;
}
