import Foundation

/// Collects the setup of a Mac: rules about the user, skills, MCP servers and the names of plugins.
/// What belongs to a project stays with the project, and keys stay on this Mac.
nonisolated struct BackupMaker {
    let home: HomeFolder
    let scan: ScanResult

    private static let agentFolders = [".claude", ".codex", ".gemini", ".agents"]
    /// Things that come back by themselves, and are often large.
    private static let skippedNames: Set = [".git", "node_modules", ".venv", "venv", "__pycache__", ".DS_Store"]
    private static let largestFile = 1_000_000
    private static let largestSkill = 3_000_000
    private static let largestTotal = 7_000_000

    func backup() -> Backup {
        var left = Self.largestTotal
        let rules = rules()
        left -= rules.reduce(0) { $0 + $1.size }
        var items = rules + skills(left: &left) + servers() + plugins()
        // Two items may never go to the same place.
        var seen = Set<String>()
        items = items.filter { seen.insert($0.id).inserted }
        return Backup(home: home.url.path, items: items)
    }

    // MARK: Rules

    private func rules() -> [BackupItem] {
        var places: [(url: URL, agent: AITool)] = []
        func add(_ urls: [URL], for agent: AITool) { places += urls.map { ($0, agent) } }
        add([home[".claude/CLAUDE.md"]] + home.markdownFiles(in: home[".claude/rules"]), for: .claude)
        add([home[".codex/AGENTS.override.md"], home[".codex/AGENTS.md"]], for: .codex)
        add(["GEMINI.md", "AGENTS.md", "config/AGENTS.md", "config/GEMINI.md"].map { home[".gemini/" + $0] } + home.markdownFiles(in: home[".gemini/config/rules"]), for: .gemini)
        places = places.filter { scan.installs[$0.agent] != nil && isRules($0.url) }

        // Files that rules pull in with "@path". These may pull in others.
        var index = 0
        while index < places.count {
            let (url, agent) = places[index]
            index += 1
            guard agent == .claude, let text = home.text(of: url) else { continue }
            for file in RuleImports.files(in: text, at: url, home: home) where isRules(file) && !places.contains(where: { $0.url == file }) {
                places.append((file, .claude))
            }
        }

        return grouped(places).compactMap { real, urls, agents in
            guard let text = home.text(of: real) else { return nil }
            let clean = SecretRemover.removingCertainKeys(in: text)
            return BackupItem(
                kind: .rules, name: urls[0].lastPathComponent, agents: agents, path: home.shortPath(urls[0]), links: urls.dropFirst().map(home.shortPath),
                files: [BackupItem.File(path: "", data: Data(clean.utf8))],
                missing: clean == text ? [] : ["A key in \(urls[0].lastPathComponent)"]
            )
        }
    }

    private func isRules(_ file: URL) -> Bool { BackupPlace.isRules(home.shortPath(file)) && home.text(of: file) != nil }

    /// Several places may lead to one file. The first one in a folder of the agents becomes the real one on the next Mac.
    private func grouped(_ places: [(url: URL, agent: AITool)]) -> [(real: URL, urls: [URL], agents: [AITool])] {
        var order: [String] = [], groups: [String: (urls: [URL], agents: Set<AITool>)] = [:]
        for (url, agent) in places {
            let real = url.resolvingSymlinksInPath().path
            if groups[real] == nil { order.append(real) }
            groups[real, default: ([], [])].agents.insert(agent)
            if !groups[real]!.urls.contains(url) { groups[real]!.urls.append(url) }
        }
        return order.map { real in
            let group = groups[real]!
            // Where it really is, when that is one of the places.
            let first = group.urls.first { $0.path == real } ?? group.urls[0]
            return (URL(filePath: real), [first] + group.urls.filter { $0 != first }, AITool.allCases.filter(group.agents.contains))
        }
    }

    // MARK: Skills

    private func skills(left: inout Int) -> [BackupItem] {
        var places: [(url: URL, agent: AITool)] = []
        for (folder, agents) in [(".claude/skills", [AITool.claude]), (".codex/skills", [.codex]), (".gemini/config/skills", [.gemini]), (".agents/skills", [.codex, .gemini])] {
            for child in home.children(of: home[folder]) where BackupPlace.isSkill(home.shortPath(child)) && home.exists(child.appending(path: "SKILL.md")) {
                places += agents.filter { scan.installs[$0] != nil }.map { (child, $0) }
            }
        }
        var items: [BackupItem] = []
        for (real, urls, agents) in grouped(places) {
            var files: [BackupItem.File] = [], missing: [String] = [], size = 0
            for path in paths(in: real, missing: &missing) {
                let url = real.appending(path: path), name = url.lastPathComponent
                guard let data = try? Data(contentsOf: url) else { continue }
                if Self.isPrivate(name) || data.count > Self.largestFile || size + data.count > Self.largestSkill {
                    missing.append(path)
                    continue
                }
                var file = BackupItem.File(path: path, data: data, isExecutable: FileManager.default.isExecutableFile(atPath: url.path))
                if let text = String(validating: data, as: UTF8.self) {
                    let clean = SecretRemover.removingCertainKeys(in: text)
                    if clean != text {
                        missing.append("A key in \(path)")
                        file = BackupItem.File(path: path, data: Data(clean.utf8), isExecutable: file.isExecutable)
                    }
                }
                size += file.data.count
                files.append(file)
            }
            // Half a skill is worse than none.
            guard files.contains(where: { $0.path == "SKILL.md" }), size <= left else { continue }
            left -= size
            items.append(BackupItem(
                kind: .skill, name: urls[0].lastPathComponent, agents: agents, path: home.shortPath(urls[0]), links: urls.dropFirst().map(home.shortPath), files: files, missing: missing
            ))
        }
        return items
    }

    private func paths(in folder: URL, below path: String = "", missing: inout [String]) -> [String] {
        var paths: [String] = []
        for child in home.children(of: folder) where !Self.skippedNames.contains(child.lastPathComponent) {
            let name = path + child.lastPathComponent
            guard home.isFolder(child) else {
                if home.exists(child) { paths.append(name) }
                continue
            }
            // A link to a folder may lead back here, or to something much larger.
            if (try? FileManager.default.destinationOfSymbolicLink(atPath: child.path)) != nil { missing.append(name) } else { paths += self.paths(in: child, below: name + "/", missing: &missing) }
        }
        return paths
    }

    private static func isPrivate(_ name: String) -> Bool {
        (name.hasPrefix(".env") && !name.contains(/example|sample|template/)) || name.contains(/\.(?:pem|p8|p12|pfx|key|keychain|jks)$/) || ["id_rsa", "id_ed25519", ".npmrc", ".netrc"].contains(name)
    }

    // MARK: MCP servers

    private func servers() -> [BackupItem] {
        ServerEntry.all(in: home, for: Set(scan.installs.keys)).compactMap { entry in
            var stripper = KeyStripper(server: entry.name)
            let settings = Self.replacing(home.url.path, with: Backup.homeMark, in: stripper.strip(entry.settings))
            guard JSONSerialization.isValidJSONObject(settings), !entry.settings.isEmpty else { return nil }
            // A server for a folder outside of the home folder means nothing on another Mac.
            let project = entry.project.map { home.shortPath(URL(filePath: $0)) }
            if let project, !project.hasPrefix("~/") { return nil }
            return BackupItem(
                kind: .mcp, name: entry.name, agents: [entry.agent], path: home.shortPath(entry.url),
                project: project, settings: JSONText.write(settings), missing: stripper.names
            )
        }
    }

    /// Only whole folder names: "/Users/ada" is not a part of "/Users/adam".
    static func replacing(_ path: String, with new: String, in value: Any) -> Any {
        switch value {
        case let text as String: replacing(path, with: new, in: text)
        case let list as [Any]: list.map { replacing(path, with: new, in: $0) }
        case let table as [String: Any]: table.mapValues { replacing(path, with: new, in: $0) }
        default: value
        }
    }

    static func replacing(_ path: String, with new: String, in text: String) -> String {
        var result = "", rest = text[...]
        while let range = rest.range(of: path) {
            let isWhole = rest[range.upperBound...].first.map { !$0.isLetter && !$0.isNumber && !"-_.".contains($0) } ?? true
            result += rest[..<range.lowerBound] + (isWhole ? new : path)
            rest = rest[range.upperBound...]
        }
        return result + rest
    }

    // MARK: Plugins

    private func plugins() -> [BackupItem] {
        let codex = home.text(of: home[".codex/config.toml"]).map(TOMLText.init)
        let known = home.json(at: home[".claude/plugins/known_marketplaces.json"]) ?? [:]

        /// Only a place on GitHub means the same on another Mac.
        func add(_ marketplace: String, with command: String, from address: String?) -> [String] {
            let name = address?.firstMatch(of: /(?:^|github\.com[\/:])([\w.\-]+\/[\w.\-]+?)(?:\.git)?\/?$/).map { String($0.1) }
            // This one is there from the start.
            return marketplace == "claude-plugins-official" && command.hasPrefix("claude") ? [] : name.map { [command + " " + $0] } ?? []
        }

        return AITool.allCases.flatMap { tool in
            (scan.plugins[tool] ?? []).sorted().compactMap { name in
                let marketplace = name.split(separator: "@").dropFirst().first.map(String.init) ?? ""
                let commands: [String]
                switch tool {
                case .claude:
                    let source = (known[marketplace] as? [String: Any])?["source"] as? [String: Any]
                    commands = add(marketplace, with: "claude plugin marketplace add", from: (source?["repo"] ?? source?["url"]) as? String) + ["claude plugin install \(name)"]
                case .codex:
                    let table = ["marketplaces", marketplace]
                    // Comes with Codex itself.
                    if codex?.entry("source_type", in: table)?.string == "local" { return nil }
                    commands = add(marketplace, with: "codex plugin marketplace add", from: codex?.entry("source", in: table)?.string) + ["codex plugin add \(name)"]
                case .gemini: commands = ["agy plugin install \(name)"]
                }
                // These end up in a terminal. A name with anything else in it is not one of a plugin.
                guard name.wholeMatch(of: /[\w.\-]+(?:@[\w.\-]+)?/) != nil else { return nil }
                return BackupItem(kind: .plugin, name: name, agents: [tool], path: tool.rawValue, install: commands.joined(separator: "\n"))
            }
        }
    }
}

nonisolated private extension BackupItem {
    var size: Int { files.reduce(0) { $0 + $1.data.count } }
}
