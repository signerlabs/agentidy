import Foundation

/// What a fix does to the files on this Mac once the user agrees.
nonisolated enum FileAction: Equatable, Sendable {
    case edit(URL, [LineEdit])
    case create(URL, String)
    /// A new file that may not be text, such as a script or picture that belongs to a skill.
    case createFile(URL, Data, isExecutable: Bool)
    /// Puts something else in the place of a whole file.
    case replaceFile(URL, Data)
    case addLink(URL, to: String)
    case removeLink(URL, to: String)
    /// Moves a file or a folder into the history, where Undo finds it again.
    case setAside(URL)

    /// The file, folder or link it is about.
    var url: URL {
        switch self {
        case .edit(let url, _), .create(let url, _), .createFile(let url, _, _), .replaceFile(let url, _), .addLink(let url, _), .removeLink(let url, _), .setAside(let url): url
        }
    }
}
