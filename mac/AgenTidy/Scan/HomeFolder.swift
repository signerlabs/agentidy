import Foundation

/// Looks at files in and around someone's home folder. Only reads.
nonisolated struct HomeFolder: Sendable {
    let url: URL
    /// Changes that haven't been made. With them, everything below sees the files as they would be afterwards.
    var planned = PlannedFiles()
    /// What was seen of the files before. With it, nothing is looked up a second time.
    var seen: SeenFiles?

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

    /// The file or folder that links lead to in the end.
    func real(_ url: URL) -> URL {
        let path = isIndirect ? path(of: url).map(spelling) ?? url.path : url.resolvingSymlinksInPath().path
        // Made from the path alone. Whether the system ends a folder with a slash depends on where the
        // address first came from, and a folder has to be the same one however it was reached.
        return URL(filePath: path)
    }

    // MARK: Looking

    func exists(_ url: URL) -> Bool {
        guard isIndirect else { return FileManager.default.fileExists(atPath: url.path) }
        guard let path = path(of: url) else { return false }
        return planned.holds(path) || kind(at: path) != .nothing
    }

    func isFolder(_ url: URL) -> Bool {
        guard isIndirect else {
            var isFolder: ObjCBool = false
            return FileManager.default.fileExists(atPath: url.path, isDirectory: &isFolder) && isFolder.boolValue
        }
        guard let path = path(of: url) else { return false }
        return planned.added[path] != nil || kind(at: path) == .folder
    }

    func children(of folder: URL) -> [URL] {
        // Built from names, as the system may spell the folder itself in another way.
        guard isIndirect else {
            return ((try? FileManager.default.contentsOfDirectory(atPath: folder.path)) ?? []).sorted().map { folder.appending(path: $0) }
        }
        guard let path = path(of: folder) else { return [] }
        let names = Set(names(in: path)).union(planned.added[path] ?? [])
        return names.filter { !planned.gone.contains(path + "/" + $0) }.sorted().map { folder.appending(path: $0) }
    }

    func markdownFiles(in folder: URL) -> [URL] {
        children(of: folder).flatMap { child in
            isFolder(child) ? markdownFiles(in: child) : child.pathExtension == "md" ? [child] : []
        }
    }

    /// Without the ones in folders further down.
    func markdownFiles(rightIn folder: URL) -> [URL] {
        children(of: folder).filter { $0.pathExtension == "md" && !isFolder($0) }
    }

    /// Where a link leads when nothing is there. Nil for a working link, and for anything else.
    func deadTarget(of url: URL) -> String? {
        guard let target = try? FileManager.default.destinationOfSymbolicLink(atPath: url.path), !exists(url) else { return nil }
        return target
    }

    // MARK: Reading

    /// Nil when the file is empty, too large or not text.
    func text(of url: URL) -> String? {
        guard isIndirect else { return Self.text(at: url) }
        guard let path = path(of: url) else { return nil }
        if let text = planned.texts[path] { return text.utf8.count <= Self.largestFile && !text.allSatisfy(\.isWhitespace) ? text : nil }
        let look = { Self.text(at: URL(filePath: path)) }
        if let seen { return seen.text(at: path, look) }
        return look()
    }

    func json(at url: URL) -> [String: Any]? {
        guard isIndirect else { return Self.json(at: url) }
        guard let path = path(of: url) else { return nil }
        if let text = planned.texts[path] { return try? JSONSerialization.jsonObject(with: Data(text.utf8)) as? [String: Any] }
        let look = { Self.json(at: URL(filePath: path)) }
        if let seen { return seen.object(at: path, look) }
        return look()
    }

    /// The settings in a TOML file. Nil when there is nothing in it.
    func toml(at url: URL) -> TOMLText? {
        // Taking a long file apart takes a while, so that is kept too, unless a plan is about this very file.
        guard let seen, let path = path(of: url), planned.texts[path] == nil else { return text(of: url).map { TOMLText($0) } }
        return seen.settings(at: path) { text(of: url).map { TOMLText($0) } }
    }

    private static func text(at url: URL) -> String? {
        guard let values = try? url.resolvingSymlinksInPath().resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey]),
              values.isRegularFile == true, let size = values.fileSize, size > 0, size <= Self.largestFile,
              let text = TextFile(url)?.text, !text.allSatisfy(\.isWhitespace)
        else { return nil }
        return text
    }

    private static func json(at url: URL) -> [String: Any]? {
        (try? Data(contentsOf: url)).flatMap { try? JSONSerialization.jsonObject(with: $0) as? [String: Any] }
    }

    // MARK: Through a plan, or through what was seen

    /// True when the files aren't looked at as they are right now. Everything is then asked about the
    /// place a path leads to in the end, by that path.
    private var isIndirect: Bool { !planned.isEmpty || seen != nil }

    private func kind(at path: String) -> SeenFiles.Kind {
        func look() -> SeenFiles.Kind {
            var isFolder: ObjCBool = false
            guard FileManager.default.fileExists(atPath: path, isDirectory: &isFolder) else { return .nothing }
            return isFolder.boolValue ? .folder : .file
        }
        return seen?.kind(at: path, look) ?? look()
    }

    private func names(in path: String) -> [String] {
        let look = { (try? FileManager.default.contentsOfDirectory(atPath: path)) ?? [] }
        return seen?.names(in: path, look) ?? look()
    }

    /// The path as the system spells it.
    private func spelling(of path: String) -> String {
        let look = { URL(filePath: path).resolvingSymlinksInPath().path }
        return seen?.spelling(of: path, look) ?? look()
    }
}
