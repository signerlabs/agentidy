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
    init(_ problem: CheckAnswer.Problem, files: [RuleFile]) {
        self.init(
            id: problem.id,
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
            options: problem.options.map { option in
                // One box per file, its changes from top to bottom.
                let paths = option.changes.reduce(into: [String]()) { if !$0.contains($1.path) { $0.append($1.path) } }
                return FixOption(id: option.id, title: option.title, changes: paths.map { path in
                    let changes = option.changes.filter { $0.path == path }.sorted { $0.line < $1.line }
                    let lines = changes.flatMap { $0.removed.map { (DiffLine.Kind.removed, $0) } + $0.added.map { (DiffLine.Kind.added, $0) } }
                    return FileChange(path: path, lines: lines.enumerated().map { DiffLine(id: $0, kind: $1.0, text: $1.1) })
                })
            }
        )
    }
}
