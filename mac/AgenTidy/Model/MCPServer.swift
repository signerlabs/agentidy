import Foundation

/// One MCP server as it stands in a settings file.
nonisolated struct MCPServer: Equatable, Sendable {
    let name: String
    let agent: AITool
    /// The settings file, starting with "~" when it is in the home folder.
    let path: String
    let url: URL
    /// The program it runs. Nil for a server on the web.
    var command: String?
    var isOn = true
}
