import Foundation

nonisolated extension SetupChecker {
    /// MCP servers that can't start because their program isn't on this Mac.
    func missingPrograms() -> [Finding] {
        scan.servers.compactMap { server in
            guard server.isOn, let command = server.command, programs.isMissing(command) == true else { return nil }
            let lines = lines(of: server.url)
            guard let start = start(of: server, in: lines),
                  let line = lines[start...].firstIndex(where: { $0.contains("\"\(command)\"") || $0.contains("'\(command)'") })
            else { return nil }

            let newPlace = programs.newPlace(of: command)
            let fix: (title: String, edit: LineEdit)? = if let newPlace {
                ("Use \(home.shortPath(newPlace))", LineEdit(line: line + 1, removed: [lines[line]], added: [lines[line].replacing(command, with: newPlace.path)], in: lines))
            } else {
                turnOff(server, from: start, in: lines)
            }
            guard let fix else { return nil }

            let program = command.split(separator: "/").last.map(String.init) ?? command
            return Finding(
                id: "program:\(server.path):\(server.name)", group: .broken, kind: .mcp, tools: [server.agent],
                title: "\(server.name) can’t start in \(server.agent.name)",
                evidence: [Evidence(tool: server.agent, path: server.path, line: line + 1, quote: SecretRemover.mask(lines[line].trimmingCharacters(in: .whitespaces)))],
                why: newPlace == nil
                    ? "This Mac doesn’t have \(program). If you still need this server, install \(program) and scan again."
                    : "\(program) isn’t in that folder anymore. This Mac has it somewhere else.",
                sourceTitle: "\(server.agent.name) docs", sourceURL: Self.serverDocs[server.agent],
                isClearCut: newPlace != nil,
                options: [FixOption(id: "fix", title: fix.title, changes: [FileChange(path: server.path, url: server.url, edits: [fix.edit])])]
            )
        }
    }

    private static let serverDocs: [AITool: URL] = [
        .claude: URL(string: "https://code.claude.com/docs/en/mcp")!,
        .codex: URL(string: "https://learn.chatgpt.com/docs/extend/mcp")!,
        .gemini: URL(string: "https://antigravity.google/docs/mcp")!
    ]

    /// The line that opens the server's settings. Nil when several look the same.
    private func start(of server: MCPServer, in lines: [String]) -> Int? {
        if server.agent == .codex {
            let tables = TOMLText(lines.joined(separator: "\n")).tables.filter { $0.name == ["mcp_servers", server.name] }
            return tables.count == 1 ? tables[0].line - 1 : nil
        }
        let found = lines.indices.filter { lines[$0].trimmingCharacters(in: .whitespaces).replacing(/\s*:\s*/, with: ":") == "\"\(server.name)\":{" }
        return found.count == 1 ? found[0] : nil
    }

    private func turnOff(_ server: MCPServer, from start: Int, in lines: [String]) -> (title: String, edit: LineEdit)? {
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
    private func end(of start: Int, indent: String, in lines: [String]) -> Int? {
        lines[(start + 1)...].firstIndex { $0 == indent + "}" || $0 == indent + "}," }
    }
}
