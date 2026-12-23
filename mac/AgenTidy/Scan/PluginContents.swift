import Foundation

/// The skills and MCP servers that a plugin brings along.
/// - Claude Code: https://code.claude.com/docs/en/plugins/manifest-reference
/// - Codex: https://developers.openai.com/plugins/build/plugins
/// - Antigravity: https://antigravity.google/docs/build-plugins
nonisolated struct PluginContents {
    /// Such as "office@company". The marketplace is missing for Antigravity.
    let id: String
    private(set) var skills: [(folder: URL, name: String, about: FrontMatter)] = []
    private(set) var servers: [String: [String: Any]] = [:]

    var name: String { id.split(separator: "@").first.map(String.init) ?? id }

    init(_ id: String, in folder: URL, for agent: AITool, home: HomeFolder) {
        self.id = id
        let places = switch agent {
        case .claude: [".claude-plugin/plugin.json"]
        case .codex: ["plugin.json", ".codex-plugin/plugin.json", ".claude-plugin/plugin.json"]
        case .gemini: [".antigravity-plugin/plugin.json", "plugin.json"]
        }
        let own = places.lazy.compactMap { home.json(at: folder.appending(path: $0)) }.first
        guard let manifest = own ?? (agent == .claude ? Self.marketplaceEntry(for: id, home: home) : nil) else { return }
        let isPortable = (manifest["$schema"] as? String)?.contains("agent-plugins.org") == true

        // Without a manifest of its own, a plugin may be one of several that share a folder. Then only its own skills count.
        let listed = isPortable ? [] : Self.paths(manifest["skills"])
        for path in own == nil && !listed.isEmpty ? listed : ["skills"] + listed { addSkills(from: folder.appending(path: path), home: home) }
        if agent == .claude, listed.isEmpty, !home.exists(folder.appending(path: "skills")) { addSkill(folder, named: name, home: home) }

        let files = switch agent {
        case .claude: [".mcp.json"]
        case .codex: ["mcp.json", ".mcp.json"]
        case .gemini: [isPortable ? "mcp.json" : "mcp_config.json"]
        }
        if let settings = files.lazy.compactMap({ home.json(at: folder.appending(path: $0)) }).first { addServers(settings) }
        guard agent != .gemini else { return }
        let declared = manifest["mcpServers"]
        for path in Self.paths(declared) { addServers(home.json(at: folder.appending(path: path)) ?? [:]) }
        for case let settings as [String: Any] in declared as? [Any] ?? [declared as Any] { addServers(settings) }
    }

    private mutating func addSkills(from folder: URL, home: HomeFolder) {
        addSkill(folder, named: folder.standardizedFileURL.lastPathComponent, home: home)
        for child in home.children(of: folder) { addSkill(child, named: child.lastPathComponent, home: home) }
    }

    private mutating func addSkill(_ folder: URL, named name: String, home: HomeFolder) {
        guard let text = home.text(of: folder.appending(path: "SKILL.md")) else { return }
        skills.append((folder.standardizedFileURL, name, FrontMatter(of: text)))
    }

    private mutating func addServers(_ settings: [String: Any]) {
        for (name, server) in settings["mcpServers"] as? [String: Any] ?? settings {
            if let server = server as? [String: Any] { servers[name] = server }
        }
    }

    /// One path or a list of them. None may lead out of the plugin.
    private static func paths(_ value: Any?) -> [String] {
        ((value as? String).map { [$0] } ?? (value as? [Any] ?? []).compactMap { $0 as? String }).filter { !$0.contains("..") && !$0.hasPrefix("/") && !$0.contains("://") }
    }

    private static func marketplaceEntry(for id: String, home: HomeFolder) -> [String: Any]? {
        let parts = id.split(separator: "@")
        guard parts.count == 2 else { return nil }
        let list = home.json(at: home[".claude/plugins/marketplaces/\(parts[1])/.claude-plugin/marketplace.json"])
        return (list?["plugins"] as? [[String: Any]])?.first { $0["name"] as? String == String(parts[0]) }
    }
}
