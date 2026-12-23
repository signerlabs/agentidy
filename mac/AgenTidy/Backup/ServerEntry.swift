import Foundation

/// One MCP server with all its settings, as an agent keeps it outside of any project's own files.
nonisolated struct ServerEntry {
    let name: String
    let agent: AITool
    /// The settings file.
    let url: URL
    /// The only folder Claude Code uses it in, if it is limited to one.
    var project: String?
    var settings: [String: Any]

    // MARK: Reading

    static func all(in home: HomeFolder, for tools: Set<AITool>) -> [ServerEntry] {
        var entries: [ServerEntry] = []
        func add(_ servers: Any?, for agent: AITool, from url: URL, project: String? = nil) {
            for (name, settings) in (servers as? [String: Any] ?? [:]).sorted(by: { $0.key < $1.key }) {
                if let settings = settings as? [String: Any] { entries.append(ServerEntry(name: name, agent: agent, url: url, project: project, settings: settings)) }
            }
        }
        if tools.contains(.claude) {
            let url = file(for: .claude, in: home), settings = home.json(at: url)
            add(settings?["mcpServers"], for: .claude, from: url)
            for (project, settings) in (settings?["projects"] as? [String: Any] ?? [:]).sorted(by: { $0.key < $1.key }) {
                add((settings as? [String: Any])?["mcpServers"], for: .claude, from: url, project: project)
            }
        }
        if tools.contains(.codex) {
            let url = file(for: .codex, in: home)
            add(TextFile(url).flatMap { codexServers(in: TOMLText($0.text)) }, for: .codex, from: url)
        }
        if tools.contains(.gemini) {
            let url = file(for: .gemini, in: home)
            add(home.json(at: url)?["mcpServers"], for: .gemini, from: url)
        }
        return entries
    }

    static func file(for agent: AITool, in home: HomeFolder) -> URL {
        switch agent {
        case .claude: home[".claude.json"]
        case .codex: home[".codex/config.toml"]
        case .gemini: home[".gemini/config/mcp_config.json"]
        }
    }

    static func codexServers(in text: TOMLText) -> [String: Any] {
        var servers: [String: [String: Any]] = [:]
        for table in text.tables.map(\.name) where table.count >= 2 && table[0] == "mcp_servers" && servers[table[1]] == nil { servers[table[1]] = [:] }
        for entry in text.entries where entry.table.count >= 2 && entry.table[0] == "mcp_servers" {
            guard let value = TOMLValue.read(entry.value) else { continue }
            servers[entry.table[1], default: [:]].set(Array(entry.table[2...]) + [entry.key], to: value)
        }
        return servers
    }

    // MARK: Writing

    /// Puts servers into a settings file and leaves the rest of it alone. Nil when the file can't be understood.
    static func action(putting entries: [ServerEntry], in url: URL, home: HomeFolder) -> FileAction? {
        let old = TextFile(url)?.text
        if old == nil, home.exists(url) { return nil }
        guard let new = url.pathExtension == "toml" ? toml(old ?? "", with: entries) : json(old ?? "", with: entries) else { return nil }
        guard let old else { return .create(url, new) }
        return .edit(url, LineEdit.edits(from: TextLines(old).lines, to: TextLines(new).lines))
    }

    private static func json(_ old: String, with entries: [ServerEntry]) -> String? {
        let isBlank = old.allSatisfy(\.isWhitespace)
        guard var text = JSONText(isBlank ? "{}\n" : old) else { return nil }
        for entry in entries {
            let place = entry.project.map { ["projects", $0] } ?? []
            guard text.set(place + ["mcpServers", entry.name], to: entry.settings) else { return nil }
        }
        return text.text
    }

    private static func toml(_ old: String, with entries: [ServerEntry]) -> String? {
        var lines = TextLines(old).lines
        for entry in entries {
            let name = ["mcp_servers", entry.name]
            // Backwards, so the numbers of the lines above still hold.
            let text = TOMLText(lines.joined(separator: "\n"))
            for (index, table) in text.tables.enumerated().reversed() where table.name.starts(with: name) {
                let next = text.tables.dropFirst(index + 1).first.map { $0.line - 1 } ?? lines.count
                // Blank lines and comments above the next table belong to that one.
                let end = lines[table.line..<max(next, table.line)].lastIndex { !$0.allSatisfy(\.isWhitespace) && !$0.hasPrefix("#") } ?? table.line - 1
                let start = table.line - 1
                lines.removeSubrange(start...end)
                // Without a gap where it was.
                if start > 0, start < lines.count, lines[start - 1].allSatisfy(\.isWhitespace), lines[start].allSatisfy(\.isWhitespace) { lines.remove(at: start) }
            }
            // Written in one line at the top of the file, where a table can't take over.
            if TOMLText(lines.joined(separator: "\n")).entries.contains(where: { ($0.table + [$0.key]).starts(with: name) }) { return nil }
            while lines.last?.allSatisfy(\.isWhitespace) == true { lines.removeLast() }
            if !lines.isEmpty { lines.append("") }
            lines += TOMLValue.write(entry.settings, named: name).components(separatedBy: "\n") + [""]
        }
        return lines.joined(separator: "\n")
    }

    // MARK: Showing

    /// The whole command it runs, or its address.
    static func runs(_ settings: [String: Any]) -> String {
        if let command = settings["command"] as? String {
            return ([command] + (settings["args"] as? [Any] ?? []).map { "\($0)" }).map { $0.contains(/[\s"']/) ? "'\($0)'" : $0 }.joined(separator: " ")
        }
        return ["url", "serverUrl", "httpUrl"].lazy.compactMap { settings[$0] as? String }.first ?? ""
    }
}

nonisolated private extension [String: Any] {
    mutating func set(_ path: [String], to value: Any) {
        guard let first = path.first else { return }
        if path.count == 1 { return self[first] = value }
        var inner = self[first] as? [String: Any] ?? [:]
        inner.set(Array(path.dropFirst()), to: value)
        self[first] = inner
    }
}
