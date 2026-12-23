import Foundation

/// The agents the first release looks at.
nonisolated enum AITool: String, CaseIterable, Codable, Identifiable {
    case claude, codex, gemini

    var id: Self { self }

    var name: String {
        switch self {
        case .claude: "Claude Code"
        case .codex: "Codex"
        case .gemini: "Gemini"
        }
    }

    /// The maker's own page for installing it.
    var downloadPage: URL {
        switch self {
        case .claude: URL(string: "https://code.claude.com/docs/en/quickstart")!
        case .codex: URL(string: "https://developers.openai.com/codex/quickstart")!
        case .gemini: URL(string: "https://antigravity.google/download")!
        }
    }

    /// Asset name of the product's own icon.
    var icon: String { "Tools/\(rawValue)" }
}
