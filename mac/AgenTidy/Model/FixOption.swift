import Foundation

nonisolated struct FixOption: Identifiable, Equatable, Sendable {
    let id: String
    let title: String
    let changes: [FileChange]
}
