import Foundation

nonisolated struct DiffLine: Identifiable, Equatable, Sendable {
    enum Kind { case context, removed, added }

    let id: Int
    let kind: Kind
    let text: String

    /// Builds diff lines from text where each line starts with "-", "+" or a space.
    static func parse(_ text: String) -> [DiffLine] {
        text.split(separator: "\n", omittingEmptySubsequences: false).enumerated().map { index, line in
            let kind: Kind = switch line.first {
            case "-": .removed
            case "+": .added
            default: .context
            }
            return DiffLine(id: index, kind: kind, text: String(line.dropFirst()))
        }
    }
}
