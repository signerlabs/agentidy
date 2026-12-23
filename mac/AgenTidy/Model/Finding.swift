import Foundation

/// One problem found by the checkup.
nonisolated struct Finding: Identifiable, Equatable, Sendable {
    let id: String
    let group: FindingGroup
    let kind: AssetKind
    let tools: [AITool]
    let title: String
    let evidence: [Evidence]
    let why: String
    var sourceTitle: String?
    var sourceURL: URL?
    /// True when a language model is needed to notice the problem.
    var needsAI = false
    /// False when the fix is worth a look first. Auto-Fix shows those changes without being asked.
    var isClearCut = true
    /// True for a hint about something that isn't wrong. Auto-Fix leaves it out.
    var isHint = false
    /// The options don't exclude each other. The user may pick any number of them.
    var allowsSeveral = false
    /// More than one option means the user has to decide.
    let options: [FixOption]

    var needsDecision: Bool { options.count > 1 || allowsSeveral }
}

nonisolated extension Finding {
    /// True when the scan had noticed the same thing before AI did.
    func repeats(_ known: Finding) -> Bool {
        // One quotes the folder of a skill, the other its file. Two skills together only come up when they clash.
        if kind == .skill, known.kind == .skill, evidence.count > 1, known.group != .broken, !known.isHint {
            let folder = { (quote: Evidence) in quote.path.hasSuffix("/SKILL.md") ? String(quote.path.dropLast("/SKILL.md".count)) : quote.path }
            if Set(evidence.map(folder)).isSubset(of: known.evidence.map(folder)) { return true }
        }
        return evidence.allSatisfy { quote in
            known.evidence.contains { $0.path == quote.path && $0.line == quote.line && (quote.line != nil || $0.quote == quote.quote) }
        }
    }
}
