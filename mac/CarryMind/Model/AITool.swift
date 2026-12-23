import Foundation

/// The AI tools the first release looks at.
enum AITool: String, CaseIterable, Identifiable {
    case claude, codex, gemini

    var id: Self { self }

    var name: String {
        switch self {
        case .claude: "Claude Code"
        case .codex: "Codex"
        case .gemini: "Gemini"
        }
    }

    /// The installed app or CLI the scan reports.
    var installedVersion: String {
        switch self {
        case .claude: "2.1.354"
        case .codex: "0.177.4"
        case .gemini: "Antigravity 2.3"
        }
    }

    /// Asset name of the product's own icon.
    var icon: String { "Tools/\(rawValue)" }
}
