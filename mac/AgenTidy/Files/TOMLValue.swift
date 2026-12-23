import Foundation

/// Turns the values Codex uses in its settings into plain ones and back.
nonisolated enum TOMLValue {
    // MARK: Reading

    /// Nil for a date or anything else that isn't used for MCP servers.
    static func read(_ text: String) -> Any? {
        var rest = Substring(text)
        guard let value = value(&rest) else { return nil }
        return rest.allSatisfy(\.isWhitespace) ? value : nil
    }

    private static func value(_ rest: inout Substring) -> Any? {
        skipBlank(&rest)
        for quotes in ["\"\"\"", "'''"] where rest.hasPrefix(quotes) {
            rest = rest.dropFirst(3)
            guard let end = rest.range(of: quotes) else { return nil }
            defer { rest = rest[end.upperBound...] }
            let text = rest[..<end.lowerBound]
            return unescape(text.hasPrefix("\n") ? text.dropFirst() : text, isPlain: quotes.first == "'")
        }
        if let match = rest.prefixMatch(of: /"((?:[^"\\]|\\.)*)"/) {
            rest = rest[match.range.upperBound...]
            return unescape(match.1, isPlain: false)
        }
        if let match = rest.prefixMatch(of: /'([^']*)'/) {
            rest = rest[match.range.upperBound...]
            return String(match.1)
        }
        if rest.first == "[" { return list(&rest) }
        if rest.first == "{" { return table(&rest) }
        guard let match = rest.prefixMatch(of: /true|false|[+\-]?\d[\d_]*(?:\.\d+)?(?![\d:\-T])/) else { return nil }
        rest = rest[match.range.upperBound...]
        switch match.0 {
        case "true": return true
        case "false": return false
        default:
            let number = match.0.replacing("_", with: "")
            return Int(number) ?? Double(number)
        }
    }

    private static func list(_ rest: inout Substring) -> [Any]? {
        rest = rest.dropFirst()
        var list: [Any] = []
        while true {
            skipBlank(&rest)
            if rest.first == "]" {
                rest = rest.dropFirst()
                return list
            }
            guard let item = value(&rest) else { return nil }
            list.append(item)
            skipBlank(&rest)
            if rest.first == "," { rest = rest.dropFirst() } else if rest.first != "]" { return nil }
        }
    }

    private static func table(_ rest: inout Substring) -> [String: Any]? {
        rest = rest.dropFirst()
        var table: [String: Any] = [:]
        while true {
            skipBlank(&rest)
            if rest.first == "}" {
                rest = rest.dropFirst()
                return table
            }
            guard let match = rest.prefixMatch(of: /(?:"((?:[^"\\]|\\.)*)"|'([^']*)'|([\w\-]+))\s*=/) else { return nil }
            rest = rest[match.range.upperBound...]
            guard let item = value(&rest) else { return nil }
            table[match.1.map { unescape($0, isPlain: false) } ?? String(match.2 ?? match.3 ?? "")] = item
            skipBlank(&rest)
            if rest.first == "," { rest = rest.dropFirst() } else if rest.first != "}" { return nil }
        }
    }

    private static func skipBlank(_ rest: inout Substring) { rest = rest.drop(while: \.isWhitespace) }

    private static func unescape(_ text: Substring, isPlain: Bool) -> String {
        if isPlain { return String(text) }
        return String(text).replacing(/\\(?:u([0-9A-Fa-f]{4})|U([0-9A-Fa-f]{8})|(.))/) { match in
            if let code = match.1 ?? match.2 { return UInt32(code, radix: 16).flatMap(Unicode.Scalar.init).map { String(Character($0)) } ?? "" }
            let escaped = match.3.map(String.init) ?? ""
            return switch escaped {
            case "n": "\n"
            case "t": "\t"
            case "r": "\r"
            case "b": "\u{8}"
            case "f": "\u{C}"
            default: escaped
            }
        }
    }

    // MARK: Writing

    /// A table with its own heading, and one more for each table inside it.
    static func write(_ table: [String: Any], named name: [String]) -> String {
        let entries = table.sorted { $0.key < $1.key }
        let lines = entries.filter { !($0.value is [String: Any]) }.map { key($0.key) + " = " + write($0.value) }
        let inner = entries.compactMap { entry in (entry.value as? [String: Any]).map { write($0, named: name + [entry.key]) } }
        return ([(["[" + name.map(key).joined(separator: ".") + "]"] + lines).joined(separator: "\n")] + inner).joined(separator: "\n\n")
    }

    private static func write(_ value: Any) -> String {
        switch value {
        case let text as String: quote(text)
        case let list as [Any]: "[" + list.map { write($0) }.joined(separator: ", ") + "]"
        case let table as [String: Any]: "{ " + table.sorted { $0.key < $1.key }.map { key($0.key) + " = " + write($0.value) }.joined(separator: ", ") + " }"
        default: JSONText.write(value)
        }
    }

    static func key(_ name: String) -> String { name.wholeMatch(of: /[A-Za-z0-9_\-]+/) == nil ? quote(name) : name }

    private static func quote(_ text: String) -> String {
        var quoted = "\""
        for scalar in text.unicodeScalars {
            switch scalar {
            case "\"": quoted += "\\\""
            case "\\": quoted += "\\\\"
            case "\n": quoted += "\\n"
            case "\t": quoted += "\\t"
            case "\r": quoted += "\\r"
            default: quoted += scalar.value < 0x20 || scalar.value == 0x7F ? String(format: "\\u%04X", scalar.value) : String(Character(scalar))
            }
        }
        return quoted + "\""
    }
}
