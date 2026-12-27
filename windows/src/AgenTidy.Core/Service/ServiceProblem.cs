namespace AgenTidy.Core;

/// <summary>What can go wrong with AgenTidy's server or an AI provider, in words for the user.</summary>
public abstract record ServiceProblem
{
    private ServiceProblem() { }

    public sealed record BadEmail : ServiceProblem;
    public sealed record BadCode : ServiceProblem;
    public sealed record CodeExpired : ServiceProblem;
    public sealed record TooManyRequests : ServiceProblem;
    public sealed record SignedOut : ServiceProblem;
    public sealed record AccountDisabled : ServiceProblem;
    public sealed record TooLarge : ServiceProblem;
    public sealed record NotApproved : ServiceProblem;
    public sealed record NotFound : ServiceProblem;
    public sealed record Offline : ServiceProblem;
    public sealed record Unavailable : ServiceProblem;
    // From an AI check.
    public sealed record CheckFailed : ServiceProblem;
    public sealed record BadKey(APIProvider From) : ServiceProblem;
    public sealed record NoCredit(APIProvider From) : ServiceProblem;
    public sealed record ProviderBusy(APIProvider From) : ServiceProblem;
    public sealed record NoKey(APIProvider From) : ServiceProblem;
    public sealed record Provider(APIProvider From, string Says) : ServiceProblem;
    public sealed record ProviderOffline(APIProvider From) : ServiceProblem;

    public static ServiceProblem Of(string code) => code switch
    {
        "bad_email" => new BadEmail(),
        "bad_code" => new BadCode(),
        "code_expired" => new CodeExpired(),
        "too_many_requests" => new TooManyRequests(),
        "signed_out" or "token_expired" => new SignedOut(),
        "account_disabled" => new AccountDisabled(),
        "too_large" => new TooLarge(),
        "not_approved" => new NotApproved(),
        "not_found" => new NotFound(),
        _ => new Unavailable()
    };

    public static ServiceProblem Of(ProviderProblem problem, APIProvider provider) => problem switch
    {
        ProviderProblem.BadKey => new BadKey(provider),
        ProviderProblem.NoCredit => new NoCredit(provider),
        ProviderProblem.Busy => new ProviderBusy(provider),
        ProviderProblem.TooLarge => new TooLarge(),
        ProviderProblem.NoAccess => new Provider(provider, "This key can’t use the model for this check."),
        ProviderProblem.Offline => new ProviderOffline(provider),
        ProviderProblem.Other other => new Provider(provider, other.Message),
        _ => new CheckFailed()
    };

    public string Message => this switch
    {
        BadEmail => "That email address doesn’t look right.",
        BadCode => "That code isn’t right. Check the email and try again.",
        CodeExpired => "That code no longer works. Go back and ask for a new one.",
        TooManyRequests => "Too many tries. Wait a minute and try again.",
        SignedOut => "You’ve been signed out. Sign in and try again.",
        AccountDisabled => "This account can’t be used.",
        TooLarge => "Too much to read at once. Turn some off and try again.",
        CheckFailed => "The AI didn’t finish. Try again.",
        NotApproved => "Another computer has to approve this PC first.",
        NotFound => "That isn’t there anymore.",
        BadKey problem => $"{problem.From.Company} doesn’t accept this key. Check it and try again.",
        NoCredit problem => $"This key has no credit left at {problem.From.Company}, or has reached its limit.",
        ProviderBusy problem => $"{problem.From.Company} is busy right now. Try again in a few minutes.",
        NoKey problem => $"The {problem.From.Name} key isn’t in Windows Credential Manager anymore. Add it again.",
        Provider problem => $"{problem.From.Company} says: {problem.Says}",
        ProviderOffline problem => $"Can’t reach {problem.From.Company}. Check your connection and try again.",
        Offline => "Can’t reach AgenTidy. Check your connection and try again.",
        _ => "AgenTidy isn’t available right now. Try again later."
    };
}

public sealed class ServiceException(ServiceProblem problem) : Exception(problem.Message)
{
    public ServiceProblem Problem { get; } = problem;
}
