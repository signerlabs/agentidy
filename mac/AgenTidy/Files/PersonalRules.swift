import Foundation

/// The file each agent reads in every project, for rules about the person rather than the work.
nonisolated struct PersonalRules {
    let home: HomeFolder

    /// - Claude Code: https://code.claude.com/docs/en/memory
    /// - Codex: https://learn.chatgpt.com/docs/agent-configuration/agents-md
    /// - Antigravity: https://antigravity.google/docs/rules
    private static let places: [AITool: [String]] = [
        .claude: [".claude/CLAUDE.md"],
        .codex: [".codex/AGENTS.md", ".codex/AGENTS.override.md"],
        .gemini: [".gemini/GEMINI.md", ".gemini/AGENTS.md", ".gemini/config/AGENTS.md", ".gemini/config/GEMINI.md"]
    ]

    /// Where new rules go.
    func file(for tool: AITool) -> URL { home[Self.places[tool]![0]] }

    /// True when the agent has rules in any of the places it reads.
    func exist(for tool: AITool) -> Bool { Self.places[tool]!.contains { !isBlank(home[$0]) } }

    /// Never touches a file that has something in it.
    func actions(writing text: String, for tools: Set<AITool>) -> [FileAction] {
        AITool.allCases.filter { tools.contains($0) && !exist(for: $0) }.map { tool in
            let file = file(for: tool)
            return home.exists(file) ? .replaceFile(file, Data(text.utf8)) : .create(file, text)
        }
    }

    /// Also true for a file that isn't there. One that can't be read counts as having something in it.
    private func isBlank(_ file: URL) -> Bool {
        if !home.exists(file) { return true }
        return TextFile(file)?.text.allSatisfy(\.isWhitespace) == true
    }
}
