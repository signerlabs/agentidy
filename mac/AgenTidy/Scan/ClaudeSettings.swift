import Foundation

/// What Claude Code's settings say about variables, servers and skills, for the user and for single folders.
/// https://code.claude.com/docs/en/settings-reference
nonisolated struct ClaudeSettings {
    /// Settings that count everywhere.
    private let general: [[String: Any]]
    /// Settings of the folders it was used in, and the folders above.
    private let folders: [(path: String, settings: [String: Any])]
    /// What it notes about each of these folders itself.
    private let notes: [String: [String: Any]]

    init(home: HomeFolder, folders: [URL]) {
        general = [home[".claude/settings.json"], URL(filePath: "/Library/Application Support/ClaudeCode/managed-settings.json")].compactMap(home.json)
        self.folders = folders.flatMap { folder in
            [".claude/settings.json", ".claude/settings.local.json"].compactMap { home.json(at: folder.appending(path: $0)) }.map { (folder.path, $0) }
        }
        notes = home.json(at: home[".claude.json"])?["projects"] as? [String: [String: Any]] ?? [:]
    }

    private var all: [[String: Any]] { general + folders.map(\.settings) }

    /// The variables it sets for itself and for everything it starts.
    var variables: Set<String> { Set(all.flatMap { ($0["env"] as? [String: Any] ?? [:]).keys }) }

    /// Skills that are turned off, or that it only sees by name.
    var quietSkills: Set<String> {
        Set(all.flatMap { ($0["skillOverrides"] as? [String: Any] ?? [:]).filter { $0.value as? String != "on" }.keys })
    }

    /// How each skill is listed where the settings say so: "name-only", "user-invocable-only" or "off".
    var skillListing: [String: String] {
        all.reduce(into: [:]) { listing, settings in
            for (name, value) in settings["skillOverrides"] as? [String: Any] ?? [:] where listing[name] == nil && value as? String != "on" { listing[name] = value as? String }
        }
    }

    /// Whether it reads CLAUDE.md, AGENTS.md or both, where the user chose. It ignores this in a project's settings.
    /// https://code.claude.com/docs/en/memory#choose-which-instruction-files-load
    var instructionFiles: String? {
        // What an organization set comes last here, and wins.
        general.reversed().lazy.compactMap { settings in
            let plugins = settings["pluginConfigs"] as? [String: Any] ?? [:]
            return ["cc-plugin-agents-md@builtin", "agents-md@builtin"].lazy.compactMap { name in
                ((plugins[name] as? [String: Any])?["options"] as? [String: Any])?["instructionFiles"] as? String
            }.first
        }.first
    }

    /// False for a server that was turned off or never approved.
    func uses(_ server: MCPServer) -> Bool {
        let denied = general.flatMap { $0["deniedMcpServers"] as? [[String: Any]] ?? [] }.contains { $0["serverName"] as? String == server.name }
        if denied { return false }
        guard let project = server.project else {
            // Only off for good when it's off in every folder.
            return notes.isEmpty || !notes.values.allSatisfy { list("disabledMcpServers", in: $0).contains(server.name) }
        }
        guard server.url.lastPathComponent == ".mcp.json" || server.path.hasSuffix("/.mcp.json") else {
            return !list("disabledMcpServers", in: notes[project] ?? [:]).contains(server.name)
        }
        // A server that came with a project waits for the user's approval.
        let near = general + folders.filter { $0.path == project || $0.path.hasPrefix(project + "/") }.map(\.settings) + [notes[project] ?? [:]]
        if near.contains(where: { list("disabledMcpjsonServers", in: $0).contains(server.name) }) { return false }
        return near.contains { $0["enableAllProjectMcpServers"] as? Bool == true || list("enabledMcpjsonServers", in: $0).contains(server.name) }
    }

    private func list(_ key: String, in settings: [String: Any]) -> [String] { settings[key] as? [String] ?? [] }
}
