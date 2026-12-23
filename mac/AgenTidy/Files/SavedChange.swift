import Foundation

/// One change AgenTidy made, with everything needed to take it back.
nonisolated struct SavedChange: Codable, Equatable, Identifiable, Sendable {
    enum Step: Codable, Equatable, Sendable {
        /// `original` names the copy kept next to this record. `result` is a hash of what was written.
        case edited(URL, original: String?, result: String, undo: [LineEdit])
        case created(URL, result: String)
        case linked(URL, to: String)
        case unlinked(URL, to: String)

        var url: URL {
            switch self {
            case .edited(let url, _, _, _), .created(let url, _), .linked(let url, _), .unlinked(let url, _): url
            }
        }
    }

    let id: UUID
    let date: Date
    let title: String
    /// The problem this solved.
    let findingID: String
    let steps: [Step]
    var isUndone = false
}
