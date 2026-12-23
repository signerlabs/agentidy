import Foundation

struct FileChange: Identifiable, Equatable {
    let path: String
    let lines: [DiffLine]

    var id: String { path }
}
