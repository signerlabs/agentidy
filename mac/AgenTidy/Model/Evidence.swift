import Foundation

/// The original text behind a finding.
struct Evidence: Identifiable, Equatable {
    var tool: AITool?
    let path: String
    var line: Int?
    let quote: String

    var id: String { "\(path):\(line ?? 0):\(quote)" }

    var location: String {
        if let line { "\(path), line \(line)" } else { path }
    }
}
