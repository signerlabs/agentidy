import Foundation

/// One rule file, skill, MCP server or plugin in a backup.
nonisolated struct BackupItem: Codable, Identifiable, Equatable, Sendable {
    struct File: Codable, Equatable, Sendable {
        /// Counted from the folder of the skill. Empty for a rule file.
        let path: String
        let data: Data
        var isExecutable = false
    }

    let kind: AssetKind
    let name: String
    let agents: [AITool]
    /// Where it goes, starting with "~". For an MCP server the settings file it stands in.
    let path: String
    /// Other places that lead to the same file or folder.
    var links: [String] = []
    var files: [File] = []
    /// The folder an MCP server is limited to, starting with "~".
    var project: String?
    /// The settings of an MCP server as JSON, without keys.
    var settings: String?
    /// What had to stay on the other Mac: names of keys for a server, files for a skill.
    var missing: [String] = []
    /// The commands that put a plugin on another Mac, one per line.
    var install: String?

    var id: String { [kind.rawValue, path, project ?? "", name].joined(separator: "|") }
}
