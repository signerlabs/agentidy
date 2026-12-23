import Foundation

/// What a fix does to the files on this Mac once the user agrees.
nonisolated enum FileAction: Equatable, Sendable {
    case edit(URL, [LineEdit])
    case create(URL, String)
    case addLink(URL, to: String)
    case removeLink(URL, to: String)
}
