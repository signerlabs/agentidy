import Foundation

/// One rule set, skill, MCP server or plugin and the tools that use it.
struct SetupItem: Identifiable, Equatable {
    let id: String
    let name: String
    let kind: AssetKind
    let location: String
    let supported: [AITool]
    var enabled: Set<AITool>
}
