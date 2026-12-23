import Foundation

enum SampleSetup {
    static let experienced: [SetupItem] = [
        SetupItem(id: "personal-rules", name: "Personal rules", kind: .rules, location: "~/.claude/CLAUDE.md", supported: AITool.allCases, enabled: [.claude, .codex]),
        SetupItem(id: "newsletter-rules", name: "Newsletter project", kind: .rules, location: "~/Projects/newsletter", supported: AITool.allCases, enabled: [.claude, .codex]),
        SetupItem(id: "shop-rules", name: "Shop project", kind: .rules, location: "~/Projects/shop-site", supported: AITool.allCases, enabled: [.claude]),
        SetupItem(id: "home-rules", name: "Household planning", kind: .rules, location: "~/Projects/household", supported: AITool.allCases, enabled: [.gemini]),
        SetupItem(id: "publish-post", name: "publish-post", kind: .skill, location: "~/.claude/skills", supported: AITool.allCases, enabled: [.claude]),
        SetupItem(id: "weekly-report", name: "weekly-report", kind: .skill, location: "~/.claude/skills", supported: AITool.allCases, enabled: [.claude, .codex]),
        SetupItem(id: "meeting-notes", name: "meeting-notes", kind: .skill, location: "~/.gemini/skills", supported: AITool.allCases, enabled: [.gemini]),
        SetupItem(id: "pdf-to-notion", name: "pdf-to-notion", kind: .skill, location: "~/.claude/skills", supported: AITool.allCases, enabled: [.claude]),
        SetupItem(id: "reply-to-reviews", name: "reply-to-reviews", kind: .skill, location: "~/.claude/skills", supported: AITool.allCases, enabled: [.claude, .codex]),
        SetupItem(id: "resize-photos", name: "resize-photos", kind: .skill, location: "~/.codex/skills", supported: AITool.allCases, enabled: [.codex]),
        SetupItem(id: "notion", name: "notion", kind: .mcp, location: "~/.claude.json", supported: AITool.allCases, enabled: [.claude, .codex]),
        SetupItem(id: "figma", name: "figma", kind: .mcp, location: "~/.claude.json", supported: AITool.allCases, enabled: [.claude]),
        SetupItem(id: "review-kit", name: "review-kit", kind: .plugin, location: "Claude Code plugin", supported: [.claude, .codex], enabled: [.claude])
    ]

    static let devices: [Device] = [
        Device(id: "this", name: "This Mac", symbol: "macbook", lastSynced: "Just now", isCurrent: true)
    ]

    static let devicesAfterRestore: [Device] = [
        Device(id: "this", name: "This Mac", symbol: "macbook", lastSynced: "Just now", isCurrent: true),
        Device(id: "studio", name: "Studio Mac", symbol: "macmini", lastSynced: "Yesterday at 6:12 PM")
    ]

    /// Paths shown while the mock scan runs.
    static let scanPaths = [
        "/Applications", "~/.claude", "~/.codex", "~/.gemini",
        "~/.claude/CLAUDE.md", "~/.codex/AGENTS.md", "~/Projects/newsletter/CLAUDE.md", "~/Projects/newsletter/AGENTS.md", "~/Projects/shop-site/CLAUDE.md",
        "~/.claude/skills/publish-post", "~/.claude/skills/weekly-report", "~/.gemini/skills/meeting-notes",
        "~/.claude.json", "~/.codex/config.toml", "~/Projects/shop-site/.mcp.json",
        "~/.claude/plugins/review-kit"
    ]
}
