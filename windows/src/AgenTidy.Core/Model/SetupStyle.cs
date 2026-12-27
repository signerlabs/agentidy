namespace AgenTidy.Core;

/// <summary>How someone likes their answers.</summary>
public enum SetupStyle { Short, Detailed }

public static class SetupStyleDetails
{
    extension(SetupStyle)
    {
        public static IReadOnlyList<SetupStyle> AllCases => [SetupStyle.Short, SetupStyle.Detailed];
    }

    extension(SetupStyle style)
    {
        public string RawValue => style == SetupStyle.Short ? "Short" : "Detailed";

        public string Rule => style == SetupStyle.Short
            ? "Keep answers short. Lead with the result."
            : "Explain your reasoning in plain words. I’m still learning.";
    }
}
