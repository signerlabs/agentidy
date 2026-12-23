import Foundation

/// Takes keys and passwords out of a text before it leaves this Mac. Lines stay where they are, so
/// line numbers still match the file. When in doubt it removes too much rather than too little.
nonisolated enum SecretRemover {
    static let placeholder = "[removed]"

    static func clean(_ text: String) -> String {
        var isInsideKey = false
        return text.split(separator: "\n", omittingEmptySubsequences: false).map { line in
            if line.contains(/-----BEGIN [A-Z ]*PRIVATE KEY/) { isInsideKey = true }
            defer { if line.contains(/-----END [A-Z ]*PRIVATE KEY/) { isInsideKey = false } }
            return isInsideKey ? placeholder : clean(line: String(line))
        }
        .joined(separator: "\n")
    }

    /// Only takes out keys whose makers gave them a recognizable start, so there is no doubt.
    static func replacingKnownKeys(in line: String, with text: String) -> String {
        line.replacing(/\b(?:sk|rk)[-_][A-Za-z0-9_\-]{16,}/, with: text)
            .replacing(/\b(?:gh[oprsu]_|github_pat_|glpat-|xox[a-z]-|ntn_|npm_|hf_|shp[a-z]*_|AIza|AKIA|ASIA)[A-Za-z0-9_\-]{12,}/, with: text)
    }

    /// For showing a line on screen.
    static func mask(_ line: String) -> String { clean(line).replacing(placeholder, with: "••••••••") }

    private static func clean(line: String) -> String {
        var line = replacingKnownKeys(in: line, with: placeholder)
        line.replace(/\bpk[-_][A-Za-z0-9_\-]{16,}/, with: placeholder)
        line.replace(/\beyJ[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]+(?:\.[A-Za-z0-9_\-]+)?/, with: placeholder)
        // https://name:password@host
        line.replace(/(:\/\/[^\s\/:@]*:)[^\s\/@]+@/) { "\($0.1)\(placeholder)@" }
        line.replace(/(?i)(\bbearer\s+)[A-Za-z0-9._\-+\/=]{8,}/) { "\($0.1)\(placeholder)" }
        // password: value, API_KEY=value, "token": "value". The escapes are the Chinese for password, passcode, key and token.
        let original = line
        line.replace(/(?i)((?:pass(?:word|wd|code|phrase)?|secret|token|api[_\- ]?key|access[_\- ]?key|private[_\- ]?key|credentials?|\u{5BC6}\u{7801}|\u{53E3}\u{4EE4}|\u{5BC6}\u{94A5}|\u{4EE4}\u{724C})[\w\-]*["'`*]*\s*(?:=|:|\u{FF1A})\s*["'`*]*)([^\s"'`,;*]{4,})/) { match in
            let value = String(match.2), rest = original[match.range.upperBound...]
            return isSecret(value, followedBy: rest) ? "\(match.1)\(placeholder)" : String(match.0)
        }
        line.replace(/[A-Za-z0-9_\-+=]{32,}/) { looksRandom($0.0) ? placeholder : String($0.0) }
        return line
    }

    /// Tells `password: hunter2` from `Password: ask me first` and `API key: ~/.secrets/key.env`.
    private static func isSecret(_ value: String, followedBy rest: Substring) -> Bool {
        if value.hasPrefix(placeholder) { return false }
        if ["~/", "/", "$", "<", "{"].contains(where: value.hasPrefix) { return false }
        if value.contains(where: \.isNumber) { return true }
        // An ordinary word in the middle of a sentence.
        return !rest.contains(where: \.isLetter)
    }

    private static func looksRandom(_ text: Substring) -> Bool {
        let digits = text.count(where: \.isNumber)
        guard digits >= 4, text.contains(where: \.isLetter) else { return false }
        return text.allSatisfy { $0.isHexDigit || $0 == "-" } || (text.contains(where: \.isUppercase) && text.contains(where: \.isLowercase))
    }
}
