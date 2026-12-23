import Foundation

nonisolated extension SetupChecker {
    /// Claude Code skips AGENTS.md in a folder that also has a CLAUDE.md.
    func unreadRules() -> [Finding] {
        guard scan.installs[.claude] != nil, home.text(of: home[".claude/settings.json"])?.contains("\"claude-md-and-agents-md\"") != true else { return [] }
        return folders.compactMap { folder in
            let agentsFile = folder.appending(path: "AGENTS.md")
            let claudeFiles = ["CLAUDE.md", ".claude/CLAUDE.md", "CLAUDE.local.md"].map { folder.appending(path: $0) }
            let texts = claudeFiles.map { home.text(of: $0) }
            guard let rules = home.text(of: agentsFile), let index = texts.firstIndex(where: { $0 != nil }), let text = texts[index] else { return nil }
            // One is a link or a copy of the other, or says to read it.
            if texts.contains(where: { $0 == rules || $0?.contains("AGENTS.md") == true }) { return nil }

            let file = claudeFiles[index].resolvingSymlinksInPath()
            // A link would need a different path, or lead to rules that serve other folders too.
            guard file.path == claudeFiles[index].path || file.deletingLastPathComponent().path == folder.path else { return nil }
            let lines = TextLines(text).lines, line = lines[0].isEmpty ? ["@AGENTS.md"] : ["@AGENTS.md", ""]
            let edit = LineEdit(line: 1, removed: [], added: index == 1 ? line.map { $0.replacing("@", with: "@../") } : line, in: lines)
            return Finding(
                id: "unread:\(home.shortPath(folder))", group: .broken, kind: .rules, tools: [.claude],
                title: "Claude Code skips AGENTS.md in \(folder.lastPathComponent)",
                evidence: [Evidence(path: home.shortPath(agentsFile), quote: opening(of: rules)), Evidence(tool: .claude, path: home.shortPath(claudeFiles[index]), quote: opening(of: text))],
                why: "When a folder has both files, it only reads CLAUDE.md.",
                sourceTitle: "Claude Code docs", sourceURL: URL(string: "https://code.claude.com/docs/en/memory#agents-md"),
                isClearCut: false,
                options: [FixOption(id: "fix", title: "Let CLAUDE.md include AGENTS.md", changes: [FileChange(path: home.shortPath(claudeFiles[index]), url: file, edits: [edit])])]
            )
        }
    }

    /// The first line that says something.
    private func opening(of text: String) -> String {
        let lines = TextLines(text).lines.map { $0.trimmingCharacters(in: .whitespaces) }
        let line = lines.first { !$0.isEmpty && !$0.hasPrefix("#") && !$0.hasPrefix("<!--") && !$0.hasPrefix("---") } ?? lines.first { !$0.isEmpty } ?? ""
        return SecretRemover.mask(line.count > 160 ? line.prefix(160) + "…" : line)
    }
}
