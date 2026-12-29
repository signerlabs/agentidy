import CryptoKit
import Foundation

/// Changes files on this Mac and takes changes back. The original is saved before anything is written,
/// and a change that touches several files is made in all of them or in none.
///
/// Claude Code keeps its sign-in in `.claude.json`, next to the MCP servers. Of that file only the changed
/// lines are saved, never a copy.
nonisolated struct FileChanger: Sendable {
    /// One folder per change: `change.json`, a copy of every file it edited, and whatever it set aside.
    let folder: URL

    init(home: URL) {
        folder = home.appending(path: "Library/Application Support/AgenTidy/History")
    }

    // MARK: Change

    func apply(_ actions: [FileAction], title: String, findingID: String) throws(ChangeProblem) -> SavedChange {
        let id = UUID()
        var steps: [SavedChange.Step] = [], originals: [String: Data] = [:], work: [Work] = []
        /// Places that are taken now, and won't be when their turn comes.
        var vacated: [URL] = []
        func isFree(_ url: URL) -> Bool { !Self.isTaken(url) || vacated.contains { Self.is(url, in: $0) } }

        for action in actions {
            switch action {
            case .edit(let url, let edits):
                guard let file = TextFile(url) else { throw .fileChanged(url) }
                guard FileManager.default.isWritableFile(atPath: url.path) else { throw .notWritable(url) }
                var lines = TextLines(file.text)
                guard let undo = lines.apply(edits), Self.isSound(lines.text, insteadOf: file.text, at: url) else { throw .fileChanged(url) }
                let name = "\(steps.count + 1)-\(url.lastPathComponent)", result = file.data(with: lines.text)
                let hasSignIn = url.lastPathComponent == ".claude.json"
                if !hasSignIn { originals[name] = file.data }
                steps.append(.edited(url, original: hasSignIn ? nil : name, result: Self.hash(result), undo: undo))
                work.append(.write(result, to: url))
            case .create(let url, let text):
                guard isFree(url) else { throw .fileChanged(url) }
                steps.append(.created(url, result: Self.hash(Data(text.utf8))))
                work.append(.write(Data(text.utf8), to: url))
            case .createFile(let url, let data, let isExecutable):
                guard isFree(url) else { throw .fileChanged(url) }
                steps.append(.created(url, result: Self.hash(data)))
                work.append(.write(data, to: url, isExecutable: isExecutable))
            case .replaceFile(let url, let data):
                let real = url.resolvingSymlinksInPath()
                // Its sign-in would end up in the copy.
                guard real.lastPathComponent != ".claude.json", let old = try? Data(contentsOf: real) else { throw .fileChanged(url) }
                guard FileManager.default.isWritableFile(atPath: real.path) else { throw .notWritable(url) }
                let name = "\(steps.count + 1)-\(real.lastPathComponent)"
                originals[name] = old
                steps.append(.replaced(real, original: name, result: Self.hash(data)))
                work.append(.write(data, to: real))
            case .addLink(let url, let target):
                guard isFree(url) else { throw .fileChanged(url) }
                steps.append(.linked(url, to: target))
                work.append(.link(url, to: target))
            case .removeLink(let url, let target):
                guard Self.target(of: url) == target else { throw .fileChanged(url) }
                steps.append(.unlinked(url, to: target))
                work.append(.remove(url))
            case .setAside(let url):
                guard Self.isTaken(url) else { throw .fileChanged(url) }
                let name = "\(steps.count + 1)-\(url.lastPathComponent)"
                steps.append(.setAside(url, name: name))
                work.append(.move(url, to: folder(of: id).appending(path: name)))
                vacated.append(url)
            }
        }

        let folders = newFolders(for: work, vacated: vacated)
        let change = SavedChange(id: id, date: .now, title: title, findingID: findingID, steps: steps, newFolders: folders)
        do {
            try save(change, originals: originals)
        } catch {
            try? FileManager.default.removeItem(at: folder(of: id))
            throw .noBackup
        }
        do throws(ChangeProblem) {
            try run(work)
        } catch {
            // Unless something that was set aside couldn't go back: then this is its only copy.
            let isEmpty = !steps.contains { if case .setAside(_, let name) = $0 { Self.isTaken(folder(of: id).appending(path: name)) } else { false } }
            if isEmpty { try? FileManager.default.removeItem(at: folder(of: id)) }
            throw error
        }
        return change
    }

    // MARK: Undo

    func undo(_ change: SavedChange) throws(ChangeProblem) -> SavedChange {
        var work: [Work] = []
        /// Folders made for this change. They go when nothing else is in them by now.
        var folders = change.newFolders ?? []
        for step in change.steps.reversed() {
            let url = step.url
            switch step {
            case .edited(_, let original, let result, let undo):
                let copy = original.map { folder(of: change.id).appending(path: $0) }
                guard let file = TextFile(url) else { throw .cannotUndo(url, copy: copy) }
                guard FileManager.default.isWritableFile(atPath: url.path) else { throw .notWritable(url) }
                if Self.hash(file.data) == result, let copy, let data = try? Data(contentsOf: copy) {
                    work.append(.write(data, to: url))
                } else {
                    // Something else in the file changed since. Only take back our own lines.
                    var lines = TextLines(file.text)
                    guard lines.apply(undo) != nil, Self.isSound(lines.text, insteadOf: file.text, at: url) else { throw .cannotUndo(url, copy: copy) }
                    work.append(.write(file.data(with: lines.text), to: url))
                }
            case .created(_, let result):
                guard Self.isTaken(url) else { continue }
                guard let data = try? Data(contentsOf: url), Self.hash(data) == result else { throw .cannotUndo(url, copy: nil) }
                work.append(.remove(url))
            case .replaced(_, let original, let result):
                let copy = folder(of: change.id).appending(path: original)
                guard let data = try? Data(contentsOf: url), Self.hash(data) == result, let old = try? Data(contentsOf: copy) else { throw .cannotUndo(url, copy: copy) }
                guard FileManager.default.isWritableFile(atPath: url.path) else { throw .notWritable(url) }
                work.append(.write(old, to: url))
            case .linked(_, let target):
                guard Self.isTaken(url) else { continue }
                guard Self.target(of: url) == target else { throw .cannotUndo(url, copy: nil) }
                work.append(.remove(url))
            case .unlinked(_, let target):
                guard Self.target(of: url) != target else { continue }
                guard !Self.isTaken(url) else { throw .cannotUndo(url, copy: nil) }
                work.append(.link(url, to: target))
            case .setAside(_, let name):
                let copy = folder(of: change.id).appending(path: name)
                guard Self.isTaken(copy) else { throw .cannotUndo(url, copy: nil) }
                // What took its place goes first, and that has to be all there is.
                let leaving = work.compactMap { if case .remove(let url) = $0 { url.path } else { nil } }
                guard Self.files(in: url).allSatisfy(leaving.contains) else { throw .cannotUndo(url, copy: copy) }
                work += folders.reversed().filter { Self.is($0, in: url) }.map(Work.clear)
                folders.removeAll { Self.is($0, in: url) }
                work.append(.move(copy, to: url))
            }
        }
        try run(work + folders.reversed().map(Work.clear))
        var change = change
        change.isUndone = true
        try? save(change, originals: [:])
        return change
    }

    // MARK: Records

    /// Every change made so far, newest first.
    func load() -> [SavedChange] {
        let folders = (try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)) ?? []
        return folders
            .compactMap { folder in
                (try? Data(contentsOf: folder.appending(path: "change.json"))).flatMap { try? JSONDecoder().decode(SavedChange.self, from: $0) }
            }
            .sorted { $0.date > $1.date }
    }

    /// Keeps what was found out about a change after it was made. The files it changed stay as they are.
    func note(_ change: SavedChange) {
        try? save(change, originals: [:])
    }

    private func folder(of id: UUID) -> URL { folder.appending(path: id.uuidString) }

    /// Rule files are private, and may hold keys, so only this user can open the copies.
    private func save(_ change: SavedChange, originals: [String: Data]) throws {
        let folder = folder(of: change.id)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        for (name, data) in originals.merging(["change.json": try JSONEncoder().encode(change)], uniquingKeysWith: { $1 }) {
            let url = folder.appending(path: name)
            try data.write(to: url, options: .atomic)
            try FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: url.path)
        }
    }

    // MARK: Writing

    private enum Work {
        case write(Data, to: URL, isExecutable: Bool = false)
        case link(URL, to: String)
        case remove(URL)
        case move(URL, to: URL)
        case makeFolder(URL)
        /// Removes a folder when nothing is left in it.
        case clear(URL)

        var url: URL {
            switch self {
            case .write(_, let url, _), .link(let url, _), .remove(let url), .move(let url, _), .makeFolder(let url), .clear(let url): url
            }
        }
    }

    /// The folders that aren't there yet, topmost first.
    private func newFolders(for work: [Work], vacated: [URL]) -> [URL] {
        var folders: [URL] = []
        for item in work {
            if case .move = item { continue }
            var folder = item.url.deletingLastPathComponent(), missing: [URL] = []
            while folder.path != "/", !Self.isTaken(folder) || vacated.contains(where: { Self.is(folder, in: $0) }), !folders.contains(folder) {
                missing.insert(folder, at: 0)
                folder.deleteLastPathComponent()
            }
            folders += missing
        }
        return folders
    }

    private func run(_ work: [Work]) throws(ChangeProblem) {
        var reversals: [Work] = []
        for item in work {
            do {
                let reversal: Work = if case .move(let url, let place) = item {
                    .move(place, to: url)
                } else if case .clear(let url) = item {
                    Self.isTaken(url) ? .makeFolder(url) : .clear(url)
                } else if let target = Self.target(of: item.url) {
                    .link(item.url, to: target)
                } else if Self.isTaken(item.url) {
                    .write(try Data(contentsOf: item.url), to: item.url)
                } else {
                    .remove(item.url)
                }
                try run(item)
                reversals.insert(reversal, at: 0)
            } catch {
                for reversal in reversals { try? run(reversal) }
                throw .notWritable(item.url)
            }
        }
    }

    private func run(_ work: Work) throws {
        let files = FileManager.default
        switch work {
        case .write(let data, let url, let isExecutable):
            let isNew = !Self.isTaken(url)
            if isNew { try files.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true) }
            // The file is finished somewhere else first, so nobody ever reads half of it.
            let drafts = try files.url(for: .itemReplacementDirectory, in: .userDomainMask, appropriateFor: url, create: true)
            defer { try? files.removeItem(at: drafts) }
            let draft = drafts.appending(path: url.lastPathComponent)
            try data.write(to: draft)
            if isNew {
                // New files may hold a key that was moved out of a shared one.
                try files.setAttributes([.posixPermissions: isExecutable ? 0o700 : 0o600], ofItemAtPath: draft.path)
                try files.moveItem(at: draft, to: url)
            } else {
                // Keeps the permissions and other attributes of the old file.
                _ = try files.replaceItemAt(url, withItemAt: draft)
            }
        case .link(let url, let target):
            try files.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
            try files.createSymbolicLink(atPath: url.path, withDestinationPath: target)
        case .remove(let url):
            try files.removeItem(at: url)
        case .move(let url, let place):
            try files.createDirectory(at: place.deletingLastPathComponent(), withIntermediateDirectories: true)
            try files.moveItem(at: url, to: place)
        case .makeFolder(let url):
            try files.createDirectory(at: url, withIntermediateDirectories: true)
        case .clear(let url):
            if Self.target(of: url) == nil, (try? files.contentsOfDirectory(atPath: url.path))?.isEmpty == true { try files.removeItem(at: url) }
        }
    }

    // MARK: Looking

    /// A settings file that could be read before has to stay readable.
    private static func isSound(_ text: String, insteadOf old: String, at url: URL) -> Bool {
        guard url.pathExtension == "json", isJSON(old) else { return true }
        return isJSON(text)
    }

    private static func isJSON(_ text: String) -> Bool {
        guard (try? JSONSerialization.jsonObject(with: Data(text.utf8))) != nil else { return false }
        // Foundation puts up with a comma before a closing bracket. The agents may not.
        return !text.replacing(/"(?:[^"\\]|\\.)*"/, with: "0").contains(/,\s*[}\]]/)
    }

    private static func hash(_ data: Data) -> String { SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined() }

    private static func target(of url: URL) -> String? { try? FileManager.default.destinationOfSymbolicLink(atPath: url.path) }

    /// Everything in a folder that isn't a folder itself. For a file or a link, only that.
    private static func files(in url: URL) -> [String] {
        guard isTaken(url) else { return [] }
        guard target(of: url) == nil, let paths = try? FileManager.default.subpathsOfDirectory(atPath: url.path) else { return [url.path] }
        return paths.map { url.path + "/" + $0 }.filter { path in
            var isFolder: ObjCBool = false
            FileManager.default.fileExists(atPath: path, isDirectory: &isFolder)
            return !isFolder.boolValue || target(of: URL(filePath: path)) != nil
        }
    }

    private static func `is`(_ url: URL, in folder: URL) -> Bool { url.path == folder.path || url.path.hasPrefix(folder.path + "/") }

    /// Also true for a link that leads nowhere.
    private static func isTaken(_ url: URL) -> Bool { target(of: url) != nil || FileManager.default.fileExists(atPath: url.path) }
}
