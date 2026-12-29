import Foundation

/// What a fix does to what the agents read.
nonisolated struct ContextEffect: Codable, Equatable, Sendable {
    /// How many tokens more or fewer each agent reads. Empty when nothing changes size.
    var changes: [ContextLoad] = []
    /// What an agent can read or use after the fix and couldn't before, as a sentence.
    var gain: String?
    /// For when the numbers alone would mislead, or there are none.
    var note: String?

    /// The changes that are given as numbers.
    var noticeable: [ContextLoad] { changes.filter(\.isNoticeable) }

    /// The change in what each agent reads with every request: anywhere, and in the project where that
    /// changes most. An agent works in one project at a time, so a line that goes into five of them
    /// isn't read five times. An agent whose share is too small to give as a number is left out.
    var everyRequest: [ContextLoad] {
        let tools = changes.map(\.tool).reduce(into: [AITool]()) { if !$0.contains($1) { $0.append($1) } }
        return tools.compactMap { tool in
            let own = changes.filter { $0.tool == tool }
            let always = own.filter { $0.scope == .always }.reduce(0) { $0 + $1.tokens }
            let places = [always] + own.compactMap { if case .project = $0.scope { always + $0.tokens } else { nil } }
            let largest = ContextLoad(tool: tool, scope: .always, tokens: places.max { abs($0) < abs($1) } ?? 0)
            return largest.isNoticeable ? largest : nil
        }
    }

    /// Said where there is no number to give. Nil where there is one.
    var sameSize: String? {
        if !noticeable.isEmpty { return nil }
        return changes.isEmpty ? "Nothing your agents read changes size." : "What your agents read stays about the same size."
    }

    /// Several fixes made in one go. Nil when there are none.
    static func joining(_ effects: [ContextEffect]) -> ContextEffect? {
        guard effects.count > 1 else { return effects.first }
        let sentences = { (parts: [String?]) in parts.contains { $0 != nil } ? parts.compactMap(\.self).joined(separator: " ") : nil }
        return ContextEffect(
            changes: effects.reduce(into: [ContextLoad]()) { $0 = $0.applying($1.changes) },
            gain: sentences(effects.map(\.gain)),
            note: sentences(effects.map(\.note))
        )
    }
}
