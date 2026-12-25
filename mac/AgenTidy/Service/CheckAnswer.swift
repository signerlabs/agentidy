import Foundation

/// The answer to a check, once every quote and every change in it was found in what was sent.
nonisolated struct CheckAnswer: Decodable {
    struct Problem: Decodable, Sendable {
        struct Source: Decodable {
            let title: String
            let url: URL
        }

        struct Quote: Decodable {
            let path: String
            /// Nil for an MCP server.
            let line: Int?
            let quote: String
        }

        struct Option: Decodable {
            var id: String
            let title: String
            var changes: [Change]
            /// Skills to take out of use, by the path of their SKILL.md.
            var setAside: [String]?
            var turnOff: [ServerName]?
        }

        /// The lines from `line` on that go, and the ones that take their place.
        struct Change: Decodable {
            let path: String
            let line: Int
            let removed: [String]
            var added: [String]

            func overlaps(_ other: Change) -> Bool {
                path == other.path && line < other.line + other.removed.count && other.line < line + removed.count
            }
        }

        struct ServerName: Decodable, Equatable {
            let name: String
            let agent: String
            let path: String
        }

        var id: String
        let kind: String
        /// What it is mostly about, as in `AssetKind`.
        let asset: String?
        let title: String
        let why: String
        var agents: [String]
        let source: Source?
        var evidence: [Quote]
        var options: [Option]
    }

    let findings: [Problem]
    let checksLeft: Int
}

nonisolated extension Finding {
    /// Nil when its fixes don't fit the files they are for.
    init?(_ problem: CheckAnswer.Problem, input: CheckInput, home: HomeFolder) {
        let options = problem.options.compactMap { FixOption($0, input: input, home: home) }
        guard !options.isEmpty else { return nil }
        self.init(
            // Numbered from one, and the next check starts over.
            id: UUID().uuidString,
            group: ["conflict", "overlap"].contains(problem.kind) ? .conflict : .tidy,
            kind: problem.asset.flatMap(AssetKind.init) ?? .rules,
            tools: problem.agents.compactMap(AITool.init),
            title: problem.title,
            evidence: problem.evidence.map { quote in
                let readers = input.files.first { $0.path == quote.path }?.agents ?? input.skills.first { CheckInput.path(of: $0) == quote.path }?.agents ?? []
                return Evidence(tool: readers.count == 1 ? readers.first : nil, path: quote.path, line: quote.line, quote: quote.quote)
            },
            why: problem.why,
            sourceTitle: problem.source?.title,
            sourceURL: problem.source?.url,
            needsAI: true,
            isClearCut: false,
            options: options
        )
    }
}

nonisolated private extension FixOption {
    /// Nil unless every line to be replaced stands in the file, exactly where the answer says. Half a fix is worse than none.
    init?(_ option: CheckAnswer.Problem.Option, input: CheckInput, home: HomeFolder) {
        // One box per file, its changes from top to bottom.
        let paths = option.changes.reduce(into: [String]()) { if !$0.contains($1.path) { $0.append($1.path) } }
        var changes: [FileChange] = []
        for path in paths {
            let file: (url: URL, text: String)? = if let rules = input.files.first(where: { $0.path == path }) {
                (rules.url, rules.content)
            } else {
                input.skills.first { CheckInput.path(of: $0) == path }.map { $0.url.appending(path: "SKILL.md") }.flatMap { url in TextFile(url).map { (url, $0.text) } }
            }
            guard let file else { return nil }
            let lines = TextLines(file.text).lines
            var edits: [LineEdit] = []
            for change in option.changes.filter({ $0.path == path }).sorted(by: { $0.line < $1.line }) {
                let start = change.line - 1, end = start + change.removed.count
                guard start >= 0, end > start, end <= lines.count, Array(lines[start..<end]) == change.removed else { return nil }
                edits.append(LineEdit(line: change.line, removed: change.removed, added: change.added, in: lines))
            }
            changes.append(FileChange(path: path, url: file.url, edits: edits))
        }
        for path in option.setAside ?? [] {
            guard let skill = input.skills.first(where: { CheckInput.path(of: $0) == path }) else { return nil }
            changes += SkillShelf.changes(settingAside: skill, home: home)
        }
        for server in option.turnOff ?? [] {
            let named = input.servers.filter { $0.name == server.name && $0.agent.rawValue == server.agent && $0.path == server.path }
            // Two changes to one file at a time would get in each other's way.
            guard named.count == 1, let off = ServerSwitch.change(turningOff: named[0]), !changes.contains(where: { $0.path == off.change.path }) else { return nil }
            changes.append(off.change)
        }
        guard !changes.isEmpty else { return nil }
        self.init(id: option.id, title: option.title, changes: changes)
    }
}
