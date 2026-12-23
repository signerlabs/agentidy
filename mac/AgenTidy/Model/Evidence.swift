import Foundation

/// The original text behind a finding.
nonisolated struct Evidence: Identifiable, Equatable, Sendable {
    var tool: AITool?
    let path: String
    var line: Int?
    let quote: String

    var id: String { "\(path):\(line ?? 0):\(quote)" }

    var location: String {
        if let line { "\(path), line \(line)" } else { path }
    }
}
