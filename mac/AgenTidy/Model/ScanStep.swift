import Foundation

enum ScanStep: Int, CaseIterable, Identifiable {
    case tools, rules, skills, mcp, plugins

    var id: Self { self }

    var title: String {
        switch self {
        case .tools: "Finding AI tools"
        case .rules: "Reading rules"
        case .skills: "Checking skills"
        case .mcp: "Checking MCP servers"
        case .plugins: "Checking plugins"
        }
    }

    var doneTitle: String {
        switch self {
        case .tools: "AI tools"
        case .rules: "Rule files"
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
