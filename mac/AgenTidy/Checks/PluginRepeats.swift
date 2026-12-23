import Foundation

nonisolated extension SetupChecker {
    /// Skills and MCP servers that a plugin brings along anyway, and servers that were added twice.
    func pluginRepeats() -> [Finding] {
        let plugins = scan.pluginFolders.map { agent, folders in
            (agent, folders.sorted { $0.key < $1.key }.map { PluginContents($0.key, in: $0.value, for: agent, home: home) })
        }
        let contents = Dictionary(uniqueKeysWithValues: plugins)
        return skillsInPlugins(contents) + serversInPlugins(contents) + serversAddedTwice()
    }

    private func skillsInPlugins(_ plugins: [AITool: [PluginContents]]) -> [Finding] {
        scan.skills.compactMap { skill in
            guard skill.places.keys.allSatisfy(isPersonal), let description = skill.frontMatter.values["description"], !description.isEmpty else { return nil }
            var found: [AITool: (plugin: PluginContents, folder: URL)] = [:]
            for agent in skill.agents {
                for plugin in plugins[agent] ?? [] where found[agent] == nil {
                    let same = plugin.skills.first { ($0.about.values["name"] ?? $0.name) == shownName(of: skill) && $0.about.values["description"] == description }
                    // A plugin can also link to the user's own folder.
                    if let same, same.folder.resolvingSymlinksInPath().path != skill.url.path { found[agent] = (plugin, same.folder) }
                }
            }
            let agents = sorted(Set(found.keys))
            guard let first = agents.first.flatMap({ found[$0] }), let changes = taking(skill, from: Set(agents), onlyLostBy: Set(agents)) else { return nil }
            return Finding(
                id: "plugin-skill:\(skill.path)", group: .tidy, kind: .skill, tools: agents,
                title: "The skill \(skill.name) is also in a plugin",
                evidence: [Evidence(tool: only(skill.agents), path: skill.path, quote: summary(of: skill))] + agents.compactMap { agent in
                    found[agent].map { Evidence(tool: agent, path: home.shortPath($0.folder), quote: "Comes with the plugin \($0.plugin.name)") }
                },
                why: "The plugin \(first.plugin.name) brings the same skill and keeps it up to date.",
                sourceTitle: "\(agents[0].name) docs", sourceURL: Self.pluginDocs[agents[0]],
                // The own copy may have been changed.
                isClearCut: found.values.allSatisfy { isSame(skill.url, $0.folder) },
                options: [FixOption(id: "fix", title: "Use the plugin’s", changes: changes)]
            )
        }
    }

    /// Claude Code notices this itself and connects once.
    private func serversInPlugins(_ plugins: [AITool: [PluginContents]]) -> [Finding] {
        let settings = TOMLText(lines(of: home[".codex/config.toml"]).joined(separator: "\n"))
        return scan.servers.filter { $0.isOn && $0.agent != .claude && $0.project == nil }.compactMap { server in
            guard let connection = connection(server.table) else { return nil }
            for plugin in plugins[server.agent] ?? [] {
                for (name, other) in plugin.servers.sorted(by: { $0.key < $1.key }) where self.connection(other) == connection {
                    if other["enabled"] as? Bool == false || other["disabled"] as? Bool == true { continue }
                    if server.agent == .codex {
                        // With the same name, Codex only starts the user's own.
                        if name == server.name || settings.entry("enabled", in: ["plugins", plugin.id, "mcp_servers", name])?.value == "false" { continue }
                    }
                    guard let off = ServerSwitch.option(turningOff: [server]) else { return nil }
                    return Finding(
                        id: "plugin-server:\(server.path):\(server.name)", group: .tidy, kind: .mcp, tools: [server.agent],
                        title: "\(server.name) runs twice in \(server.agent.name)",
                        evidence: [Evidence(tool: server.agent, path: server.path, quote: server.runs), Evidence(tool: server.agent, path: "Plugin \(plugin.name)", quote: server.runs)],
                        why: "The plugin \(plugin.name) starts the same server, so \(server.agent.name) gets all of its tools twice.",
                        sourceTitle: "\(server.agent.name) docs", sourceURL: Self.pluginDocs[server.agent], isClearCut: false, options: [off]
                    )
                }
            }
            return nil
        }
    }

    /// One server under two names, both added by the user.
    private func serversAddedTwice() -> [Finding] {
        let own = scan.servers.filter { $0.isOn && ["~/.claude.json", "~/.codex/config.toml", "~/.gemini/config/mcp_config.json"].contains($0.path) && ($0.project == nil || $0.path == "~/.claude.json") }
        var groups: [[MCPServer]] = []
        for server in own where connection(server.table) != nil {
            if let index = groups.firstIndex(where: { $0[0].agent == server.agent && $0[0].project == server.project && $0[0].settings == server.settings }) {
                groups[index].append(server)
            } else {
                groups.append([server])
            }
        }
        return groups.filter { $0.count > 1 }.compactMap { servers in
            guard let off = ServerSwitch.option(turningOff: Array(servers.dropFirst())) else { return nil }
            let place = ([servers[0].path] + [servers[0].project].compactMap { $0 }).joined(separator: ":")
            return Finding(
                id: "same-server:\(place):" + servers.map(\.name).joined(separator: ":"), group: .tidy, kind: .mcp, tools: [servers[0].agent],
                title: servers.count == 2 ? "\(servers[0].name) and \(servers[1].name) are the same server" : "\(servers.count) servers are the same one",
                evidence: servers.map { Evidence(tool: $0.agent, path: $0.path, quote: "\($0.name): \($0.runs)") },
                why: "All of their settings match, so \(servers[0].agent.name) gets the same tools under both names.",
                sourceTitle: "\(servers[0].agent.name) docs", sourceURL: Self.serverDocs[servers[0].agent], isClearCut: false, options: [off]
            )
        }
    }

    /// Everything that decides what a server runs and with which keys. Nil when that depends on where it stands.
    private func connection(_ settings: [String: Any]) -> String? {
        let beside = ["type", "enabled", "disabled", "required", "description", "timeout", "timeoutSeconds", "startup_timeout_sec", "tool_timeout_sec"]
        var settings = settings.filter { key, value in
            !beside.contains(key) && (value as? [Any])?.isEmpty != true && (value as? [String: Any])?.isEmpty != true
        }
        if let address = settings.removeValue(forKey: "serverUrl") { settings["url"] = address }
        guard settings["command"] is String || settings["url"] is String else { return nil }
        let text = JSONText.write(settings)
        return text.contains("\"./") || text.contains("\"../") || text.contains("${") ? nil : text
    }

    private static let pluginDocs: [AITool: URL] = [
        .claude: URL(string: "https://code.claude.com/docs/en/plugins")!,
        .codex: URL(string: "https://learn.chatgpt.com/docs/plugins")!,
        .gemini: URL(string: "https://antigravity.google/docs/plugins")!
    ]
}
