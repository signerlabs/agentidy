import Foundation

/// One question to an AI: some files to check, next to the ones an agent reads along with them.
nonisolated struct CheckPart: Sendable {
    var files: [CheckInput.Document]
    /// How many of `files`, from the first on, are only there to compare with. They have a part of their own.
    var shared = 0
    var skills: [CheckInput.Document] = []
    var servers: [MCPServer] = []

    /// Everything that is checked in this part.
    var ownPaths: Set<String> { Set(files.dropFirst(shared).map(\.path) + skills.map(\.path) + servers.map(\.path)) }

    // MARK: The message

    /// Every file, skill and server is fenced with a marker that its authors cannot have guessed.
    func message(marker: String = UUID().uuidString) -> String {
        func numbered(_ tag: String, _ documents: [CheckInput.Document], from first: Int) -> [String] {
            documents.enumerated().map { index, document in
                let lines = TextLines(document.content).lines
                let note = first + index <= shared ? " shared=\"yes\"" : ""
                return "<\(tag) \(marker) number=\"\(first + index)\" path=\"\(document.path)\" read_by=\"\(document.readers)\" lines=\"\(lines.count)\"\(note)>\n\(Self.numbered(lines))\n</\(tag) \(marker)>"
            }
        }
        let parts = numbered("file", files, from: 1) + numbered("skill", skills, from: files.count + 1) + servers.enumerated().map { index, server in
            "<server \(marker) number=\"\(files.count + skills.count + index + 1)\" path=\"\(server.path)\" used_by=\"\(server.agent.name)\">\n\(CheckInput.line(server))\n</server \(marker)>"
        }
        return "Check \(summary).\n\n" + parts.joined(separator: "\n\n")
    }

    static func numbered(_ lines: [String]) -> String { lines.enumerated().map { "\($0 + 1)\t\($1)" }.joined(separator: "\n") }

    private var summary: String {
        if skills.isEmpty, servers.isEmpty { return files.count == 1 ? "these rules" : "these \(files.count) files" }
        let counts = [(files.count, "file"), (skills.count, "skill"), (servers.count, "MCP server")].filter { $0.0 > 0 }
        return "what follows: " + counts.map { "\($0) \($1)\($0 == 1 ? "" : "s")" }.joined(separator: ", ")
    }
}

nonisolated extension CheckInput.Document {
    var readers: String { AITool.allCases.filter(agents.contains).map(\.name).joined(separator: ", ") }
}

// MARK: Splitting

nonisolated extension CheckInput {
    /// An AI that gets everything at once skims, and finds something else every time.
    private static let partBytes = 16_000

    var whole: CheckPart { CheckPart(files: documents, skills: skillDocuments, servers: servers) }

    /// Parts that can be checked side by side. No agent reads two projects at once, so a file only has to
    /// be seen with the others in its folder and in the folders above it.
    var parts: [CheckPart] {
        let whole = whole
        guard (whole.files + whole.skills).reduce(0, { $0 + $1.content.utf8.count }) > Self.partBytes else { return [whole] }

        let folders = Dictionary(grouping: whole.files) { Self.scope(of: $0.path) }
        var parts: [(part: CheckPart, above: [String], bytes: Int)] = []
        for (folder, files) in folders.sorted(by: { $0.key < $1.key }) {
            let bytes = files.reduce(0) { $0 + $1.content.utf8.count }
            let above = folders.keys.filter { Self.isAbove($0, folder) }.sorted()
            // Projects with the same folders above them can go together.
            if let open = parts.firstIndex(where: { $0.above == above && $0.bytes + bytes <= Self.partBytes }) {
                parts[open].part.files += files
                parts[open].bytes += bytes
            } else {
                let shared = above.flatMap { folders[$0] ?? [] }
                parts.append((CheckPart(files: shared + files, shared: shared.count), above, bytes))
            }
        }
        var all = parts.map(\.part)
        if !whole.skills.isEmpty || !whole.servers.isEmpty {
            let personal = folders["~"] ?? []
            all.append(CheckPart(files: personal, shared: personal.count, skills: whole.skills, servers: whole.servers))
        }
        return all
    }

    /// The folder a rule file speaks for. "~" for personal rules, which are read everywhere.
    private static func scope(of path: String) -> String {
        let folder = path.lastIndex(of: "/").map { String(path[..<$0]) } ?? ""
        // Folders that hold settings rather than being a project of their own.
        let project = folder.replacing(/\/\.(?:claude|codex|gemini|agents)(?:\/.*)?$/, with: "")
        return project.isEmpty ? "/" : project
    }

    private static func isAbove(_ folder: String, _ other: String) -> Bool {
        folder != other && (folder == "~" || other.hasPrefix(folder == "/" ? "/" : folder + "/"))
    }
}
