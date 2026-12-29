import Foundation

/// One change AgenTidy made, with everything needed to take it back.
nonisolated struct SavedChange: Codable, Equatable, Identifiable, Sendable {
    enum Step: Codable, Equatable, Sendable {
        /// `original` names the copy kept next to this record. `result` is a hash of what was written.
        case edited(URL, original: String?, result: String, undo: [LineEdit])
        case created(URL, result: String)
        /// Like `edited`, but for the whole file.
        case replaced(URL, original: String, result: String)
        case linked(URL, to: String)
        case unlinked(URL, to: String)
        /// Kept next to this record under `name`.
        case setAside(URL, name: String)

        var url: URL {
            switch self {
            case .edited(let url, _, _, _), .created(let url, _), .replaced(let url, _, _), .linked(let url, _), .unlinked(let url, _), .setAside(let url, _): url
            }
        }
    }

    let id: UUID
    let date: Date
    let title: String
    /// The problem this solved, or one of the two below.
    let findingID: String
    let steps: [Step]
    /// Folders that had to be made for this, topmost first. Records from before this was noted have none.
    var newFolders: [URL]?
    var isUndone = false
    /// What the change did to what the agents read, counted once it was made. Nil where that isn't known.
    var effect: ContextEffect?
    /// The same as it was worked out before the change, and shown to the user.
    var planned: ContextEffect?

    static let firstSetup = "first-setup"
    static let restore = "restore"
}
