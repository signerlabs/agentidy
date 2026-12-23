import Foundation

nonisolated extension SetupChecker {
    /// Codex stops reading a project's rules after a number of bytes, without saying so.
    func codexLimit() -> [Finding] {
        let file = home[".codex/config.toml"].resolvingSymlinksInPath(), lines = lines(of: file)
        let settings = TOMLText(lines.joined(separator: "\n")), entry = settings.entry("project_doc_max_bytes")
        // Zero turns project rules off, on purpose.
        guard let limit = entry == nil ? 32 * 1024 : entry?.number, limit > 0 else { return [] }

        var evidence: [Evidence] = [], most = 0
        for files in scan.codexReads {
            var total = 0, cut: URL?
            for file in files {
                total += self.lines(of: file).joined(separator: "\n").utf8.count
                if total > limit, cut == nil { cut = file }
            }
            guard let cut else { continue }
            most = max(most, total)
            let quote = Evidence(tool: .codex, path: home.shortPath(cut), quote: "\(kilobytes(total)) of rules, only \(kilobytes(limit)) are read")
            if !evidence.contains(quote) { evidence.append(quote) }
        }
        guard !evidence.isEmpty else { return [] }

        var next = limit
        while next < most { next *= 2 }
        let edit: LineEdit = if let entry {
            LineEdit(line: entry.line, removed: [lines[entry.line - 1]], added: ["project_doc_max_bytes = \(next)"], in: lines)
        } else {
            // Has to stand above the first table.
            LineEdit(line: 1, removed: [], added: ["project_doc_max_bytes = \(next)"], in: lines)
        }
        let path = home.shortPath(home[".codex/config.toml"])
        let change = lines.isEmpty
            ? FileChange(path: path, lines: [DiffLine(id: 0, kind: .added, text: edit.added[0])], action: .create(file, edit.added[0] + "\n"))
            : FileChange(path: path, url: file, edits: [edit])
        return [Finding(
            id: "codex-limit", group: .broken, kind: .rules, tools: [.codex],
            title: "Codex doesn’t read all your rules",
            evidence: Array(evidence.prefix(5)),
            why: "It stops after \(kilobytes(limit)). Whatever comes later in these files is left out.",
            sourceTitle: "Codex docs", sourceURL: URL(string: "https://learn.chatgpt.com/docs/agent-configuration/agents-md"),
            options: [FixOption(id: "fix", title: "Raise the limit to \(kilobytes(next))", changes: [change])]
        )]
    }

    private func kilobytes(_ bytes: Int) -> String { "\((bytes + 1023) / 1024) KB" }
}
