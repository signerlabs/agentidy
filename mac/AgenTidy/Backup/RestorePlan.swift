import Foundation

/// Compares a backup with this Mac and works out how to bring over what isn't here yet.
/// Nothing that is already on this Mac is replaced unless the user asks for that one thing.
nonisolated struct RestorePlan: Equatable, Sendable {
    let entries: [RestoreEntry]

    init(_ backup: Backup, home: HomeFolder, scan: ScanResult) {
        let builder = Builder(backup: backup, home: home, scan: scan)
        entries = backup.items.flatMap(builder.entries)
    }

    /// `keys` holds what the user typed in for each server. A server without all of its keys stays out.
    func actions(for chosen: Set<RestoreEntry.ID>, keys: [RestoreEntry.ID: [String: String]], home: HomeFolder) throws(ChangeProblem) -> [FileAction] {
        let picked = entries.filter { chosen.contains($0.id) && $0.canRestore }
        var actions = picked.flatMap(\.actions)
        var servers: [URL: [ServerEntry]] = [:]
        for entry in picked where entry.item.kind == .mcp && Self.isComplete(entry, keys: keys[entry.id]) {
            guard let agent = entry.item.agents.first, let text = entry.item.settings, let url = home.place(entry.item.path) else { continue }
            let filled = KeyStripper.fill(Self.table(from: text), with: keys[entry.id] ?? [:])
            let settings = BackupMaker.replacing(Backup.homeMark, with: home.url.path, in: filled) as? [String: Any] ?? [:]
            servers[url, default: []].append(ServerEntry(name: entry.item.name, agent: agent, url: url, project: entry.item.project.flatMap(home.place)?.path, settings: settings))
        }
        for (url, entries) in servers.sorted(by: { $0.key.path < $1.key.path }) {
            guard let action = ServerEntry.action(putting: entries, in: url, home: home) else { throw .fileChanged(url) }
            actions.append(action)
        }
        return actions
    }

    static func isComplete(_ entry: RestoreEntry, keys: [String: String]?) -> Bool {
        entry.keys.allSatisfy { keys?[$0]?.isEmpty == false }
    }

    static func table(from json: String) -> [String: Any] {
        (try? JSONSerialization.jsonObject(with: Data(json.utf8))) as? [String: Any] ?? [:]
    }
}

nonisolated private struct Builder {
    let backup: Backup
    let home: HomeFolder
    let scan: ScanResult
    let servers: [BackupItem]

    init(backup: Backup, home: HomeFolder, scan: ScanResult) {
        self.backup = backup
        self.home = home
        self.scan = scan
        // Made the same way as the backup, so the two can be compared.
        servers = BackupMaker(home: home, scan: scan).backup().items.filter { $0.kind == .mcp }
    }

    func entries(for item: BackupItem) -> [RestoreEntry] {
        let hasAgent = item.agents.contains { scan.installs[$0] != nil }
        switch item.kind {
        case .rules, .skill:
            // Whatever the backup says, only ever writes where rules and skills belong.
            let isAllowed = item.kind == .skill ? BackupPlace.isSkill : BackupPlace.isRules
            guard ([item.path] + item.links).allSatisfy(isAllowed), !item.files.isEmpty,
                  item.kind == .skill ? item.files.allSatisfy({ BackupPlace.isInside($0.path) }) : item.files.map(\.path) == [""]
            else { return [] }
            return files(for: item).map { entry in
                var entry = entry
                entry.hasAgent = hasAgent
                return entry
            }
        case .mcp:
            guard ["~/.claude.json", "~/.codex/config.toml", "~/.gemini/config/mcp_config.json"].contains(item.path), item.project.map(isSafe) ?? true else { return [] }
            let here = servers.first { $0.id == item.id }
            let state: RestoreEntry.State = here == nil ? .new : here?.settings == item.settings ? .same : .different
            let hasProject = item.project.flatMap(home.place).map(home.isFolder) ?? true
            return [RestoreEntry(item: item, place: item.project ?? item.path, state: state, hasAgent: hasAgent, hasProject: hasProject)]
        case .plugin:
            guard item.install.map(BackupPlace.isInstall) ?? true else { return [] }
            let isHere = item.agents.contains { scan.plugins[$0]?.contains(item.name) == true }
            return [RestoreEntry(item: item, place: item.path, state: isHere ? .same : .new, hasAgent: hasAgent)]
        }
    }

    private func isSafe(_ path: String) -> Bool { path.hasPrefix("~/") && !path.split(separator: "/").contains("..") }

    /// One for the file or folder itself, and one more for each place that should lead to it and holds something else.
    private func files(for item: BackupItem) -> [RestoreEntry] {
        let place = home.place(item.path)!
        let content = item.files.map { BackupItem.File(path: $0.path, data: adapted($0.data), isExecutable: $0.isExecutable) }
        var state = state(of: place, comparedTo: content)
        var actions = state == .same ? [] : actions(putting: content, at: place, replacing: state == .different)
        var others: [RestoreEntry] = []
        for link in item.links {
            let url = home.place(link)!
            switch self.state(of: url, comparedTo: content) {
            case .new:
                actions.append(.addLink(url, to: place.path))
                if state == .same { state = .new }
            case .same: break
            case .different: others.append(RestoreEntry(item: item, place: link, state: .different, actions: [.setAside(url), .addLink(url, to: place.path)]))
            }
        }
        return [RestoreEntry(item: item, place: item.path, state: state, actions: actions)] + others
    }

    private func state(of place: URL, comparedTo files: [BackupItem.File]) -> RestoreEntry.State {
        guard home.exists(place) else { return home.deadTarget(of: place) == nil ? .new : .different }
        if files.first?.path == "", let text = TextFile(place)?.text, text.allSatisfy(\.isWhitespace) { return .new }
        let isSame = files.allSatisfy { file in
            guard let data = try? Data(contentsOf: file.path.isEmpty ? place : place.appending(path: file.path)) else { return false }
            // A key that was taken out of the backup is no difference.
            return data == file.data || String(validating: data, as: UTF8.self).map { Data(SecretRemover.removingCertainKeys(in: $0).utf8) == file.data } == true
        }
        return isSame ? .same : .different
    }

    private func actions(putting files: [BackupItem.File], at place: URL, replacing: Bool) -> [FileAction] {
        if files.first?.path == "" {
            // An empty file is still a file.
            return [home.exists(place) ? .replaceFile(place, files[0].data) : .createFile(place, files[0].data, isExecutable: false)]
        }
        return (replacing ? [.setAside(place)] : []) + files.map { .createFile(place.appending(path: $0.path), $0.data, isExecutable: $0.isExecutable) }
    }

    /// Rules and scripts may name files in the old home folder.
    private func adapted(_ data: Data) -> Data {
        guard backup.home.count > 1, backup.home != home.url.path, let text = String(validating: data, as: UTF8.self) else { return data }
        return Data(BackupMaker.replacing(backup.home, with: home.url.path, in: text).utf8)
    }
}
