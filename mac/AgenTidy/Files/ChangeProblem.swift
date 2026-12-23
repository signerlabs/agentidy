import Foundation

/// Why a change could not be made or taken back. The files are then as they were.
nonisolated indirect enum ChangeProblem: Error, Equatable {
    /// The lines to change are no longer in the file.
    case fileChanged(URL)
    case notWritable(URL)
    /// Without a saved original nothing is changed.
    case noBackup
    /// `copy` is the original that was kept.
    case cannotUndo(URL, copy: URL?)
    /// Of several fixes, some could not be made.
    case someLeft(Int, of: Int, because: ChangeProblem)

    var title: String {
        switch self {
        case .fileChanged(let url), .notWritable(let url): "\(url.lastPathComponent) wasn’t changed"
        case .noBackup: "Nothing was changed"
        case .cannotUndo(let url, _): "\(url.lastPathComponent) can’t be put back here"
        case .someLeft(let left, let all, _): left == all ? "Nothing was changed" : "\(left) of \(all) fixes \(left == 1 ? "wasn’t" : "weren’t") made"
        }
    }

    var message: String {
        switch self {
        case .fileChanged: "It’s different from what the scan saw. Scan again to get a fix that fits."
        case .notWritable(let url): "AgenTidy can’t write to \(url.lastPathComponent). It may be locked or read-only."
        case .noBackup: "AgenTidy couldn’t save a copy of the original first, so it left everything as it was."
        case .cannotUndo(_, let copy):
            copy == nil ? "It has changed again since then." : "The same lines have changed again since then. The original is still saved."
        case .someLeft(_, _, .fileChanged(let url)): "\(url.lastPathComponent) isn’t what the scan saw anymore. Scan again to get fixes that fit."
        case .someLeft(_, _, let reason): reason.message
        }
    }
}
