import Foundation

/// Looks at files in and around someone's home folder. Only reads.
nonisolated struct HomeFolder: Sendable {
    let url: URL

    /// Larger files are not something a person wrote by hand.
    private static let largestFile = 300_000

    /// The user's own. Start with `-atHome <folder>` to look at another one.
    static var current: HomeFolder {
        HomeFolder(url: UserDefaults.standard.string(forKey: "atHome").map { URL(filePath: $0).standardizedFileURL } ?? .homeDirectory)
    }

    subscript(path: String) -> URL { url.appending(path: path) }

    // MARK: Places

    func contains(_ url: URL) -> Bool { url.path.hasPrefix(self.url.path + "/") }

    /// Starts with "~" for anything in the home folder.
    func shortPath(_ url: URL) -> String {
        contains(url) ? "~" + url.path.dropFirst(self.url.path.count) : url.path
    }

    /// Reads "~/x", "$HOME/x" and "/x". Nil for anything else.
    func place(_ path: String) -> URL? {
        for start in ["~/", "$HOME/", "${HOME}/"] where path.hasPrefix(start) { return self[String(path.dropFirst(start.count))] }
        return path.hasPrefix("/") ? URL(filePath: path) : nil
    }

    /// The folder and its parents below the home folder, topmost first.
    func folders(downTo folder: URL) -> [URL] {
        var folders: [URL] = [], folder = folder
        while contains(folder) {
            folders.insert(folder, at: 0)
            folder.deleteLastPathComponent()
        }
        return folders
    }

    // MARK: Looking

    func exists(_ url: URL) -> Bool { FileManager.default.fileExists(atPath: url.path) }

    func isFolder(_ url: URL) -> Bool {
        var isFolder: ObjCBool = false
        return FileManager.default.fileExists(atPath: url.path, isDirectory: &isFolder) && isFolder.boolValue
    }

    func children(of folder: URL) -> [URL] {
        // Built from names, as the system may spell the folder itself in another way.
        ((try? FileManager.default.contentsOfDirectory(atPath: folder.path)) ?? []).sorted().map { folder.appending(path: $0) }
    }

    func markdownFiles(in folder: URL) -> [URL] {
        children(of: folder).flatMap { child in
            isFolder(child) ? markdownFiles(in: child) : child.pathExtension == "md" ? [child] : []
        }
    }

    /// Where a link leads when nothing is there. Nil for a working link, and for anything else.
    func deadTarget(of url: URL) -> String? {
        guard let target = try? FileManager.default.destinationOfSymbolicLink(atPath: url.path), !exists(url) else { return nil }
        return target
    }

    // MARK: Reading

    /// Nil when the file is empty, too large or not text.
    func text(of url: URL) -> String? {
        guard let values = try? url.resolvingSymlinksInPath().resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey]),
              values.isRegularFile == true, let size = values.fileSize, size > 0, size <= Self.largestFile,
              let text = TextFile(url)?.text, !text.allSatisfy(\.isWhitespace)
        else { return nil }
        return text
    }

    func json(at url: URL) -> [String: Any]? {
        (try? Data(contentsOf: url)).flatMap { try? JSONSerialization.jsonObject(with: $0) as? [String: Any] }
    }
}
