import Foundation

/// Takes the keys out of an MCP server's settings and leaves a mark with a name in each place,
/// so they can be filled in again on another Mac.
nonisolated struct KeyStripper {
    let server: String
    private(set) var names: [String] = []

    init(server: String) { self.server = server }

    // MARK: Taking out

    mutating func strip(_ settings: [String: Any]) -> [String: Any] {
        Dictionary(uniqueKeysWithValues: settings.sorted { $0.key < $1.key }.map { ($0.key, strip($0.value, named: $0.key, isVariable: false)) })
    }

    private mutating func strip(_ value: Any, named name: String, isVariable: Bool) -> Any {
        switch value {
        case let text as String:
            // These hold the name of a variable, and no key.
            if name.contains("env_var") || name.contains("env_http") { return text }
            if isVariable || Self.soundsSecret(name) { return strip(variable: text, named: name) }
            return strip(text: text, after: "")
        case let list as [Any]:
            var before = ""
            return list.map { item -> Any in
                guard let text = item as? String else { return item }
                defer { before = text }
                return name.contains("env_var") ? text : strip(text: text, after: before)
            }
        case let table as [String: Any]:
            if name.contains("env_http") { return table }
            let holdsVariables = ["env", "headers", "http_headers", "environment"].contains(name)
            return Dictionary(uniqueKeysWithValues: table.sorted { $0.key < $1.key }.map { ($0.key, strip($0.value, named: $0.key, isVariable: holdsVariables)) })
        default: return value
        }
    }

    /// The value of a variable or a header. Anything that isn't plainly harmless is taken for a key.
    private mutating func strip(variable text: String, named name: String) -> String {
        if Self.isHarmless(text, named: name) { return text }
        if let match = text.wholeMatch(of: /(?i)((?:bearer|basic|token)\s+)(.+)/) {
            return Self.isReference(String(match.2)) ? text : match.1 + mark(name)
        }
        return mark(name)
    }

    /// An argument or an address, which may have a key somewhere inside.
    private mutating func strip(text: String, after before: String) -> String {
        if before.hasPrefix("-"), !before.contains("="), Self.soundsSecret(before), !text.hasPrefix("-"), !Self.isReference(text) {
            return mark(Self.variableName(before))
        }
        // --api-key=value, API_KEY=value
        if let match = text.wholeMatch(of: /(-{0,2}[\w\-.]+)=(.+)/), Self.soundsSecret(String(match.1)), !Self.isHarmless(String(match.2), named: "") {
            return match.1 + "=" + mark(Self.variableName(String(match.1)))
        }
        // Authorization: Bearer value
        if let match = text.wholeMatch(of: /(?s)([\w\-]+)(:\s*(?:(?i:bearer|basic|token)\s+)?)(\S+)/), Self.soundsSecret(String(match.1)), !Self.isReference(String(match.3)) {
            return match.1 + match.2 + mark(Self.variableName(String(match.1)))
        }
        if text.contains("://") { return strip(address: text) }
        let clean = SecretRemover.removingCertainKeys(in: text)
        return clean == text ? text : clean.replacing(SecretRemover.placeholder, with: mark("\(server) key"))
    }

    private mutating func strip(address: String) -> String {
        var address = address
        let name = "\(server) address key"
        for match in address.matches(of: /([?&])([^=&#]+)=([^&#]+)/).reversed() where !Self.isHarmless(String(match.3), named: String(match.2)) {
            address.replaceSubrange(match.range, with: "\(match.1)\(match.2)=" + mark(Self.variableName(String(match.2))))
        }
        // https://name:password@host
        if let match = address.firstMatch(of: /:\/\/([^\/@\s]+)@/), !Self.isReference(String(match.1)) {
            address.replaceSubrange(match.range, with: "://" + mark(name) + "@")
        }
        // Some services put the key into the path.
        for match in address.matches(of: /\/([^\/?#{}]{16,})/).reversed() where Self.looksRandom(String(match.1)) {
            address.replaceSubrange(match.range, with: "/" + mark(name))
        }
        return address
    }

    private mutating func mark(_ name: String) -> String {
        if !names.contains(name) { names.append(name) }
        return Self.mark(name)
    }

    static func mark(_ name: String) -> String { "{{key:\(name)}}" }

    // MARK: Putting back

    static func fill(_ value: Any, with keys: [String: String]) -> Any {
        switch value {
        case let text as String: keys.reduce(text) { $0.replacing(mark($1.key), with: $1.value) }
        case let list as [Any]: list.map { fill($0, with: keys) }
        case let table as [String: Any]: table.mapValues { fill($0, with: keys) }
        default: value
        }
    }

    // MARK: Telling them apart

    static func soundsSecret(_ name: String) -> Bool {
        name.contains(/(?i)key|token|secret|passw|pwd|auth|credential|cookie|session|signature|\bpat\b|_pat\b/) && !name.contains(/(?i)_(?:env|file|path)\b|author\b|keyboard/)
    }

    private static func isReference(_ text: String) -> Bool { text.wholeMatch(of: /\$\{[^}]+\}|\$[A-Za-z_]\w*|\{env:[^}]+\}/) != nil }

    /// A switch, a number, a path, an ordinary word or a plain address.
    static func isHarmless(_ text: String, named name: String) -> Bool {
        if text.isEmpty || isReference(text) { return true }
        if soundsSecret(name) { return false }
        if text.wholeMatch(of: /\d{1,6}|[a-z]+(?:[-_][a-z]+)*(?:-\d)?|(?i:true|false|yes|no|on|off)/) != nil { return true }
        guard SecretRemover.clean(text) == text else { return false }
        if text.contains("://") { return text.wholeMatch(of: /https?:\/\/[^\/?#@\s]+(?:\/[^?#\s]*)?/) != nil && !text.split(separator: "/").contains { looksRandom(String($0)) } }
        return text.hasPrefix("/") || text.hasPrefix("~/")
    }

    private static func looksRandom(_ text: String) -> Bool {
        text.count >= 16 && text.contains(where: \.isNumber) && text.contains(where: \.isLetter) && !text.contains(".")
            && (text.allSatisfy { $0.isHexDigit || $0 == "-" } || text.count(where: \.isNumber) >= 3)
    }

    private static func variableName(_ flag: String) -> String {
        flag.trimmingCharacters(in: CharacterSet(charactersIn: "-")).replacing(/[^A-Za-z0-9]+/, with: "_").uppercased()
    }
}
