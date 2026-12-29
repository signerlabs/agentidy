import Foundation

/// Finds the installed agents and how they are set up. Only reads, and never starts another program.
///
/// Where each agent looks for its rules, skills and MCP servers:
/// - Claude Code: https://code.claude.com/docs/en/memory, /skills and /mcp
/// - Codex: https://learn.chatgpt.com/docs/agent-configuration/agents-md, /docs/build-skills and /docs/extend/mcp
/// - Antigravity: https://antigravity.google/docs/rules, /skills and /mcp
nonisolated struct MacScanner {
    let home: HomeFolder
    var applications = [URL(filePath: "/Applications")]
    var programFolders = ["/opt/homebrew/bin", "/usr/local/bin"].map { URL(filePath: $0) }

    init(home: URL) {
        self.home = HomeFolder(url: home)
    }

    init(home: URL, applications: [URL], programFolders: [URL]) {
        self.home = HomeFolder(url: home)
        self.applications = applications
        self.programFolders = programFolders
    }

    /// For a home folder with changes that haven't been made.
    init(home: HomeFolder) {
        self.home = home
    }

    func scan() -> ScanResult {
        var result = ScanResult()
        for tool in AITool.allCases {
            let installs = installs(of: tool)
            if !installs.isEmpty { result.installs[tool] = installs }
        }
        let codex = TextFile(home[".codex/config.toml"]).map { TOMLText($0.text) }
        result.projects = projects(codex: codex)
        addRules(to: &result, codex: codex)
        addSkills(to: &result, codex: codex)
        addServers(to: &result, codex: codex)
        addPlugins(to: &result, codex: codex)
        result.findings = SetupChecker(home: home, programs: programs, scan: result).findings()
        result.visited = result.ruleFiles.map(\.path) + result.skills.map(\.path) + result.servers.map(\.path)
        return result
    }

    /// Only the rules and skills, for the agents and projects an earlier scan found. That is all it
    /// takes to tell what the agents read.
    func rulesAndSkills(like scan: ScanResult) -> ScanResult {
        var result = ScanResult()
        result.installs = scan.installs
        result.projects = scan.projects
        let codex = home.toml(at: home[".codex/config.toml"])
        addRules(to: &result, codex: codex)
        addSkills(to: &result, codex: codex)
        return result
    }

    var programs: ProgramFinder { ProgramFinder(home: home, folders: programFolders) }

    // MARK: Agents

    private func installs(of tool: AITool) -> [ToolInstall] {
        var installs: [ToolInstall] = []
        if let program = program(for: tool) {
            installs.append(ToolInstall(place: .terminal, version: version(ofProgram: program)))
        }
        if let app = app(for: tool) {
            installs.append(ToolInstall(place: .desktop, version: version(of: tool, in: app)))
        }
        return installs
    }

    private func program(for tool: AITool) -> URL? {
        let names = switch tool {
        case .claude: ["claude"]
        case .codex: ["codex"]
        case .gemini: ["agy", "gemini"]
        }
        let folders = [home[".local/bin"]] + programFolders
        return folders.lazy.flatMap { folder in names.map { folder.appending(path: $0) } }.first { home.exists($0) }
    }

    private func app(for tool: AITool) -> URL? {
        // The Codex desktop app ships as ChatGPT.
        let names = switch tool {
        case .claude: ["Claude.app"]
        case .codex: ["ChatGPT.app", "Codex.app"]
        case .gemini: ["Antigravity.app"]
        }
        let folders = applications + [home["Applications"]]
        return folders.lazy.flatMap { folder in names.map { folder.appending(path: $0) } }.first { app in
            home.exists(app) && (tool != .codex || Bundle(url: app)?.bundleIdentifier == "com.openai.codex")
        }
    }

    /// Installers put each version in a folder named after it and link to that.
    private func version(ofProgram program: URL) -> String? {
        for part in program.resolvingSymlinksInPath().pathComponents.reversed() {
            if let match = part.firstMatch(of: /^(\d+\.\d+\.\d+)(?:$|[-+_@])/) { return String(match.1) }
        }
        return nil
    }

    /// The version of the agent inside the desktop app, which is not the app's own version. Nil when the app doesn't say.
    private func version(of tool: AITool, in app: URL) -> String? {
        switch tool {
        case .claude:
            let versions = home.children(of: home["Library/Application Support/Claude/claude-code"])
                .map(\.lastPathComponent)
                .filter { $0.wholeMatch(of: /\d+\.\d+\.\d+/) != nil }
            return versions.max { $0.compare($1, options: .numeric) == .orderedAscending }
        case .codex:
            let package = app.appending(path: "Contents/Resources/codex-cli/codex-package.json")
            let version = home.json(at: package)?["version"] as? String
            return version?.firstMatch(of: /^\d+\.\d+\.\d+/).map { String($0.0) }
        case .gemini: return Bundle(url: app)?.infoDictionary?["CFBundleShortVersionString"] as? String
        }
    }

    // MARK: Rules

    private func addRules(to result: inout ScanResult, codex settings: TOMLText?) {
        let tools = Set(result.installs.keys)
        var files: [RuleFile] = []
        /// Where each real file is in `files`, so links to one file count once.
        var positions: [String: Int] = [:]

        func add(_ url: URL, for tool: AITool) {
            guard tools.contains(tool) else { return }
            let real = home.real(url)
            if let position = positions[real.path] {
                if files[position].agents.insert(tool).inserted { result.rulePlaces[tool, default: []].append(url) }
            } else if let content = home.text(of: real) {
                positions[real.path] = files.count
                files.append(RuleFile(path: home.shortPath(url), url: real, agents: [tool], content: content))
                result.rulePlaces[tool, default: []].append(url)
            }
        }

        add(home[".claude/CLAUDE.md"], for: .claude)
        for rule in home.markdownFiles(in: home[".claude/rules"]) { add(rule, for: .claude) }
        let codexNames = ["AGENTS.override.md", "AGENTS.md"]
        if let rules = firstWithText(codexNames, in: home[".codex"]) { add(rules, for: .codex) }
        for name in ["AGENTS.md", "GEMINI.md", "config/AGENTS.md", "config/GEMINI.md"] { add(home[".gemini/" + name], for: .gemini) }
        for rule in home.markdownFiles(rightIn: home[".gemini/config/rules"]) { add(rule, for: .gemini) }

        // Codex can be told to look for other names too, and to start at something else than a repository.
        let codexProjectNames = codexNames + (settings?.entry("project_doc_fallback_filenames")?.strings ?? [])
        let codexTops = settings?.entry("project_root_markers")?.strings ?? [".git"]
        let claudeReads = ClaudeSettings(home: home, folders: []).instructionFiles
        for project in result.projects {
            let parents = home.folders(downTo: project)
            let claudeNames = ["CLAUDE.md", ".claude/CLAUDE.md", "CLAUDE.local.md"]
            // Claude Code only turns to AGENTS.md when there is no CLAUDE.md in the folder or above it, unless a setting says otherwise.
            let readsAgentsFile = switch claudeReads {
            case "claude-md-and-agents-md": true
            case "claude-md", "managed-only": false
            default: !parents.contains { folder in claudeNames.contains { home.exists(folder.appending(path: $0)) } }
            }
            for folder in parents {
                for name in claudeNames + (readsAgentsFile ? ["AGENTS.md", ".claude/AGENTS.md"] : []) { add(folder.appending(path: name), for: .claude) }
                for rule in home.markdownFiles(in: folder.appending(path: ".claude/rules")) { add(rule, for: .claude) }
            }

            // Codex leaves out the rules of a project the user said not to trust.
            let codexFolders = isUntrusted(project, by: settings) ? [] : folders(parents, from: codexTops)
            let codexFiles = codexFolders.compactMap { firstWithText(codexProjectNames, in: $0) }
            for rules in codexFiles { add(rules, for: .codex) }
            if tools.contains(.codex), !codexFiles.isEmpty { result.codexReads.append(codexFiles) }

            for folder in folders(parents, from: [".git"]) {
                for name in ["AGENTS.md", "GEMINI.md", ".agents/AGENTS.md", ".agents/GEMINI.md"] { add(folder.appending(path: name), for: .gemini) }
                for rule in home.markdownFiles(rightIn: folder.appending(path: ".agents/rules")) { add(rule, for: .gemini) }
            }
        }
        result.ruleFiles = files
    }

    /// Codex takes the first of these that has anything in it.
    private func firstWithText(_ names: [String], in folder: URL) -> URL? {
        names.lazy.map { folder.appending(path: $0) }.first { home.text(of: $0) != nil }
    }

    /// What Codex noted about the project itself counts, or else about the repository it is in.
    private func isUntrusted(_ project: URL, by settings: TOMLText?) -> Bool {
        let top = folders(home.folders(downTo: project), from: [".git"]).first
        let levels = (settings?.entries ?? []).filter { $0.key == "trust_level" && $0.table.count == 2 && $0.table[0] == "projects" }
        let level = [project, top].compactMap(\.self).lazy.compactMap { folder in
            levels.first { URL(filePath: $0.table[1]).standardizedFileURL.path == folder.path }
        }.first
        return level?.string == "untrusted"
    }

    /// The agents start at the top of the repository, or stay in the folder when there is none. In a
    /// repository inside another one, that is the inner one.
    private func folders(_ parents: [URL], from markers: [String]) -> ArraySlice<URL> {
        let top = parents.lastIndex { folder in markers.contains { home.exists(folder.appending(path: $0)) } }
        return parents[(top ?? parents.count - 1)...]
    }

    // MARK: Skills

    private func addSkills(to result: inout ScanResult, codex settings: TOMLText?) {
        var positions: [String: Int] = [:]
        let off = skillsCodexLeavesOut(settings)

        func add(_ folder: URL, for tools: [AITool], project: URL? = nil) {
            let tools = tools.filter { result.installs[$0] != nil }
            guard !tools.isEmpty else { return }
            for child in home.children(of: folder) where home.exists(child.appending(path: "SKILL.md")) {
                let real = home.real(child), file = child.appending(path: "SKILL.md")
                let isOff = off.contains(file.path) || off.contains(real.appending(path: "SKILL.md").path)
                let agents = Set(tools).subtracting(isOff ? [.codex] : [])
                guard !agents.isEmpty else { continue }
                if let position = positions[real.path] {
                    result.skills[position].agents.formUnion(agents)
                    result.skills[position].places[child, default: []].formUnion(agents)
                } else {
                    positions[real.path] = result.skills.count
                    result.skills.append(Skill(
                        name: child.lastPathComponent, path: home.shortPath(child), url: real, agents: agents, places: [child: agents],
                        project: project, frontMatter: FrontMatter(of: home.text(of: file) ?? "")
                    ))
                }
            }
        }

        add(home[".claude/skills"], for: [.claude])
        add(home[".codex/skills"], for: [.codex])
        add(home[".gemini/config/skills"], for: [.gemini])
        add(home[".agents/skills"], for: [.codex, .gemini])
        for project in result.projects {
            for folder in folders(home.folders(downTo: project), from: [".git"]) {
                add(folder.appending(path: ".claude/skills"), for: [.claude], project: folder)
                add(folder.appending(path: ".agents/skills"), for: [.codex, .gemini], project: folder)
            }
        }
        let use = home.json(at: home[".claude.json"])?["skillUsage"] as? [String: [String: Any]] ?? [:]
        result.skillUse = use.compactMapValues { ($0["lastUsedAt"] as? Double).map { Date(timeIntervalSince1970: $0 / 1000) } }
    }

    /// Codex can turn a skill off and leave its folder where it is. The last word on each one counts.
    private func skillsCodexLeavesOut(_ settings: TOMLText?) -> Set<String> {
        guard let settings else { return [] }
        var off = Set<String>()
        for (index, table) in settings.tables.enumerated() where table.name == ["skills", "config"] {
            let next = settings.tables.dropFirst(index + 1).first?.line ?? .max
            let block = settings.entries.filter { $0.table == table.name && $0.line > table.line && $0.line < next }
            guard let path = block.first(where: { $0.key == "path" })?.string else { continue }
            let place = home.place(path)?.path ?? path
            if block.first(where: { $0.key == "enabled" })?.value == "false" { off.insert(place) } else { off.remove(place) }
        }
        return off
    }

    // MARK: MCP servers

    private func addServers(to result: inout ScanResult, codex settings: TOMLText?) {
        var servers: [MCPServer] = []

        func add(_ entries: Any?, for agent: AITool, from file: URL, project: String? = nil) {
            for (name, entry) in (entries as? [String: Any] ?? [:]).sorted(by: { $0.key < $1.key }) {
                guard let entry = entry as? [String: Any] else { continue }
                servers.append(MCPServer(
                    name: name, agent: agent, path: home.shortPath(file), url: file.resolvingSymlinksInPath(),
                    command: entry["command"] as? String, isOn: entry["disabled"] as? Bool != true, project: project, settings: JSONText.write(entry)
                ))
            }
        }

        func add(_ settings: TOMLText?, from file: URL, project: String? = nil) {
            guard let settings else { return }
            let tables = ServerEntry.codexServers(in: settings)
            var names: [String] = []
            for table in settings.tables.map(\.name) where table.count == 2 && table[0] == "mcp_servers" && !names.contains(table[1]) { names.append(table[1]) }
            for name in names {
                let table = ["mcp_servers", name]
                servers.append(MCPServer(
                    name: name, agent: .codex, path: home.shortPath(file), url: file.resolvingSymlinksInPath(),
                    command: settings.entry("command", in: table)?.string, isOn: settings.entry("enabled", in: table)?.value != "false",
                    project: project, settings: JSONText.write(tables[name] ?? [:])
                ))
            }
        }

        var seen = Set<String>()
        let folders = result.projects.flatMap { home.folders(downTo: $0) }.filter { seen.insert($0.path).inserted }
        if result.installs[.claude] != nil {
            let file = home[".claude.json"], settings = home.json(at: file)
            add(settings?["mcpServers"], for: .claude, from: file)
            for (folder, project) in (settings?["projects"] as? [String: Any] ?? [:]).sorted(by: { $0.key < $1.key }) {
                add((project as? [String: Any])?["mcpServers"], for: .claude, from: file, project: folder)
            }
            for folder in folders {
                let file = folder.appending(path: ".mcp.json")
                add(home.json(at: file)?["mcpServers"], for: .claude, from: file, project: folder.path)
            }
        }
        if result.installs[.codex] != nil {
            add(settings, from: home[".codex/config.toml"])
            for folder in folders {
                let file = folder.appending(path: ".codex/config.toml")
                add(home.text(of: file).map(TOMLText.init), from: file, project: folder.path)
            }
        }
        if result.installs[.gemini] != nil {
            let file = home[".gemini/config/mcp_config.json"]
            add(home.json(at: file)?["mcpServers"], for: .gemini, from: file)
            for folder in folders {
                let file = folder.appending(path: ".agents/mcp_config.json")
                add(home.json(at: file)?["mcpServers"], for: .gemini, from: file, project: folder.path)
            }
        }
        result.servers = servers
    }

    // MARK: Plugins

    private func addPlugins(to result: inout ScanResult, codex settings: TOMLText?) {
        if result.installs[.claude] != nil, let plugins = home.json(at: home[".claude/settings.json"])?["enabledPlugins"] as? [String: Any] {
            result.plugins[.claude] = Set(plugins.filter { $0.value as? Bool != false }.keys)
        }
        if result.installs[.codex] != nil, let settings {
            let names = settings.tables.map(\.name).filter { $0.count == 2 && $0[0] == "plugins" }
            result.plugins[.codex] = Set(names.filter { settings.entry("enabled", in: $0)?.value != "false" }.map { $0[1] })
        }
        if result.installs[.gemini] != nil {
            let folders = home.children(of: home[".gemini/config/plugins"]).filter(home.isFolder)
            result.plugins[.gemini] = Set(folders.map(\.lastPathComponent))
            result.pluginFolders[.gemini] = Dictionary(uniqueKeysWithValues: folders.map { ($0.lastPathComponent, $0) })
        }
        // Claude Code notes where each one is. Codex has a folder for every version, and which one counts is only clear when there is one.
        let installed = home.json(at: home[".claude/plugins/installed_plugins.json"])?["plugins"] as? [String: [[String: Any]]] ?? [:]
        for name in result.plugins[.claude] ?? [] {
            guard let path = installed[name]?.compactMap({ $0["installPath"] as? String }).first else { continue }
            result.pluginFolders[.claude, default: [:]][name] = URL(filePath: path)
        }
        for name in result.plugins[.codex] ?? [] {
            let parts = name.split(separator: "@")
            guard parts.count == 2 else { continue }
            let versions = home.children(of: home[".codex/plugins/cache/\(parts[1])/\(parts[0])"]).filter(home.isFolder)
            if versions.count == 1 { result.pluginFolders[.codex, default: [:]][name] = versions[0] }
        }
    }

    // MARK: Projects

    /// The folders Claude Code and Codex have been used in, as they noted themselves.
    private func projects(codex settings: TOMLText?) -> [URL] {
        var paths = (home.json(at: home[".claude.json"])?["projects"] as? [String: Any] ?? [:]).keys.sorted()
        paths += (settings?.tables ?? []).filter { $0.name.count == 2 && $0.name[0] == "projects" }.map { $0.name[1] }
        var seen = Set<String>()
        return paths.map { URL(filePath: $0).standardizedFileURL }.filter { folder in
            home.contains(folder) && !isTemporaryCopy(folder) && seen.insert(folder.path).inserted && home.isFolder(folder)
        }
    }

    /// Agents make extra copies of a project to work in. Their rules repeat the project's own.
    private func isTemporaryCopy(_ folder: URL) -> Bool {
        let parts = folder.pathComponents
        return zip(parts, parts.dropFirst()).contains { [".claude", ".codex"].contains($0) && $1 == "worktrees" }
    }
}
