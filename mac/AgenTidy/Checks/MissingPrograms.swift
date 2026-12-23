import Foundation

nonisolated extension SetupChecker {
    /// MCP servers that can't start because their program isn't on this Mac.
    func missingPrograms() -> [Finding] {
        scan.servers.compactMap { server in
            guard server.isOn, let command = server.command, programs.isMissing(command) == true else { return nil }
            let lines = lines(of: server.url)
            guard let start = ServerSwitch.start(of: server, in: lines),
                  let line = lines[start...].firstIndex(where: { $0.contains("\"\(command)\"") || $0.contains("'\(command)'") })
            else { return nil }

            let newPlace = programs.newPlace(of: command)
            let fix: (title: String, edit: LineEdit)? = if let newPlace {
                ("Use \(home.shortPath(newPlace))", LineEdit(line: line + 1, removed: [lines[line]], added: [lines[line].replacing(command, with: newPlace.path)], in: lines))
            } else {
                ServerSwitch.turnOff(server, in: lines)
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

    static let serverDocs: [AITool: URL] = [
        .claude: URL(string: "https://code.claude.com/docs/en/mcp")!,
        .codex: URL(string: "https://learn.chatgpt.com/docs/extend/mcp")!,
        .gemini: URL(string: "https://antigravity.google/docs/mcp")!
    ]
}
