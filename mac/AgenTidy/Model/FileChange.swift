import Foundation

nonisolated struct FileChange: Identifiable, Equatable, Sendable {
    let path: String
    let lines: [DiffLine]
    /// What happens on disk. Nil in sample data.
    var action: FileAction?

    var id: String { path }
}

nonisolated extension FileChange {
    /// Edits to a text file, shown with the line before and after each one and without any keys.
    init(path: String, url: URL, edits: [LineEdit], showing show: (String) -> String = SecretRemover.mask) {
        var lines: [(DiffLine.Kind, String)] = []
        for edit in edits {
            if let above = edit.above.last, !above.isEmpty, lines.last?.1 != above { lines.append((.context, above)) }
            lines += edit.removed.map { (.removed, $0) } + edit.added.map { (.added, $0) }
            if let below = edit.below.first, !below.isEmpty { lines.append((.context, below)) }
        }
        self.init(
            path: path,
            lines: lines.enumerated().map { DiffLine(id: $0, kind: $1.0, text: show($1.1)) },
            action: .edit(url, edits)
        )
    }
}
