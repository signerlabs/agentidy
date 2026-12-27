namespace AgenTidy.Core;

public static class SampleSetup
{
    public static IReadOnlyList<SetupItem> Experienced { get; } =
    [
        new SetupItem(Id: "personal-rules", Name: "Personal rules", Kind: AssetKind.Rules, Location: @"~\.claude\CLAUDE.md", Supported: AITool.AllCases, Enabled: [AITool.Claude, AITool.Codex]),
        new SetupItem(Id: "newsletter-rules", Name: "Newsletter project", Kind: AssetKind.Rules, Location: @"~\Projects\newsletter", Supported: AITool.AllCases, Enabled: [AITool.Claude, AITool.Codex]),
        new SetupItem(Id: "shop-rules", Name: "Shop project", Kind: AssetKind.Rules, Location: @"~\Projects\shop-site", Supported: AITool.AllCases, Enabled: [AITool.Claude]),
        new SetupItem(Id: "home-rules", Name: "Household planning", Kind: AssetKind.Rules, Location: @"~\Projects\household", Supported: AITool.AllCases, Enabled: [AITool.Gemini]),
        new SetupItem(Id: "publish-post", Name: "publish-post", Kind: AssetKind.Skill, Location: @"~\.claude\skills", Supported: AITool.AllCases, Enabled: [AITool.Claude]),
        new SetupItem(Id: "weekly-report", Name: "weekly-report", Kind: AssetKind.Skill, Location: @"~\.claude\skills", Supported: AITool.AllCases, Enabled: [AITool.Claude, AITool.Codex]),
        new SetupItem(Id: "meeting-notes", Name: "meeting-notes", Kind: AssetKind.Skill, Location: @"~\.gemini\skills", Supported: AITool.AllCases, Enabled: [AITool.Gemini]),
        new SetupItem(Id: "pdf-to-notion", Name: "pdf-to-notion", Kind: AssetKind.Skill, Location: @"~\.claude\skills", Supported: AITool.AllCases, Enabled: [AITool.Claude]),
        new SetupItem(Id: "reply-to-reviews", Name: "reply-to-reviews", Kind: AssetKind.Skill, Location: @"~\.claude\skills", Supported: AITool.AllCases, Enabled: [AITool.Claude, AITool.Codex]),
        new SetupItem(Id: "resize-photos", Name: "resize-photos", Kind: AssetKind.Skill, Location: @"~\.codex\skills", Supported: AITool.AllCases, Enabled: [AITool.Codex]),
        new SetupItem(Id: "notion", Name: "notion", Kind: AssetKind.Mcp, Location: @"~\.claude.json", Supported: AITool.AllCases, Enabled: [AITool.Claude, AITool.Codex]),
        new SetupItem(Id: "figma", Name: "figma", Kind: AssetKind.Mcp, Location: @"~\.claude.json", Supported: AITool.AllCases, Enabled: [AITool.Claude]),
        new SetupItem(Id: "review-kit", Name: "review-kit", Kind: AssetKind.Plugin, Location: "Claude Code plugin", Supported: [AITool.Claude, AITool.Codex], Enabled: [AITool.Claude])
    ];

    public static IReadOnlyList<ToolInstall> Installs(AITool tool, DemoScenario scenario) => (tool, scenario) switch
    {
        (AITool.Claude, DemoScenario.Experienced) => [new(InstallPlace.Terminal, "2.1.354"), new(InstallPlace.Desktop, "2.1.355")],
        (AITool.Codex, DemoScenario.Experienced) => [new(InstallPlace.Terminal, "0.177.4"), new(InstallPlace.Desktop, "0.180.0")],
        (AITool.Gemini, _) => [new(InstallPlace.Desktop, "2.3")],
        (AITool.Claude, _) => [new(InstallPlace.Desktop, "2.1.355")],
        _ => [new(InstallPlace.Desktop, null)]
    };

    /// <summary>Paths shown while the mock scan runs.</summary>
    public static IReadOnlyList<string> ScanPaths { get; } =
    [
        @"~\AppData\Local\Programs", @"~\.claude", @"~\.codex", @"~\.gemini",
        @"~\.claude\CLAUDE.md", @"~\.codex\AGENTS.md", @"~\Projects\newsletter\CLAUDE.md", @"~\Projects\newsletter\AGENTS.md", @"~\Projects\shop-site\CLAUDE.md",
        @"~\.claude\skills\publish-post", @"~\.claude\skills\weekly-report", @"~\.gemini\skills\meeting-notes",
        @"~\.claude.json", @"~\.codex\config.toml", @"~\Projects\shop-site\.mcp.json",
        @"~\.claude\plugins\review-kit"
    ];
}
