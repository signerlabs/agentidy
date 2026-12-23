import Foundation

nonisolated extension SetupChecker {
    /// The same line twice in one file, word for word.
    func repeatedRules() -> [Finding] {
        scan.ruleFiles.compactMap { file in
            let lines = TextLines(file.content).lines
            var first: [String: (index: Int, heading: String)] = [:], heading = "", fence: Substring?
            var edits: [LineEdit] = [], evidence: [Evidence] = [], isClearCut = true

            for (index, line) in lines.enumerated() {
                let start = line.trimmingCharacters(in: .whitespaces).prefix(3)
                if start == "```" || start == "~~~" {
                    if fence == nil { fence = start } else if fence == start { fence = nil }
                    continue
                }
                if fence != nil { continue }
                if line.hasPrefix("#") { heading = line }
                guard standsAlone(index, in: lines) else { continue }
                let rule = line.trimmingCharacters(in: .whitespaces)
                guard let earlier = first[rule] else {
                    first[rule] = (index, heading)
                    continue
                }
                edits.append(LineEdit(line: index + 1, removed: [line], added: [], in: lines))
                for index in [earlier.index, index] {
                    let quote = Evidence(tool: only(file.agents), path: file.path, line: index + 1, quote: SecretRemover.mask(rule))
                    if !evidence.contains(quote) { evidence.append(quote) }
                }
                // Under another heading it may be about something else.
                if earlier.heading != heading { isClearCut = false }
            }
            guard !edits.isEmpty else { return nil }
            return Finding(
                id: "repeat:\(file.path):\(edits.count)", group: .tidy, kind: .rules, tools: sorted(file.agents),
                title: edits.count == 1 ? "The same rule twice" : "\(edits.count) rules stand there twice",
                evidence: evidence,
                why: "Once is enough. When you change one of them later, the two contradict each other.",
                isClearCut: isClearCut,
                options: [FixOption(id: "fix", title: "Keep the first one", changes: [FileChange(path: file.path, url: file.url, edits: edits)])]
            )
        }
    }

    /// A whole rule on one line, that nothing before or after belongs to.
    private func standsAlone(_ index: Int, in lines: [String]) -> Bool {
        let line = lines[index]
        guard line.count >= 24, let start = line.first, !" \t#|<>".contains(start), !line.hasSuffix(":"), !line.hasSuffix("\u{FF1A}"), !line.contains(/^[-*_=\s]+$/) else { return false }
        func isMarked(_ line: String) -> Bool { line.contains(/^(?:[-*+]|\d+[.)])\s/) }
        func isEdge(_ line: String?) -> Bool { line.map { $0.allSatisfy(\.isWhitespace) || $0.hasPrefix("#") || isMarked($0) } ?? true }
        let below = index + 1 < lines.count ? lines[index + 1] : nil
        guard isEdge(below), isMarked(line) || isEdge(index > 0 ? lines[index - 1] : nil) else { return false }
        // An indented block after an empty line still belongs to a list item.
        let next = lines[(index + 1)...].first { !$0.allSatisfy(\.isWhitespace) }
        return next?.first?.isWhitespace != true
    }
}
