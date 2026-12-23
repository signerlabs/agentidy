import Foundation

nonisolated extension ServerSwitch {
    /// Turns servers of one agent off, with one change per file. Nil when that isn't possible for each of them.
    static func option(turningOff servers: [MCPServer]) -> FixOption? {
        guard servers.count > 1 else { return servers.first.flatMap { change(turningOff: $0) }.map { FixOption(id: "off", title: $0.title, changes: [$0.change]) } }
        var changes: [FileChange] = []
        for (url, group) in Dictionary(grouping: servers, by: \.url).sorted(by: { $0.key.path < $1.key.path }) {
            guard let file = TextFile(url) else { return nil }
            var text = TextLines(file.text)
            for server in group {
                guard let off = turnOff(server, in: text.lines), text.apply([off.edit]) != nil else { return nil }
            }
            changes.append(FileChange(path: group[0].path, url: url, edits: LineEdit.edits(from: TextLines(file.text).lines, to: text.lines)))
        }
        return FixOption(id: "off", title: servers[0].agent == .claude ? "Remove the \(servers.count) servers" : "Turn the \(servers.count) servers off", changes: changes)
    }
}
