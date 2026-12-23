import Foundation

/// Turns an MCP server off in the settings file it stands in.
nonisolated enum ServerSwitch {
    /// What to show and do for it. Nil when its place in the file isn't certain.
    static func change(turningOff server: MCPServer) -> (title: String, change: FileChange)? {
        guard let lines = TextFile(server.url).map({ TextLines($0.text).lines }), let off = turnOff(server, in: lines) else { return nil }
        return (off.title, FileChange(path: server.path, url: server.url, edits: [off.edit]))
    }

    /// The line that opens the server's settings. Nil when several look the same.
    static func start(of server: MCPServer, in lines: [String]) -> Int? {
        if server.agent == .codex {
            let tables = TOMLText(lines.joined(separator: "\n")).tables.filter { $0.name == ["mcp_servers", server.name] }
            return tables.count == 1 ? tables[0].line - 1 : nil
        }
        let found = lines.indices.filter { lines[$0].trimmingCharacters(in: .whitespaces).replacing(/\s*:\s*/, with: ":") == "\"\(server.name)\":{" }
        return found.count == 1 ? found[0] : nil
    }

    static func turnOff(_ server: MCPServer, in lines: [String]) -> (title: String, edit: LineEdit)? {
        guard let start = start(of: server, in: lines) else { return nil }
        let indent = String(lines[start].prefix { $0 == " " || $0 == "\t" })
        switch server.agent {
        case .codex:
            let isSet = lines[(start + 1)...].prefix { !$0.hasPrefix("[") }.contains { $0.contains(/^\s*enabled\s*=/) }
            return isSet ? nil : ("Turn \(server.name) off", LineEdit(line: start + 2, removed: [], added: [indent + "enabled = false"], in: lines))
        case .gemini:
            guard let end = end(of: start, indent: indent, in: lines), !lines[start...end].contains(where: { $0.contains("\"disabled\"") }) else { return nil }
            let inner = String(lines[start + 1].prefix { $0 == " " || $0 == "\t" })
            return ("Turn \(server.name) off", LineEdit(line: start + 2, removed: [], added: [inner + "\"disabled\": true,"], in: lines))
        case .claude:
            // Claude Code has no switch for this in the file itself.
            guard let end = end(of: start, indent: indent, in: lines) else { return nil }
            var removed = Array(lines[start...end]), added: [String] = [], first = start
            if !lines[end].hasSuffix(","), start > 0, lines[start - 1].hasSuffix(",") {
                // The last of several: the one before it is the last now.
                first -= 1
                removed.insert(lines[first], at: 0)
                added = [String(lines[first].dropLast())]
            }
            return ("Remove \(server.name)", LineEdit(line: first + 1, removed: removed, added: added, in: lines))
        }
    }

    /// The line that closes the block, in a file with one thing per line.
    private static func end(of start: Int, indent: String, in lines: [String]) -> Int? {
        lines[(start + 1)...].firstIndex { $0 == indent + "}" || $0 == indent + "}," }
    }
}
