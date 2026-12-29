import Foundation

nonisolated struct FixOption: Identifiable, Equatable, Sendable {
    let id: String
    let title: String
    let changes: [FileChange]
    /// Something only the user knows, and the fix can't be made without.
    var input: FixInput?
    /// What the fix does to what the agents read. Nil where that hasn't been counted.
    var effect: ContextEffect?

    /// Several options made in one go. Nil when there are none.
    static func joining(_ options: [FixOption]) -> FixOption? {
        guard options.count > 1 else { return options.first }
        return FixOption(
            id: options.map(\.id).joined(separator: "\n"), title: "\(options.count) chosen", changes: options.flatMap(\.changes),
            effect: .joining(options.compactMap(\.effect))
        )
    }

    /// With the user's text where the fix needs it.
    func filled(with value: String) -> FixOption {
        guard let input else { return self }
        return FixOption(id: id, title: title, changes: changes.map { change in
            FileChange(path: change.path, lines: change.lines, action: change.action.map { input.fill($0, with: value) })
        }, effect: effect)
    }
}
