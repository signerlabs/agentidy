import Foundation

/// The backup in the sample account.
enum SampleBackup {
    static let recoveryCode = "K7QM-2XRD-9FHT-WB4N"
    /// No folder like this exists, so everything in the backup is new.
    static let home = HomeFolder(url: URL(filePath: "/Users/sample.agentidy"))
    static let scan = ScanResult(installs: [.claude: [], .codex: []])

    static let backup = Backup(home: "/Users/you", items: [
        rules("CLAUDE.md", for: [.claude, .codex], at: "~/.claude/CLAUDE.md", links: ["~/.codex/AGENTS.md"]),
        rules("writing.md", for: [.claude], at: "~/.claude/rules/writing.md"),
        skill("publish-post", for: [.claude], scripts: ["scripts/upload.sh"]),
        skill("weekly-report", for: [.claude, .codex]),
        skill("meeting-notes", for: [.gemini]),
        skill("pdf-to-notion", for: [.claude], missing: [".env"]),
        skill("reply-to-reviews", for: [.claude, .codex]),
        server("notion", for: .claude, settings: #"{"command":"npx","args":["-y","@notionhq/notion-mcp-server"],"env":{"NOTION_TOKEN":"{{key:NOTION_TOKEN}}"}}"#, missing: ["NOTION_TOKEN"]),
        server("figma", for: .claude, settings: #"{"command":"npx","args":["-y","figma-developer-mcp","--stdio"]}"#),
        server("shop-orders", for: .claude, settings: #"{"type":"http","url":"https://mcp.shop.example.com/orders"}"#, project: "~/Projects/shop-site"),
        BackupItem(kind: .plugin, name: "review-kit@acme", agents: [.claude], path: "claude", install: "claude plugin marketplace add acme/review-kit\nclaude plugin install review-kit@acme")
    ])

    private static func rules(_ name: String, for agents: [AITool], at path: String, links: [String] = []) -> BackupItem {
        BackupItem(kind: .rules, name: name, agents: agents, path: path, links: links, files: [BackupItem.File(path: "", data: Data("Sample".utf8))])
    }

    private static func skill(_ name: String, for agents: [AITool], scripts: [String] = [], missing: [String] = []) -> BackupItem {
        let folder = agents == [.gemini] ? "~/.gemini/config/skills" : "~/.claude/skills"
        let files = [BackupItem.File(path: "SKILL.md", data: Data("Sample".utf8))] + scripts.map { BackupItem.File(path: $0, data: Data("Sample".utf8), isExecutable: true) }
        return BackupItem(kind: .skill, name: name, agents: agents, path: "\(folder)/\(name)", files: files, missing: missing)
    }

    private static func server(_ name: String, for agent: AITool, settings: String, missing: [String] = [], project: String? = nil) -> BackupItem {
        BackupItem(kind: .mcp, name: name, agents: [agent], path: "~/.claude.json", project: project, settings: settings, missing: missing)
    }
}
