import Foundation

/// Finds the `@path` references with which a rule file pulls in others.
/// https://code.claude.com/docs/en/memory#import-additional-files
nonisolated enum RuleImports {
    /// Leaves out code and comments, which Claude Code does too.
    static func all(in lines: [String]) -> [(index: Int, path: String)] {
        var fence: String?, isComment = false
        // Made once for all the lines: every use of a pattern written out in place builds it anew.
        let code = /`[^`]*`/, mention = /(?:^|\s)@((?:\\ |[^\s`])+)/
        return lines.enumerated().flatMap { index, line -> [(Int, String)] in
            let start = line.trimmingCharacters(in: .whitespaces).prefix(3)
            if let open = fence {
                if start == open { fence = nil }
                return []
            }
            if start == "```" || start == "~~~" {
                fence = String(start)
                return []
            }
            if line.contains("<!--") { isComment = true }
            defer { if line.contains("-->") { isComment = false } }
            // Most lines pull in nothing, and looking closer takes long.
            if isComment || !line.contains("@") { return [] }
            return line.replacing(code, with: "`").matches(of: mention).map { (index, String($0.1).replacing("\\ ", with: " ")) }
        }
    }

    /// Without what ends a sentence.
    static func bare(_ path: String) -> String {
        path.trimmingCharacters(in: CharacterSet(charactersIn: ".,;:!?)]\"'*_\u{3002}\u{FF0C}\u{FF1B}\u{FF1A}\u{FF09}"))
    }

    /// The files that are there.
    static func files(in text: String, at url: URL, home: HomeFolder) -> [URL] {
        let bases = [home.real(url), url].map { $0.deletingLastPathComponent() }
        return all(in: TextLines(text).lines).compactMap { _, path in
            [path, bare(path)].lazy
                .flatMap { name in home.place(name).map { [$0] } ?? bases.map { $0.appending(path: name) } }
                .map(\.standardizedFileURL)
                .first { home.exists($0) && !home.isFolder($0) }
        }
    }
}
