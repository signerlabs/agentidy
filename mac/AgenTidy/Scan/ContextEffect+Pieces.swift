import Foundation

nonisolated extension ContextEffect {
    /// What changes to files did to what the agents read, from a count before and one after. Nil when
    /// they were about something that isn't counted.
    init?(of actions: [FileAction], from before: [LoadPiece], to after: [LoadPiece], in homes: [HomeFolder]) {
        if before == after {
            let touched = Set(actions.flatMap { action in [action.url.path] + homes.map { $0.real(action.url).path } })
            let isCounted = before.contains { piece in
                [piece.place.path, piece.file.path].contains { path in touched.contains { path == $0 || path.hasPrefix($0 + "/") } }
            }
            guard isCounted else { return nil }
        }
        let old = before.loads, new = after.loads
        let changes = (new + old.filter { load in !new.contains { $0.id == load.id } }).compactMap { load -> ContextLoad? in
            let difference = (new.first { $0.id == load.id }?.tokens ?? 0) - (old.first { $0.id == load.id }?.tokens ?? 0)
            return difference == 0 ? nil : ContextLoad(tool: load.tool, scope: load.scope, tokens: difference, isEstimate: true)
        }
        self.init(changes: changes, gain: Self.gain(from: before, to: after))
    }

    /// What an agent reads or finds afterwards and didn't before, in sentences.
    private static func gain(from before: [LoadPiece], to after: [LoadPiece]) -> String? {
        var sentences: [String] = []
        for tool in AITool.allCases {
            let old = before.filter { $0.tool == tool }, new = after.filter { $0.tool == tool }
            func was(_ piece: LoadPiece, isCut: Bool? = nil) -> Bool {
                old.contains { ($0.kind == .rules) == (piece.kind == .rules) && $0.file.path == piece.file.path && (isCut == nil || $0.isCut == isCut) }
            }
            let files = new.filter { $0.kind == .rules && !was($0) }, whole = new.filter { $0.kind == .rules && !$0.isCut && was($0, isCut: true) }
            let skills = new.filter { $0.kind != .rules && !was($0) }
            if !files.isEmpty { sentences.append("\(tool.name) starts reading \(list(files, as: "more files")).") }
            if !whole.isEmpty { sentences.append("\(tool.name) reads all of \(list(whole, as: "files")).") }
            if !skills.isEmpty { sentences.append("\(tool.name) finds \(list(skills, as: "more skills")).") }
        }
        return sentences.isEmpty ? nil : sentences.joined(separator: " ")
    }

    /// One or two by name, more as a number.
    private static func list(_ pieces: [LoadPiece], as kind: String) -> String {
        let names = pieces.map(\.name).reduce(into: [String]()) { if !$0.contains($1) { $0.append($1) } }
        return names.count > 2 ? "\(names.count) \(kind)" : names.joined(separator: " and ")
    }
}
