import Foundation

enum ScanStep: Int, CaseIterable, Identifiable {
    case tools, rules, skills, mcp, plugins

    var id: Self { self }

    var title: String {
        switch self {
        case .tools: "Agents"
        case .rules: "Rules"
        case .skills: "Skills"
        case .mcp: "MCP servers"
        case .plugins: "Plugins"
        }
    }

    /// The kind of configuration this step looks for.
    var kind: AssetKind? {
        switch self {
        case .tools: nil
        case .rules: .rules
        case .skills: .skill
        case .mcp: .mcp
        case .plugins: .plugin
        }
    }
}
