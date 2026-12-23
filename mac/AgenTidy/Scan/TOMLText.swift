import Foundation

/// Reads the plain parts of a TOML file: tables, and the texts, numbers and lists in them.
/// Enough for the settings of Codex, and it knows on which line each one stands.
nonisolated struct TOMLText {
    struct Entry {
        /// The table it is in, such as ["mcp_servers", "notion"].
        let table: [String]
        let key: String
        /// Everything after "=", without a comment.
        let value: String
        let line: Int

        var string: String? { TOMLText.strings(in: value).first }
        var strings: [String] { TOMLText.strings(in: value) }
        var number: Int? { Int(value.replacing("_", with: "")) }
    }

    struct Table {
        let name: [String]
        let line: Int
    }

    private(set) var entries: [Entry] = []
    private(set) var tables: [Table] = []

    init(_ text: String) {
        let lines = TextLines(text).lines
        var table: [String] = [], index = 0
        while index < lines.count {
            let number = index + 1, line = Self.withoutComment(lines[index]).trimmingCharacters(in: .whitespaces)
            index += 1
            if line.hasPrefix("[") {
                table = Self.keys(in: line.trimmingCharacters(in: CharacterSet(charactersIn: "[] \t")))
                tables.append(Table(name: table, line: number))
                continue
            }
            guard let match = line.wholeMatch(of: /((?:"(?:[^"\\]|\\.)*"|'[^']*'|[\w\-.])+)\s*=\s*(.*)/) else { continue }
            var value = String(match.2)
            // Texts and lists that go on over several lines.
            if let quotes = ["\"\"\"", "'''"].first(where: value.hasPrefix) {
                while value.ranges(of: quotes).count < 2, index < lines.count {
                    value += "\n" + lines[index]
                    index += 1
                }
            } else if value.hasPrefix("[") {
                while Self.isOpen(value), index < lines.count {
                    value += "\n" + Self.withoutComment(lines[index])
                    index += 1
                }
            }
            let keys = Self.keys(in: String(match.1))
            entries.append(Entry(table: table + keys.dropLast(), key: keys.last ?? "", value: value, line: number))
        }
    }

    func entry(_ key: String, in table: [String] = []) -> Entry? { entries.first { $0.table == table && $0.key == key } }

    // MARK: Pieces

    private static func keys(in name: String) -> [String] {
        name.matches(of: /"((?:[^"\\]|\\.)*)"|'([^']*)'|([\w\-]+)/).map { String($0.1 ?? $0.2 ?? $0.3 ?? "") }
    }

    private static func strings(in value: String) -> [String] {
        value.matches(of: /"((?:[^"\\]|\\.)*)"|'([^']*)'/).map { match in
            match.1.map { String($0).replacing("\\\"", with: "\"").replacing("\\\\", with: "\\") } ?? String(match.2 ?? "")
        }
    }

    private static func withoutComment(_ line: String) -> String {
        guard line.contains("#") else { return line }
        return line.prefixMatch(of: /(?:[^"'#]|"(?:[^"\\]|\\.)*"|'[^']*')*/).map { String($0.0) } ?? line
    }

    private static func isOpen(_ value: String) -> Bool {
        let bare = value.replacing(/"(?:[^"\\]|\\.)*"|'[^']*'/, with: "")
        return bare.count { $0 == "[" } > bare.count { $0 == "]" }
    }
}
