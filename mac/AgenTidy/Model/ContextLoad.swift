import Foundation

/// How many tokens of the user's own setup an agent reads, and when it reads them.
/// What an agent brings itself, like its system prompt, is left out: nobody can change that.
nonisolated struct ContextLoad: Identifiable, Equatable, Sendable {
    /// When an agent reads something.
    nonisolated enum Scope: Hashable, Sendable {
        /// With every request, in whatever folder the agent works.
        case always
        /// With every request while the agent works in this project, on top of what it always reads.
        case project(String)
        /// Only once the agent uses it, like the text of a skill.
        case whenUsed

        var title: String {
            switch self {
            case .always: "Every request"
            case .project(let name): "In \(name)"
            case .whenUsed: "Only when used"
            }
        }
    }

    let tool: AITool
    let scope: Scope
    /// In a change, how many more. Negative for fewer.
    var tokens: Int
    /// True for a number worked out on this Mac. False once the maker of the model has counted.
    var isEstimate = false

    var id: String { "\(tool.rawValue) \(scope.title)" }
}

nonisolated extension ContextLoad {
    /// A change of fewer tokens than this is about one short line. It is called about the same size
    /// rather than given as a number.
    static let leastChange = 10

    /// False for a change too small to give as a number.
    var isNoticeable: Bool { abs(tokens) >= Self.leastChange }

    /// The same number as an estimate. It keeps its digits: rounded, a small change to a large number
    /// would be lost, or look like a hundred tokens when it is two.
    var estimated: ContextLoad {
        var load = self
        load.isEstimate = true
        return load
    }

    /// "1,480", or "~1,480" for an estimate. Nothing is nothing either way.
    var text: String { (isEstimate && tokens != 0 ? "~" : "") + abs(tokens).formatted() }

    /// The number as a change: "+1,480", "−17", "~+1,480".
    var signedText: String { (isEstimate ? "~" : "") + (tokens < 0 ? "−" : "+") + abs(tokens).formatted() }
}

/// Saved with the record of a change as `{"tool": "claude", "scope": "project", "project": "shop", "tokens": -34, "isEstimate": true}`.
nonisolated extension ContextLoad: Codable {
    private enum Key: String, CodingKey {
        case tool, scope, project, tokens, isEstimate
    }

    init(from decoder: any Decoder) throws {
        let values = try decoder.container(keyedBy: Key.self)
        let scope: Scope = switch try values.decode(String.self, forKey: .scope) {
        case "project": .project(try values.decode(String.self, forKey: .project))
        case "whenUsed": .whenUsed
        default: .always
        }
        self.init(
            tool: try values.decode(AITool.self, forKey: .tool), scope: scope, tokens: try values.decode(Int.self, forKey: .tokens),
            isEstimate: try values.decodeIfPresent(Bool.self, forKey: .isEstimate) ?? false
        )
    }

    func encode(to encoder: any Encoder) throws {
        var values = encoder.container(keyedBy: Key.self)
        try values.encode(tool, forKey: .tool)
        switch scope {
        case .always: try values.encode("always", forKey: .scope)
        case .project(let name):
            try values.encode("project", forKey: .scope)
            try values.encode(name, forKey: .project)
        case .whenUsed: try values.encode("whenUsed", forKey: .scope)
        }
        try values.encode(tokens, forKey: .tokens)
        try values.encode(isEstimate, forKey: .isEstimate)
    }
}

nonisolated extension [ContextLoad] {
    /// What is read once these changes are made. Lines about the same agent and the same time are added up.
    func applying(_ changes: [ContextLoad]) -> [ContextLoad] {
        var loads = self
        for change in changes {
            if let index = loads.firstIndex(where: { $0.id == change.id }) {
                loads[index].tokens += change.tokens
            } else {
                loads.append(change)
            }
        }
        return loads
    }
}
