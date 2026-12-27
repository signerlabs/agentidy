namespace AgenTidy.Core;

/// <summary>What an agent has to ask about first.</summary>
public enum SetupBoundary { Send, Delete, Pay }

public static class SetupBoundaryDetails
{
    extension(SetupBoundary)
    {
        public static IReadOnlyList<SetupBoundary> AllCases => [SetupBoundary.Send, SetupBoundary.Delete, SetupBoundary.Pay];
    }

    extension(SetupBoundary limit)
    {
        public string RawValue => limit switch { SetupBoundary.Send => "Sending or posting", SetupBoundary.Delete => "Deleting files", _ => "Spending money" };

        public string Rule => limit switch
        {
            SetupBoundary.Send => "Ask me before you send or post anything.",
            SetupBoundary.Delete => "Ask me before you delete files.",
            _ => "Ask me before you spend money."
        };
    }
}
