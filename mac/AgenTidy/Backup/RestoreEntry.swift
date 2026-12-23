import Foundation

/// One thing from a backup and what bringing it to this Mac would mean.
nonisolated struct RestoreEntry: Identifiable, Equatable, Sendable {
    enum State: Equatable, Sendable {
        case new
        /// Already here, word for word.
        case same
        /// Something else is in its place. That stays, unless the user picks the one from the backup.
        case different
    }

    let item: BackupItem
    /// Where it goes on this Mac, starting with "~".
    let place: String
    let state: State
    /// Empty for MCP servers, which go into a settings file together, and for plugins, which their agent has to install.
    var actions: [FileAction] = []
    /// False when none of the agents that use it is on this Mac.
    var hasAgent = true
    /// False for an MCP server that is limited to a folder this Mac doesn't have.
    var hasProject = true

    var id: String { item.id + "|" + place }
    /// The whole command or address of an MCP server, with everything that changes what it does.
    /// The user has to see it before it can run here.
    var runs: String {
        guard let settings = item.settings.map(RestorePlan.table) else { return "" }
        var parts = [ServerEntry.runs(settings)]
        if settings["command"] != nil, let variables = settings["env"] as? [String: Any] {
            // Those that are keys have a field of their own.
            parts = variables.map { "\($0.key)=\($0.value)" }.filter { !$0.contains("{{key:") }.sorted() + parts
        }
        var text = parts.joined(separator: " ")
        // A program Claude Code asks for the headers.
        if let helper = settings["headersHelper"] as? String { text += "\n" + helper }
        return text.replacing(Backup.homeMark, with: "~").replacing(/\{\{key:([^}]*)\}\}/) { "<\($0.1)>" }
    }
    /// Files in a skill that an agent may run, or that have commands in them which run on their own.
    var scripts: [String] { item.kind == .skill ? item.files.filter { $0.isExecutable || $0.path.contains(/\.(?:sh|py|js|mjs|ts|rb|pl|swift)$/) || runsCommands($0) }.map(\.path) : [] }
    /// The keys to fill in before this server can work.
    var keys: [String] { item.kind == .mcp ? item.missing : [] }
    var canRestore: Bool { state != .same && hasProject && item.kind != .plugin }

    /// Hooks at the top of a skill, and lines like "!`git status`".
    /// https://code.claude.com/docs/en/skills#inject-dynamic-context
    private func runsCommands(_ file: BackupItem.File) -> Bool {
        guard file.path == "SKILL.md", let text = String(validating: file.data, as: UTF8.self) else { return false }
        return text.contains(/!`[^`\n]+`/) || text.contains(/(?m)^```!/) || FrontMatter(of: text).text.contains(/(?m)^hooks:/)
    }
}
