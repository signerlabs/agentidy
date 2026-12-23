import Foundation

nonisolated extension SetupChecker {
    /// `@path` in a rule file pulls in another file. These lead to one that isn't there.
    func missingImports() -> [Finding] {
        scan.ruleFiles.filter { $0.agents.contains(.claude) }.flatMap { file in
            let lines = TextLines(file.content).lines
            // Paths count from the folder of the file, and a link stands in a folder of its own.
            let bases = [file.url, home.place(file.path)].compactMap { $0?.deletingLastPathComponent() }
            return imports(in: lines).compactMap { index, path -> Finding? in
                let bare = path.trimmingCharacters(in: CharacterSet(charactersIn: ".,;:!?)]\"'*_\u{3002}\u{FF0C}\u{FF1B}\u{FF1A}\u{FF09}"))
                let isThere = [path, bare].contains { name in
                    if let place = home.place(name) { home.exists(place) || place.path.hasPrefix("/Volumes/") } else { bases.contains { home.exists($0.appending(path: name)) } }
                }
                guard !isThere, looksLikeFile(bare), !bare.contains(" ") else { return nil }

                let line = lines[index], isAlone = line.trimmingCharacters(in: CharacterSet(charactersIn: " \t-*+")) == "@" + path
                let moved = bases.first.flatMap { newPlace(of: bare, below: $0) }
                let edit = LineEdit(line: index + 1, removed: [line], added: moved.map { [line.replacing("@" + bare, with: "@" + $0)] } ?? [], in: lines)
                return Finding(
                    id: "import:\(file.path):\(bare)", group: .broken, kind: .rules, tools: [.claude],
                    title: "A rule points to a missing file",
                    evidence: [Evidence(tool: only(file.agents), path: file.path, line: index + 1, quote: SecretRemover.mask(line.trimmingCharacters(in: .whitespaces)))],
                    why: moved.map { "\(bare) is gone. There’s a file with the same name at \($0)." } ?? "\(bare) is gone, so Claude Code reads nothing here.",
                    sourceTitle: "Claude Code docs", sourceURL: URL(string: "https://code.claude.com/docs/en/memory#import-additional-files"),
                    // Other words on the line may still matter.
                    isClearCut: moved != nil || isAlone,
                    options: [FixOption(id: "fix", title: moved.map { "Point to \($0)" } ?? "Remove this line", changes: [FileChange(path: file.path, url: file.url, edits: [edit])])]
                )
            }
        }
    }

    /// Leaves out code and comments, which Claude Code does too.
    private func imports(in lines: [String]) -> [(index: Int, path: String)] {
        var fence: String?, isComment = false
        return lines.enumerated().flatMap { index, line -> [(Int, String)] in
            let start = line.trimmingCharacters(in: .whitespaces).prefix(3)
            if let open = fence {
                if start == open { fence = nil }
                return []
            }
            if start == "```" || start == "~~~" {
                fence = String(start)
                return []
            }
            if line.contains("<!--") { isComment = true }
            defer { if line.contains("-->") { isComment = false } }
            if isComment { return [] }
            return line.replacing(/`[^`]*`/, with: "`").matches(of: /(?:^|\s)@((?:\\ |[^\s`])+)/).map { (index, String($0.1).replacing("\\ ", with: " ")) }
        }
    }

    /// Tells a file from a name or a package, such as @ada or @types/node.
    private func looksLikeFile(_ path: String) -> Bool {
        ["~/", "./", "../", "/"].contains(where: path.hasPrefix) || ["md", "mdc", "markdown", "txt"].contains(URL(filePath: path).pathExtension.lowercased())
    }

    /// Looks for the only other file with this name in the project.
    private func newPlace(of path: String, below folder: URL) -> String? {
        let name = URL(filePath: path).lastPathComponent
        // The folders of the agents hold copies and records, and the home folder everything else.
        guard folder.path != home.url.path, !folder.lastPathComponent.hasPrefix("."), name.contains(".") else { return nil }
        var found: [URL] = [], level = [folder], looked = 0
        for _ in 0..<4 {
            var next: [URL] = []
            for child in level.flatMap(home.children) {
                looked += 1
                if looked > 4000 { return nil }
                if child.lastPathComponent == name { found.append(child) }
                if !child.lastPathComponent.hasPrefix("."), !["node_modules", "build", "dist", "vendor", "Pods"].contains(child.lastPathComponent), child.pathExtension.isEmpty, home.isFolder(child) { next.append(child) }
            }
            level = next
        }
        let place = found.count == 1 ? String(found[0].path.dropFirst(folder.path.count + 1)) : ""
        return place.isEmpty || place.contains(" ") ? nil : place
    }
}
