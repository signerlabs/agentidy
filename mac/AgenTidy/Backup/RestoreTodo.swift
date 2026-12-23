import Foundation

/// Something a restore can't do by itself.
nonisolated struct RestoreTodo: Identifiable, Equatable, Sendable {
    let id: String
    let symbol: String
    let title: String
    let detail: String
    /// To copy and run in Terminal.
    var command: String?
    var link: URL?
}

nonisolated extension RestorePlan {
    /// What is left after bringing over the chosen things. `isMissing` tells whether a program is absent from this Mac.
    func todos(after chosen: Set<RestoreEntry.ID>, keys: [RestoreEntry.ID: [String: String]], isMissing: (String) -> Bool) -> [RestoreTodo] {
        let restored = entries.filter { chosen.contains($0.id) && $0.canRestore }
        let servers = restored.filter { $0.item.kind == .mcp }
        var todos: [RestoreTodo] = []

        for agent in AITool.allCases where restored.contains(where: { !$0.hasAgent && $0.item.agents.first == agent }) {
            todos.append(RestoreTodo(id: "agent.\(agent.rawValue)", symbol: "arrow.down.app", title: "Install \(agent.name)", detail: "Its setup is waiting for it.", link: agent.downloadPage))
        }

        let started = servers.filter { Self.isComplete($0, keys: keys[$0.id]) }
        for entry in servers where !started.contains(entry) {
            todos.append(RestoreTodo(
                id: "key.\(entry.id)", symbol: "key", title: "Add the key for \(entry.item.name)",
                detail: "It was left out because \(entry.keys.formatted()) stayed on your other computer. Restore again once you have \(entry.keys.count == 1 ? "it" : "them")."
            ))
        }

        var needs: [String: [String]] = [:]
        for entry in started {
            guard let command = Self.table(from: entry.item.settings ?? "")["command"] as? String, !command.contains("/"), isMissing(command) else { continue }
            needs[command, default: []].append(entry.item.name)
        }
        for (program, names) in needs.sorted(by: { $0.key < $1.key }) {
            todos.append(RestoreTodo(id: "program.\(program)", symbol: "shippingbox", title: "Install \(program)", detail: "\(Set(names).sorted().formatted()) can’t start without it."))
        }

        for entry in started where entry.keys.isEmpty && Self.table(from: entry.item.settings ?? "")["command"] == nil {
            let agent = entry.item.agents.first?.name ?? "your agent"
            todos.append(RestoreTodo(id: "signIn.\(entry.id)", symbol: "person.badge.key", title: "Sign in to \(entry.item.name)", detail: "\(agent) asks for it when it first uses this server."))
        }

        for project in Set(entries.filter { !$0.hasProject }.compactMap(\.item.project)).sorted() {
            let names = entries.filter { $0.item.project == project }.map(\.item.name)
            todos.append(RestoreTodo(
                id: "project.\(project)", symbol: "folder.badge.questionmark", title: "Copy \(project.split(separator: "/").last.map(String.init) ?? project) to this Mac",
                detail: "\(Set(names).sorted().formatted()) only works in \(project). Restore again once it’s there."
            ))
        }

        for entry in restored where entry.item.kind != .mcp && !entry.item.missing.isEmpty && entry.place == entry.item.path {
            let list = entry.item.missing
            todos.append(RestoreTodo(
                id: "missing.\(entry.id)", symbol: "doc.badge.ellipsis", title: "Complete \(entry.item.name)",
                detail: "Not in the backup: \(list.prefix(3).formatted())\(list.count > 3 ? " and \(list.count - 3) more" : "")."
            ))
        }

        for entry in entries where entry.item.kind == .plugin && entry.state == .new {
            guard let command = entry.item.install, let agent = entry.item.agents.first else { continue }
            let name = entry.item.name.split(separator: "@").first.map(String.init) ?? entry.item.name
            todos.append(RestoreTodo(id: "plugin.\(entry.id)", symbol: "puzzlepiece.extension", title: "Install \(name)", detail: "A \(agent.name) plugin. Run this in Terminal:", command: command))
        }
        return todos
    }
}
