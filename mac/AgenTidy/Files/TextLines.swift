import Foundation

/// A text as separate lines that keeps every line ending as it was.
nonisolated struct TextLines {
    private(set) var lines: [String] = []
    /// The last line has none, so there is always one line more than there are endings in the file.
    private var endings: [String] = []

    init(_ text: String) {
        let bytes = text.utf8
        var start = bytes.startIndex
        // Swift counts "\r\n" as one character, so this looks at bytes.
        while let newline = bytes[start...].firstIndex(of: 0x0A) {
            var end = newline
            if end > start, bytes[bytes.index(before: end)] == 0x0D { end = bytes.index(before: end) }
            lines.append(String(text[start..<end]))
            endings.append(end == newline ? "\n" : "\r\n")
            start = bytes.index(after: newline)
        }
        lines.append(String(text[start...]))
        endings.append("")
    }

    var text: String { zip(lines, endings).map { $0 + $1 }.joined() }

    /// Makes all edits, or none when one of them no longer fits. Returns the edits that take them back.
    mutating func apply(_ edits: [LineEdit]) -> [LineEdit]? {
        var placed: [(index: Int, edit: LineEdit)] = []
        for edit in edits {
            guard let index = position(of: edit) else { return nil }
            placed.append((index, edit))
        }
        placed.sort { $0.index < $1.index }
        for (first, second) in zip(placed, placed.dropFirst()) where first.index + first.edit.removed.count > second.index { return nil }
        for (index, edit) in placed.reversed() { replace(edit.removed.count, at: index, with: edit.added) }

        var shift = 0
        return placed.map { index, edit in
            defer { shift += edit.added.count - edit.removed.count }
            return LineEdit(line: index + shift + 1, removed: edit.added, added: edit.removed, in: lines)
        }
    }

    /// Where the edit belongs now, or nil when that isn't certain.
    private func position(of edit: LineEdit) -> Int? {
        for (above, below) in [(3, 3), (2, 2), (1, 1), (3, 0), (0, 3)] {
            let above = Array(edit.above.suffix(above)), below = Array(edit.below.prefix(below))
            let block = above + edit.removed + below
            guard block.count <= lines.count else { continue }
            let matches = (0...(lines.count - block.count))
                .filter { start in block.indices.allSatisfy { lines[start + $0] == block[$0] } }
                .map { $0 + above.count }
            // The same words may stand elsewhere in the file. Blank lines around them don't tell the two apart.
            if matches.contains(edit.line - 1) { return edit.line - 1 }
            guard (above + below).contains(where: { !$0.allSatisfy(\.isWhitespace) }) else { continue }
            if matches.count == 1 { return matches[0] }
            if matches.count > 1 { return nil }
        }
        return nil
    }

    private mutating func replace(_ count: Int, at index: Int, with added: [String]) {
        let ending = endings.first { !$0.isEmpty } ?? "\n"
        lines.replaceSubrange(index..<(index + count), with: added)
        endings.replaceSubrange(index..<(index + count), with: added.map { _ in ending })
        if lines.isEmpty {
            lines = [""]
            endings = [""]
        }
        for index in endings.indices.dropLast() where endings[index].isEmpty { endings[index] = ending }
        endings[endings.count - 1] = ""
    }
}
