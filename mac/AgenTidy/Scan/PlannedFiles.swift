import Foundation

/// Changes to files that haven't been made, so the files can be looked at as they would be afterwards.
/// Every path in here is spelled without links: the folders are the ones the links lead to.
nonisolated struct PlannedFiles: Sendable {
    /// New text, by the path of the file.
    private(set) var texts: [String: String] = [:]
    /// New links, and where each one says it leads.
    private(set) var links: [String: String] = [:]
    /// What is no longer there, with everything below it.
    private(set) var gone: Set<String> = []
    /// Names that are new in a folder, by the path of the folder.
    private(set) var added: [String: Set<String>] = [:]

    var isEmpty: Bool { texts.isEmpty && links.isEmpty && gone.isEmpty }

    /// True for a file, link or folder that is only planned.
    func holds(_ path: String) -> Bool { texts[path] != nil || links[path] != nil || added[path] != nil }

    mutating func write(_ text: String, to path: String) {
        links[path] = nil
        texts[path] = text
        add(path)
    }

    mutating func link(_ path: String, to target: String) {
        texts[path] = nil
        links[path] = target
        add(path)
    }

    mutating func remove(_ path: String) {
        let isBelow = { (other: String) in other == path || other.hasPrefix(path + "/") }
        texts = texts.filter { !isBelow($0.key) }
        links = links.filter { !isBelow($0.key) }
        added = added.filter { !isBelow($0.key) }
        added[(path as NSString).deletingLastPathComponent]?.remove((path as NSString).lastPathComponent)
        gone.insert(path)
    }

    /// Notes the name in its folder, and that folder in the one above it, all the way up.
    private mutating func add(_ path: String) {
        var path = path
        while path.count > 1 {
            gone.remove(path)
            let folder = (path as NSString).deletingLastPathComponent
            added[folder, default: []].insert((path as NSString).lastPathComponent)
            path = folder
        }
    }
}

nonisolated extension HomeFolder {
    /// The same folder as it would be once these changes are made. Nil when one of them no longer fits the files.
    func after(_ actions: [FileAction]) -> HomeFolder? {
        var home = self
        for action in actions {
            switch action {
            case .edit(let url, let edits):
                guard let path = home.path(of: url), let text = home.planned.texts[path] ?? TextFile(URL(filePath: path))?.text else { return nil }
                var lines = TextLines(text)
                guard lines.apply(edits) != nil else { return nil }
                home.planned.write(lines.text, to: path)
            case .create(let url, let text):
                guard let path = home.spot(of: url), !home.isTaken(path) else { return nil }
                home.planned.write(text, to: path)
            case .createFile(let url, let data, _):
                guard let path = home.spot(of: url), !home.isTaken(path) else { return nil }
                home.planned.write(String(decoding: data, as: UTF8.self), to: path)
            case .replaceFile(let url, let data):
                guard let path = home.path(of: url), home.isTaken(path) else { return nil }
                home.planned.write(String(decoding: data, as: UTF8.self), to: path)
            case .addLink(let url, let target):
                guard let path = home.spot(of: url), !home.isTaken(path) else { return nil }
                home.planned.link(path, to: target)
            case .removeLink(let url, _), .setAside(let url):
                // Only the place itself goes. What a link stood for stays where it is.
                guard let path = home.spot(of: url), home.isTaken(path) else { return nil }
                home.planned.remove(path)
            }
        }
        return home
    }

    /// The same folder once files have changed at these places: what was seen there is forgotten.
    func forgetting(_ urls: [URL]) -> HomeFolder {
        guard let seen else { return self }
        var home = self
        // Where each place is, and where it leads or led.
        home.seen = seen.forgetting(urls.flatMap { url in [url.standardizedFileURL.path] + [spot(of: url), path(of: url)].compactMap(\.self) })
        return home
    }

    /// Where a path leads once the planned changes are made, with every link on the way followed.
    /// Nil when something on the way is gone.
    func path(of url: URL) -> String? {
        guard planned.isEmpty, let seen else { return end(of: url) }
        return seen.end(of: url.path) { end(of: url) }
    }

    private func end(of url: URL) -> String? {
        let home = self.url.path
        var done = "", rest: [Substring] = [], hops = 0
        /// The home folder is taken as it is spelled, so paths in it keep their beginning.
        func start(at path: String) {
            let isInside = path == home || path.hasPrefix(home + "/")
            done = isInside ? home : ""
            rest = (isInside ? path.dropFirst(home.count) : path[...]).split(separator: "/") + rest
        }
        start(at: url.standardizedFileURL.path)
        while !rest.isEmpty {
            let next = done + "/" + rest.removeFirst()
            if planned.gone.contains(next) { return nil }
            guard let target = planned.links[next] ?? (planned.texts[next] == nil ? link(at: next) : nil) else {
                done = next
                continue
            }
            hops += 1
            if hops > 40 { return nil }
            start(at: (target.hasPrefix("/") ? URL(filePath: target) : URL(filePath: done.isEmpty ? "/" : done).appending(path: target)).standardizedFileURL.path)
        }
        return done.isEmpty ? "/" : done
    }

    /// The place itself, whatever the folders above it are called. If it is a link, that isn't followed.
    private func spot(of url: URL) -> String? {
        path(of: url.deletingLastPathComponent()).map { ($0 == "/" ? "" : $0) + "/" + url.lastPathComponent }
    }

    /// True for a file, a folder or a link, also one that leads nowhere.
    private func isTaken(_ path: String) -> Bool {
        if planned.gone.contains(path) { return false }
        var info = stat()
        return planned.holds(path) || lstat(path, &info) == 0
    }

    /// Where a link says it leads. Nil for anything else.
    private func link(at path: String) -> String? {
        func look() -> String? {
            var info = stat()
            guard lstat(path, &info) == 0, info.st_mode & S_IFMT == S_IFLNK else { return nil }
            return try? FileManager.default.destinationOfSymbolicLink(atPath: path)
        }
        if let seen { return seen.link(at: path, look) }
        return look()
    }
}
