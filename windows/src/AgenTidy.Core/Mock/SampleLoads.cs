namespace AgenTidy.Core;

/// <summary>Invented sizes to go with the sample findings. Nothing is counted.</summary>
public static class SampleLoads
{
    /// <summary>What the sample agents read before anything is fixed.</summary>
    public static IReadOnlyList<ContextLoad> Experienced { get; } =
    [
        // Personal rules, the list of skills, and the names of the MCP servers and their tools.
        new(AITool.Claude, new LoadScope.Always(), 5_694),
        new(AITool.Claude, new LoadScope.Project("newsletter"), 417),
        new(AITool.Claude, new LoadScope.Project("shop-site"), 803),
        // The text of the skills.
        new(AITool.Claude, new LoadScope.WhenUsed(), 3_912),
        new(AITool.Codex, new LoadScope.Always(), 1_236),
        new(AITool.Codex, new LoadScope.Project("newsletter"), 652),
        new(AITool.Codex, new LoadScope.WhenUsed(), 2_140),
        new(AITool.Gemini, new LoadScope.Project("household"), 512)
    ];

    /// <summary>What the sample AI check spent on the user's key.</summary>
    public const int CheckTokens = 21_480;
}
