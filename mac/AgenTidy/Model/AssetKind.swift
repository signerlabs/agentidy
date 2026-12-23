import Foundation

/// The kinds of configuration AgenTidy reads.
nonisolated enum AssetKind: String, CaseIterable, Codable, Identifiable {
    case rules, skill, mcp, plugin

    var id: Self { self }

    var name: String {
        switch self {
        case .rules: "Rules"
        case .skill: "Skill"
        case .mcp: "MCP server"
        case .plugin: "Plugin"
        }
    }

    var pluralName: String {
        switch self {
        case .rules: "Rules"
        case .skill: "Skills"
        case .mcp: "MCP servers"
        case .plugin: "Plugins"
        }
    }

    var symbol: String {
        switch self {
        case .rules: "text.page"
        case .skill: "wand.and.stars"
        case .mcp: "powerplug"
        case .plugin: "puzzlepiece.extension"
        }
    }
}
