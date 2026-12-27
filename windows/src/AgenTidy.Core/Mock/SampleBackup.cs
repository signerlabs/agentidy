using System.Text;

namespace AgenTidy.Core;

/// <summary>The backup in the sample account.</summary>
public static class SampleBackup
{
    public const string RecoveryCode = "K7QM-2XRD-9FHT-WB4N";

    /// <summary>No folder like this exists, so everything in the backup is new.</summary>
    public static HomeFolder Home { get; } = new(@"C:\Users\sample.agentidy");

    public static ScanResult Scan { get; } = new() { Installs = { [AITool.Claude] = [], [AITool.Codex] = [] } };

    public static Backup Backup { get; } = new("C:/Users/you",
    [
        Rules("CLAUDE.md", [AITool.Claude, AITool.Codex], "~/.claude/CLAUDE.md", ["~/.codex/AGENTS.md"]),
        Rules("writing.md", [AITool.Claude], "~/.claude/rules/writing.md"),
        Skill("publish-post", [AITool.Claude], scripts: ["scripts/upload.sh"]),
        Skill("weekly-report", [AITool.Claude, AITool.Codex]),
        Skill("meeting-notes", [AITool.Gemini]),
        Skill("pdf-to-notion", [AITool.Claude], missing: [".env"]),
        Skill("reply-to-reviews", [AITool.Claude, AITool.Codex]),
        Server("notion", """{"command":"npx","args":["-y","@notionhq/notion-mcp-server"],"env":{"NOTION_TOKEN":"{{key:NOTION_TOKEN}}"}}""", missing: ["NOTION_TOKEN"]),
        Server("figma", """{"command":"npx","args":["-y","figma-developer-mcp","--stdio"]}"""),
        Server("shop-orders", """{"type":"http","url":"https://mcp.shop.example.com/orders"}""", project: "~/Projects/shop-site"),
        new BackupItem(AssetKind.Plugin, "review-kit@acme", [AITool.Claude], "claude") { Install = "claude plugin marketplace add acme/review-kit\nclaude plugin install review-kit@acme" }
    ]);

    private static BackupItem Rules(string name, IReadOnlyList<AITool> agents, string path, IReadOnlyList<string>? links = null) =>
        new(AssetKind.Rules, name, agents, path) { Links = links ?? [], Files = [new BackupItem.File("", Encoding.UTF8.GetBytes("Sample"))] };

    private static BackupItem Skill(string name, IReadOnlyList<AITool> agents, IReadOnlyList<string>? scripts = null, IReadOnlyList<string>? missing = null)
    {
        var folder = agents is [AITool.Gemini] ? "~/.gemini/config/skills" : "~/.claude/skills";
        return new(AssetKind.Skill, name, agents, $"{folder}/{name}")
        {
            Files = [new BackupItem.File("SKILL.md", Encoding.UTF8.GetBytes("Sample")), .. (scripts ?? []).Select(path => new BackupItem.File(path, Encoding.UTF8.GetBytes("Sample"), true))],
            Missing = missing ?? []
        };
    }

    private static BackupItem Server(string name, string settings, IReadOnlyList<string>? missing = null, string? project = null) =>
        new(AssetKind.Mcp, name, [AITool.Claude], "~/.claude.json") { Project = project, Settings = settings, Missing = missing ?? [] };
}
