import Foundation

/// Lines of a text file that make way for others. Remembers the lines around them, so the place can
/// be found again after the file has changed elsewhere, and is left alone when it can't.
nonisolated struct LineEdit: Codable, Equatable, Sendable {
    /// Number of the first line, counted from 1, in the text the edit was made for.
    let line: Int
    let removed: [String]
    let added: [String]
    /// Up to three lines on either side.
    let above: [String]
    let below: [String]

    init(line: Int, removed: [String], added: [String], in lines: [String]) {
        self.line = line
        self.removed = removed
        self.added = added
        let start = min(max(line - 1, 0), lines.count), end = min(start + removed.count, lines.count)
        above = Array(lines[..<start].suffix(3))
        below = Array(lines[end...].prefix(3))
    }
}
