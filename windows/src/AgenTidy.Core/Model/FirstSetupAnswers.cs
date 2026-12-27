namespace AgenTidy.Core;

/// <summary>Answers a newcomer gives, and the rules they turn into.</summary>
public sealed record FirstSetupAnswers
{
    public IReadOnlySet<SetupWork> Work { get; init; } = new HashSet<SetupWork> { SetupWork.Writing };
    public string Language { get; init; } = "English";
    /// <summary>The language for texts that other people read. Null when it is the same.</summary>
    public string? PublishLanguage { get; init; }
    public SetupStyle Style { get; init; } = SetupStyle.Short;
    public IReadOnlySet<SetupBoundary> Boundaries { get; init; } = SetupBoundary.AllCases.ToHashSet();
    /// <summary>Anything else, in the user's own words.</summary>
    public string More { get; init; } = "";

    public string RulesText
    {
        get
        {
            List<string> topics = [.. SetupWork.AllCases.Where(Work.Contains).Select(work => work.RawValue.ToLowerInvariant())];
            List<string> sections = topics.Count == 0 ? [] : [$"# About me\nI mostly use my agent for {topics.Listed()}."];
            List<string> habits = [$"Reply in {Language}."];
            if (PublishLanguage is { } other && other != Language) habits.Add($"Write texts for other people in {other}, unless I say otherwise.");
            habits.Add(Style.Rule);
            sections.Add("# How to work with me\n" + string.Join('\n', habits));
            List<string> limits = [.. SetupBoundary.AllCases.Where(Boundaries.Contains).Select(limit => limit.Rule)];
            if (limits.Count > 0) sections.Add("# Always check first\n" + string.Join('\n', limits));
            var more = More.ReplaceLineEndings("\n").Trim();
            if (more.Length > 0) sections.Add("# Also\n" + more);
            return string.Join("\n\n", sections);
        }
    }
}
