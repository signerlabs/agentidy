import Foundation

nonisolated extension SetupChecker {
    /// Keys in a project's `.mcp.json`, which is made to be shared.
    func keysInProjects() -> [Finding] {
        folders.compactMap { folder in
            let file = folder.appending(path: ".mcp.json"), path = home.shortPath(file)
            guard scan.installs[.claude] != nil, isShared(file, in: folder) else { return nil }
            let lines = lines(of: file), profile = home[".zshenv"].resolvingSymlinksInPath()
            var edits: [LineEdit] = [], evidence: [Evidence] = [], exports: [String] = []
            for (index, line) in lines.enumerated() {
                guard let match = line.wholeMatch(of: /(\s*"([A-Z][A-Z0-9_]*)"\s*:\s*")([^"\\$']+)(",?\s*)/), SecretRemover.clean(line) != line else { continue }
                let name = String(match.2)
                // Somewhere else the same name may stand for another key.
                if [".zshenv", ".zprofile", ".zshrc"].contains(where: { home.text(of: home[$0])?.contains(name + "=") == true }) || exports.contains(where: { $0.contains(name + "=") }) { return nil }
                edits.append(LineEdit(line: index + 1, removed: [line], added: ["\(match.1)${\(name)}\(match.4)"], in: lines))
                evidence.append(Evidence(tool: .claude, path: path, line: index + 1, quote: SecretRemover.mask(line.trimmingCharacters(in: .whitespaces))))
                exports.append("export \(name)='\(match.3)'")
            }
            guard !edits.isEmpty, usesZsh else { return nil }

            let profileLines = self.lines(of: profile)
            let profileChange = if profileLines.isEmpty {
                FileChange(path: "~/.zshenv", lines: exports.enumerated().map { DiffLine(id: $0, kind: .added, text: SecretRemover.mask($1)) }, action: .create(profile, exports.joined(separator: "\n") + "\n"))
            } else {
                // Before the empty text after the last line break, or after a last line without one.
                FileChange(path: "~/.zshenv", url: profile, edits: [LineEdit(line: profileLines.last == "" ? profileLines.count : profileLines.count + 1, removed: [], added: exports, in: profileLines)])
            }
            return Finding(
                id: "key:\(path)", group: .tidy, kind: .mcp, tools: [.claude],
                title: edits.count == 1 ? "A key in a shared file" : "\(edits.count) keys in a shared file",
                evidence: evidence,
                why: "Anyone with a copy of \(folder.lastPathComponent) gets it. If it was ever pushed, get a new one too. The fix works in new Terminal windows.",
                sourceTitle: "Claude Code docs", sourceURL: URL(string: "https://code.claude.com/docs/en/mcp#environment-variable-expansion-in-mcp-json"),
                isClearCut: false,
                options: [FixOption(id: "fix", title: "Move it to your own settings", changes: [FileChange(path: path, url: file.resolvingSymlinksInPath(), edits: edits), profileChange])]
            )
        }
    }

    /// Keys in rules, which go to the model with everything else.
    func keysInRules() -> [Finding] {
        scan.ruleFiles.compactMap { file in
            let lines = TextLines(file.content).lines
            let edits = lines.enumerated().compactMap { index, line in
                let cleaned = SecretRemover.replacingKnownKeys(in: line, with: "[ask me for this key]")
                return cleaned == line ? nil : LineEdit(line: index + 1, removed: [line], added: [cleaned], in: lines)
            }
            guard !edits.isEmpty else { return nil }
            return Finding(
                id: "key:\(file.path)", group: .tidy, kind: .rules, tools: sorted(file.agents),
                title: edits.count == 1 ? "A key in your rules" : "\(edits.count) keys in your rules",
                evidence: edits.map { Evidence(tool: only(file.agents), path: file.path, line: $0.line, quote: SecretRemover.mask($0.removed[0].trimmingCharacters(in: .whitespaces))) },
                why: "Your agent sends it to the model in every conversation, and anyone with a copy of this file has it.",
                isClearCut: false,
                options: [FixOption(id: "fix", title: "Take it out", changes: [FileChange(path: file.path, url: file.url, edits: edits)])]
            )
        }
    }

    private var usesZsh: Bool { ProcessInfo.processInfo.environment["SHELL"].map { $0.hasSuffix("/zsh") } ?? true }

    /// In a repository, and not kept out of it.
    private func isShared(_ file: URL, in folder: URL) -> Bool {
        let parents = home.folders(downTo: folder)
        guard home.exists(file), let top = parents.lastIndex(where: { home.exists($0.appending(path: ".git")) }) else { return false }
        return !parents[top...].contains { home.text(of: $0.appending(path: ".gitignore"))?.contains(".mcp.json") == true }
    }
}
