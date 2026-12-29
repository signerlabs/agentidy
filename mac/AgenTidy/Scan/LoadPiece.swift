import Foundation

/// One thing an agent reads: a rule file, the line a skill has in the agent's list, or the text of a skill.
nonisolated struct LoadPiece: Equatable, Sendable {
    nonisolated enum Kind: Sendable {
        case rules, listing, skill
    }

    let tool: AITool
    let kind: Kind
    let scope: ContextLoad.Scope
    /// Where the agent comes across it: a rule file, or the folder of a skill.
    let place: URL
    /// The file that is read in the end, wherever links lead.
    let file: URL
    /// What to call it in a sentence: where a rule file is, or the name of a skill.
    let name: String
    let tokens: Int
    /// True when the agent stops before the end of the file.
    var isCut = false
}

nonisolated extension [LoadPiece] {
    /// Added up for each agent and each time it reads.
    var loads: [ContextLoad] {
        reduce(into: [ContextLoad]()) { loads, piece in
            if piece.tokens > 0 { loads = loads.applying([ContextLoad(tool: piece.tool, scope: piece.scope, tokens: piece.tokens, isEstimate: true)]) }
        }
    }
}
