import Foundation

/// One line of a before-and-after picture: what an agent read at one time, and what it reads after a change.
nonisolated struct LoadChange: Identifiable, Equatable, Sendable {
    let before: ContextLoad
    let after: ContextLoad

    var id: String { after.id }

    /// A line for everything that differs by enough to give as a number, agent by agent.
    static func lines(from before: [ContextLoad], to after: [ContextLoad]) -> [LoadChange] {
        let gone = before.filter { old in !after.contains { $0.id == old.id } }
        var lines: [LoadChange] = []
        for load in after + gone {
            let nothing = ContextLoad(tool: load.tool, scope: load.scope, tokens: 0, isEstimate: load.isEstimate)
            let old = before.first { $0.id == load.id } ?? nothing
            let new = after.first { $0.id == load.id } ?? nothing
            if abs(new.tokens - old.tokens) >= ContextLoad.leastChange { lines.append(LoadChange(before: old, after: new)) }
        }
        return lines.sorted { order(of: $0.after).lexicographicallyPrecedes(order(of: $1.after)) }
    }

    /// More lines than this are too many to take in at once.
    static let mostShown = 8

    /// The lines that change most, in the order they came in. All of them when there aren't too many.
    static func largest(of lines: [LoadChange]) -> [LoadChange] {
        guard lines.count > mostShown else { return lines }
        let ranked = lines.enumerated().sorted { ($1.element.size, $0.offset) < ($0.element.size, $1.offset) }
        return ranked.prefix(mostShown).sorted { $0.offset < $1.offset }.map(\.element)
    }

    private var size: Int { abs(after.tokens - before.tokens) }

    /// By agent, then what is always read, then project by project, then what is read when used.
    private static func order(of load: ContextLoad) -> [String] {
        let agent = String(AITool.allCases.firstIndex(of: load.tool) ?? 0)
        return switch load.scope {
        case .always: [agent, "0"]
        case .project(let name): [agent, "1", name]
        case .whenUsed: [agent, "2"]
        }
    }
}
