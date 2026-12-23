import Foundation

/// Sets values in a JSON file and leaves everything else exactly as it is written.
nonisolated struct JSONText {
    private(set) var text: String

    /// Nil unless the file holds an object, the way every settings file does.
    init?(_ text: String) {
        guard (try? JSONSerialization.jsonObject(with: Data(text.utf8))) is [String: Any] else { return nil }
        self.text = text
    }

    /// False when something that isn't an object is in the way.
    mutating func set(_ path: [String], to value: Any) -> Bool {
        let bytes = Array(text.utf8)
        guard var open = bytes.firstIndex(of: UInt8(ascii: "{")) else { return false }
        for (depth, key) in path.enumerated() {
            let members = Self.members(of: open, in: bytes)
            let rest = Array(path[(depth + 1)...])
            guard let member = members.first(where: { $0.key == key }) else {
                insert(key, rest.reversed().reduce(value) { [$1: $0] }, into: open, after: members.last, in: bytes)
                return true
            }
            if rest.isEmpty {
                replace(member.value, with: Self.write(value, indent: Self.indent(of: member.start, in: bytes), unit: unit), in: bytes)
                return true
            }
            guard bytes[member.value.lowerBound] == UInt8(ascii: "{") else { return false }
            open = member.value.lowerBound
        }
        return false
    }

    // MARK: Writing

    private var unit: String { text.contains("\n\t") ? "\t" : text.contains(/\n {4}"/) && !text.contains(/\n {2}"/) ? "    " : "  " }

    private mutating func insert(_ key: String, _ value: Any, into open: Int, after last: Member?, in bytes: [UInt8]) {
        let outer = Self.indent(of: open, in: bytes)
        let isOneLine = last.map { !bytes[open..<$0.start].contains(0x0A) } ?? false
        let indent = last.map { isOneLine ? outer + unit : Self.indent(of: $0.start, in: bytes) } ?? outer + unit
        let member = Self.quote(key) + ": " + Self.write(value, indent: indent, unit: unit)
        if let last {
            replace(last.value.upperBound..<last.value.upperBound, with: isOneLine ? ", " + member : ",\n" + indent + member, in: bytes)
        } else {
            let close = Self.skipBlank(from: open + 1, in: bytes)
            replace(open..<(close + 1), with: "{\n" + indent + member + "\n" + outer + "}", in: bytes)
        }
    }

    private mutating func replace(_ range: Range<Int>, with new: String, in bytes: [UInt8]) {
        text = String(decoding: bytes[..<range.lowerBound] + Array(new.utf8) + bytes[range.upperBound...], as: UTF8.self)
    }

    /// Two spaces per level and keys in order, the way the agents write their own settings.
    static func write(_ value: Any, indent: String = "", unit: String = "  ") -> String {
        let inner = indent + unit
        switch value {
        case let table as [String: Any]:
            if table.isEmpty { return "{}" }
            let lines = table.sorted { $0.key < $1.key }.map { inner + quote($0.key) + ": " + write($0.value, indent: inner, unit: unit) }
            return "{\n" + lines.joined(separator: ",\n") + "\n" + indent + "}"
        case let list as [Any]:
            if list.isEmpty { return "[]" }
            return "[\n" + list.map { inner + write($0, indent: inner, unit: unit) }.joined(separator: ",\n") + "\n" + indent + "]"
        case let text as String: return quote(text)
        default:
            let data = try? JSONSerialization.data(withJSONObject: value, options: .fragmentsAllowed)
            return data.map { String(decoding: $0, as: UTF8.self) } ?? "null"
        }
    }

    private static func quote(_ text: String) -> String {
        let data = try? JSONSerialization.data(withJSONObject: text, options: [.fragmentsAllowed, .withoutEscapingSlashes])
        return data.map { String(decoding: $0, as: UTF8.self) } ?? "\"\""
    }

    // MARK: Reading. The text is known to be sound JSON.

    private struct Member {
        let key: String
        let start: Int
        let value: Range<Int>
    }

    private static func members(of open: Int, in bytes: [UInt8]) -> [Member] {
        var members: [Member] = [], index = skipBlank(from: open + 1, in: bytes)
        while index < bytes.count, bytes[index] == UInt8(ascii: "\"") {
            let start = index, keyEnd = end(of: index, in: bytes)
            let key = (try? JSONSerialization.jsonObject(with: Data(bytes[start..<keyEnd]), options: .fragmentsAllowed)) as? String ?? ""
            let value = skipBlank(from: skipBlank(from: keyEnd, in: bytes) + 1, in: bytes), valueEnd = end(of: value, in: bytes)
            members.append(Member(key: key, start: start, value: value..<valueEnd))
            index = skipBlank(from: valueEnd, in: bytes)
            guard index < bytes.count, bytes[index] == UInt8(ascii: ",") else { break }
            index = skipBlank(from: index + 1, in: bytes)
        }
        return members
    }

    /// Just behind the value that starts here.
    private static func end(of start: Int, in bytes: [UInt8]) -> Int {
        var index = start, depth = 0, isText = false
        while index < bytes.count {
            let byte = bytes[index]
            index += 1
            if isText {
                if byte == UInt8(ascii: "\\") { index += 1 } else if byte == UInt8(ascii: "\"") { isText = false } else { continue }
                if !isText, depth == 0 { return index }
                continue
            }
            switch byte {
            case UInt8(ascii: "\""): isText = true
            case UInt8(ascii: "{"), UInt8(ascii: "["): depth += 1
            case UInt8(ascii: "}"), UInt8(ascii: "]"):
                if depth == 0 { return index - 1 }
                depth -= 1
                if depth == 0 { return index }
            case UInt8(ascii: ","), 0x20, 0x0A, 0x0D, 0x09: if depth == 0 { return index - 1 }
            default: break
            }
        }
        return index
    }

    private static func skipBlank(from start: Int, in bytes: [UInt8]) -> Int {
        var index = start
        while index < bytes.count, [0x20, 0x0A, 0x0D, 0x09].contains(bytes[index]) { index += 1 }
        return index
    }

    /// The blanks at the start of the line this is on.
    private static func indent(of index: Int, in bytes: [UInt8]) -> String {
        let start = bytes[..<index].lastIndex(of: 0x0A).map { $0 + 1 } ?? 0
        return String(decoding: bytes[start...].prefix { $0 == 0x20 || $0 == 0x09 }, as: UTF8.self)
    }
}
