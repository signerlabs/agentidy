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

    /// What turns one text into the other, piece by piece.
    static func edits(from old: [String], to new: [String]) -> [LineEdit] {
        var removed = Set<Int>(), inserted = Set<Int>()
        for change in new.difference(from: old) {
            switch change {
            case .remove(let offset, _, _): removed.insert(offset)
            case .insert(let offset, _, _): inserted.insert(offset)
            }
        }
        var edits: [LineEdit] = [], here = 0, there = 0
        while here < old.count || there < new.count {
            let start = here, newStart = there
            while removed.contains(here) { here += 1 }
            while inserted.contains(there) { there += 1 }
            if here > start || there > newStart {
                edits.append(LineEdit(line: start + 1, removed: Array(old[start..<here]), added: Array(new[newStart..<there]), in: old))
            } else {
                here += 1
                there += 1
            }
        }
        return edits
    }

    /// The same place with other lines in it.
    init(_ edit: LineEdit, added: [String]) {
        line = edit.line
        removed = edit.removed
        self.added = added
        above = edit.above
        below = edit.below
    }
}
