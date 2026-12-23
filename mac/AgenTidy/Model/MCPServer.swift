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
    /// The folder it is limited to. Nil for one that works everywhere.
    var project: String?
    /// Everything that is set for it, as JSON. May hold keys, so this never leaves the Mac.
    var settings = "{}"

    var table: [String: Any] { (try? JSONSerialization.jsonObject(with: Data(settings.utf8))) as? [String: Any] ?? [:] }

    /// The whole command or address without keys, to show or to send.
    var runs: String {
        var stripper = KeyStripper(server: name)
        return ServerEntry.runs(stripper.strip(table)).replacing(/\{\{key:[^}]*\}\}/, with: SecretRemover.placeholder)
    }
}
