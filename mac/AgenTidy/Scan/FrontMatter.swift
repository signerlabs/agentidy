import Foundation

/// The block of settings at the top of a skill or rule file, between two lines of three dashes.
nonisolated struct FrontMatter: Equatable, Sendable {
    /// Everything from the first line on, with both lines of dashes. Empty when there is none.
    let text: String
    /// The plain values. Lists and tables are left out.
    let values: [String: String]

    init(of text: String) {
        let lines = TextLines(text).lines
        guard lines.first?.trimmingCharacters(in: .whitespaces) == "---",
              let end = lines.dropFirst().firstIndex(where: { $0.trimmingCharacters(in: .whitespaces) == "---" })
        else {
            self.text = ""
            values = [:]
            return
        }
        self.text = lines[...end].joined(separator: "\n")

        var values: [String: String] = [:], index = 1
        while index < end {
            let line = lines[index]
            index += 1
            guard let match = line.wholeMatch(of: /([A-Za-z][\w\-]*):\s*(.*)/) else { continue }
            var parts = [String(match.2).trimmingCharacters(in: .whitespaces)]
            // ">" and "|" only say how the lines below are joined.
            if parts[0].wholeMatch(of: /[>|][+\-]?/) != nil { parts = [] }
            while index < end, lines[index].isEmpty || lines[index].first?.isWhitespace == true {
                parts.append(lines[index].trimmingCharacters(in: .whitespaces))
                index += 1
            }
            values[String(match.1)] = Self.unquoted(parts.filter { !$0.isEmpty }.joined(separator: " "))
        }
        self.values = values
    }

    private static func unquoted(_ value: String) -> String {
        for quote in ["\"", "'"] where value.count > 1 && value.hasPrefix(quote) && value.hasSuffix(quote) {
            return String(value.dropFirst().dropLast()).replacing(quote == "'" ? "''" : "\\\"", with: quote)
        }
        return value
    }
}
