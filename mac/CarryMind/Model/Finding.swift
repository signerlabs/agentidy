import Foundation

/// One problem found by the checkup.
struct Finding: Identifiable, Equatable {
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
    /// More than one option means the user has to decide.
    let options: [FixOption]

    var needsDecision: Bool { options.count > 1 }
}
