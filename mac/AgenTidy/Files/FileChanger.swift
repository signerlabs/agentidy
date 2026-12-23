import CryptoKit
import Foundation

/// Changes files on this Mac and takes changes back. The original is saved before anything is written,
/// and a change that touches several files is made in all of them or in none.
///
/// Claude Code keeps its sign-in in `.claude.json`, next to the MCP servers. Of that file only the changed
/// lines are saved, never a copy.
nonisolated struct FileChanger: Sendable {
    /// One folder per change: `change.json` and a copy of every file it edited.
    let folder: URL

    init(home: URL) {
        folder = home.appending(path: "Library/Application Support/AgenTidy/History")
    }

    // MARK: Change

    func apply(_ actions: [FileAction], title: String, findingID: String) throws(ChangeProblem) -> SavedChange {
        let id = UUID()
        var steps: [SavedChange.Step] = [], originals: [String: Data] = [:], work: [Work] = []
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
                guard !Self.isTaken(url) else { throw .fileChanged(url) }
                steps.append(.created(url, result: Self.hash(Data(text.utf8))))
                work.append(.write(Data(text.utf8), to: url))
            case .addLink(let url, let target):
                guard !Self.isTaken(url) else { throw .fileChanged(url) }
                steps.append(.linked(url, to: target))
                work.append(.link(url, to: target))
            case .removeLink(let url, let target):
                guard Self.target(of: url) == target else { throw .fileChanged(url) }
                steps.append(.unlinked(url, to: target))
                work.append(.remove(url))
            }
        }

        let change = SavedChange(id: id, date: .now, title: title, findingID: findingID, steps: steps)
        do {
            try save(change, originals: originals)
        } catch {
            try? FileManager.default.removeItem(at: folder(of: id))
            throw .noBackup
        }
        do throws(ChangeProblem) {
            try run(work)
        } catch {
            try? FileManager.default.removeItem(at: folder(of: id))
            throw error
        }
        return change
    }

    // MARK: Undo

    func undo(_ change: SavedChange) throws(ChangeProblem) -> SavedChange {
        var work: [Work] = []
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
            case .linked(_, let target):
                guard Self.isTaken(url) else { continue }
                guard Self.target(of: url) == target else { throw .cannotUndo(url, copy: nil) }
                work.append(.remove(url))
            case .unlinked(_, let target):
                guard Self.target(of: url) != target else { continue }
                guard !Self.isTaken(url) else { throw .cannotUndo(url, copy: nil) }
                work.append(.link(url, to: target))
            }
        }
        try run(work)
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
        case write(Data, to: URL)
        case link(URL, to: String)
        case remove(URL)

        var url: URL {
            switch self {
            case .write(_, let url), .link(let url, _), .remove(let url): url
            }
        }
    }

    private func run(_ work: [Work]) throws(ChangeProblem) {
        var reversals: [Work] = []
        for item in work {
            do {
                let reversal: Work = if let target = Self.target(of: item.url) {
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
        case .write(let data, let url):
            let isNew = !Self.isTaken(url)
            if isNew { try files.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true) }
            // The file is finished somewhere else first, so nobody ever reads half of it.
            let drafts = try files.url(for: .itemReplacementDirectory, in: .userDomainMask, appropriateFor: url, create: true)
            defer { try? files.removeItem(at: drafts) }
            let draft = drafts.appending(path: url.lastPathComponent)
            try data.write(to: draft)
            if isNew {
                // New files may hold a key that was moved out of a shared one.
                try files.setAttributes([.posixPermissions: 0o600], ofItemAtPath: draft.path)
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
        return !text.replacing(/"(?:[^"\\]|\\.)*"/, with: "").contains(/,\s*[}\]]/)
    }

    private static func hash(_ data: Data) -> String { SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined() }

    private static func target(of url: URL) -> String? { try? FileManager.default.destinationOfSymbolicLink(atPath: url.path) }

    /// Also true for a link that leads nowhere.
    private static func isTaken(_ url: URL) -> Bool { target(of: url) != nil || FileManager.default.fileExists(atPath: url.path) }
}
