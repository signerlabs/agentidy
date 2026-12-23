import Foundation

/// The server's answer to a check.
struct CheckAnswer: Decodable {
    struct Problem: Decodable {
        struct Source: Decodable {
            let title: String
            let url: URL
        }

        struct Quote: Decodable {
            let path: String
            let line: Int
            let quote: String
        }

        struct Option: Decodable {
            let id: String
            let title: String
            let changes: [Change]
        }

        /// The lines from `line` on that go, and the ones that take their place.
        struct Change: Decodable {
            let path: String
            let line: Int
            let removed: [String]
            let added: [String]
        }

        let id: String
        let kind: String
        let title: String
        let why: String
        let agents: [String]
        let source: Source?
        let evidence: [Quote]
        let options: [Option]
    }

    let findings: [Problem]
    let checksLeft: Int
}

extension Finding {
    /// Nil when its fixes don't fit the files they are for.
    init?(_ problem: CheckAnswer.Problem, files: [RuleFile]) {
        let options = problem.options.compactMap { FixOption($0, files: files) }
        guard !options.isEmpty else { return nil }
        self.init(
            // Numbered by the server, and the next check starts over.
            id: UUID().uuidString,
            group: problem.kind == "conflict" ? .conflict : .tidy,
            kind: .rules,
            tools: problem.agents.compactMap(AITool.init),
            title: problem.title,
            evidence: problem.evidence.map { quote in
                let readers = files.first { $0.path == quote.path }?.agents ?? []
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

private extension FixOption {
    /// Nil unless every line to be replaced stands in the file, exactly where the answer says. Half a fix is worse than none.
    init?(_ option: CheckAnswer.Problem.Option, files: [RuleFile]) {
        // One box per file, its changes from top to bottom.
        let paths = option.changes.reduce(into: [String]()) { if !$0.contains($1.path) { $0.append($1.path) } }
        var changes: [FileChange] = []
        for path in paths {
            guard let file = files.first(where: { $0.path == path }) else { return nil }
            let lines = TextLines(file.content).lines
            var edits: [LineEdit] = []
            for change in option.changes.filter({ $0.path == path }).sorted(by: { $0.line < $1.line }) {
                let start = change.line - 1, end = start + change.removed.count
                guard start >= 0, end > start, end <= lines.count, Array(lines[start..<end]) == change.removed else { return nil }
                edits.append(LineEdit(line: change.line, removed: change.removed, added: change.added, in: lines))
            }
            changes.append(FileChange(path: path, url: file.url, edits: edits))
        }
        guard !changes.isEmpty else { return nil }
        self.init(id: option.id, title: option.title, changes: changes)
    }
}
