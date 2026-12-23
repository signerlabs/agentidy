import Foundation

struct FixOption: Identifiable, Equatable {
    let id: String
    let title: String
    let changes: [FileChange]
}
