import Foundation

/// Finds the installed agents and their rule files. Only reads, and never starts another program.
///
/// Where each agent looks for its rules:
/// - Claude Code: https://code.claude.com/docs/en/memory
/// - Codex: https://learn.chatgpt.com/docs/agent-configuration/agents-md
/// - Antigravity: https://antigravity.google/docs/rules
nonisolated struct MacScanner {
    let home: URL
    var applications = [URL(filePath: "/Applications")]
    var programFolders = ["/opt/homebrew/bin", "/usr/local/bin"].map { URL(filePath: $0) }

    /// Larger files are not rules someone wrote by hand.
    private static let largestFile = 300_000

    func scan() -> ScanResult {
        var result = ScanResult()
        for tool in AITool.allCases {
            let installs = installs(of: tool)
            if !installs.isEmpty { result.installs[tool] = installs }
        }
        result.ruleFiles = ruleFiles(for: Set(result.installs.keys))
        result.visited = result.ruleFiles.map(\.path)
        return result
    }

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
        let folders = [home.appending(path: ".local/bin")] + programFolders
        return folders.lazy.flatMap { folder in names.map { folder.appending(path: $0) } }.first { exists($0) }
    }

    private func app(for tool: AITool) -> URL? {
        // The Codex desktop app ships as ChatGPT.
        let names = switch tool {
        case .claude: ["Claude.app"]
        case .codex: ["ChatGPT.app", "Codex.app"]
        case .gemini: ["Antigravity.app"]
        }
        let folders = applications + [home.appending(path: "Applications")]
        return folders.lazy.flatMap { folder in names.map { folder.appending(path: $0) } }.first { app in
            exists(app) && (tool != .codex || Bundle(url: app)?.bundleIdentifier == "com.openai.codex")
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
            let versions = children(of: home.appending(path: "Library/Application Support/Claude/claude-code"))
                .map(\.lastPathComponent)
                .filter { $0.wholeMatch(of: /\d+\.\d+\.\d+/) != nil }
            return versions.max { $0.compare($1, options: .numeric) == .orderedAscending }
        case .codex:
            let package = app.appending(path: "Contents/Resources/codex-cli/codex-package.json")
            let version = json(at: package)?["version"] as? String
            return version?.firstMatch(of: /^\d+\.\d+\.\d+/).map { String($0.0) }
        case .gemini: return Bundle(url: app)?.infoDictionary?["CFBundleShortVersionString"] as? String
        }
    }

    // MARK: Rules

    private func ruleFiles(for tools: Set<AITool>) -> [RuleFile] {
        var files: [RuleFile] = []
        /// Where each real file is in `files`, so links to one file count once.
        var positions: [String: Int] = [:]

        func add(_ url: URL, for tool: AITool) {
            guard tools.contains(tool) else { return }
            let real = url.resolvingSymlinksInPath()
            if let position = positions[real.path] {
                files[position].agents.insert(tool)
            } else if let content = text(of: real) {
                positions[real.path] = files.count
                files.append(RuleFile(path: shortPath(url), url: real, agents: [tool], content: content))
            }
        }

        let claude = home.appending(path: ".claude"), codex = home.appending(path: ".codex"), gemini = home.appending(path: ".gemini")
        add(claude.appending(path: "CLAUDE.md"), for: .claude)
        for rule in markdownFiles(in: claude.appending(path: "rules")) { add(rule, for: .claude) }
        if let rules = firstWithText(["AGENTS.override.md", "AGENTS.md"], in: codex) { add(rules, for: .codex) }
        for name in ["AGENTS.md", "GEMINI.md", "config/AGENTS.md", "config/GEMINI.md"] { add(gemini.appending(path: name), for: .gemini) }
        for rule in markdownFiles(in: gemini.appending(path: "config/rules")) { add(rule, for: .gemini) }

        for project in projects() {
            let parents = foldersFromHome(to: project)
            let claudeNames = ["CLAUDE.md", ".claude/CLAUDE.md", "CLAUDE.local.md"]
            for folder in parents {
                for name in claudeNames { add(folder.appending(path: name), for: .claude) }
                for rule in markdownFiles(in: folder.appending(path: ".claude/rules")) { add(rule, for: .claude) }
            }
            // Codex and Antigravity start at the top of the repository, or stay in the folder when there is none.
            let top = parents.firstIndex { exists($0.appending(path: ".git")) } ?? parents.count - 1
            let readsAgentsFile = !parents.contains { folder in claudeNames.contains { exists(folder.appending(path: $0)) } }
            for folder in parents[top...] {
                if let rules = firstWithText(["AGENTS.override.md", "AGENTS.md"], in: folder) { add(rules, for: .codex) }
                for name in ["AGENTS.md", "GEMINI.md", ".agents/AGENTS.md", ".agents/GEMINI.md"] { add(folder.appending(path: name), for: .gemini) }
                for rule in markdownFiles(in: folder.appending(path: ".agents/rules")) { add(rule, for: .gemini) }
                // Claude Code only turns to AGENTS.md when there is no CLAUDE.md in the folder or above it.
                if readsAgentsFile { add(folder.appending(path: "AGENTS.md"), for: .claude) }
            }
        }
        return files
    }

    /// The folders Claude Code and Codex have been used in, as they noted themselves.
    private func projects() -> [URL] {
        var paths: [String] = []
        if let projects = json(at: home.appending(path: ".claude.json"))?["projects"] as? [String: Any] {
            paths += projects.keys.sorted()
        }
        if let settings = try? String(contentsOf: home.appending(path: ".codex/config.toml"), encoding: .utf8) {
            paths += settings.matches(of: /(?m)^\[projects\.(?:"([^"\n]+)"|'([^'\n]+)')\]/).map { String($0.1 ?? $0.2 ?? "") }
        }
        var seen = Set<String>()
        return paths.map { URL(filePath: $0).standardizedFileURL }.filter { folder in
            isInsideHome(folder) && !isTemporaryCopy(folder) && seen.insert(folder.path).inserted && isFolder(folder)
        }
    }

    /// Agents make extra copies of a project to work in. Their rules repeat the project's own.
    private func isTemporaryCopy(_ folder: URL) -> Bool {
        let parts = folder.pathComponents
        return zip(parts, parts.dropFirst()).contains { [".claude", ".codex"].contains($0) && $1 == "worktrees" }
    }

    // MARK: Files

    private func isInsideHome(_ url: URL) -> Bool { url.path.hasPrefix(home.path + "/") }

    /// The project's folder and its parents below the home folder, topmost first.
    private func foldersFromHome(to project: URL) -> [URL] {
        var folders: [URL] = [], folder = project
        while isInsideHome(folder) {
            folders.insert(folder, at: 0)
            folder.deleteLastPathComponent()
        }
        return folders
    }

    private func shortPath(_ url: URL) -> String {
        isInsideHome(url) ? "~" + url.path.dropFirst(home.path.count) : url.path
    }

    private func exists(_ url: URL) -> Bool { FileManager.default.fileExists(atPath: url.path) }

    private func isFolder(_ url: URL) -> Bool {
        var isFolder: ObjCBool = false
        return FileManager.default.fileExists(atPath: url.path, isDirectory: &isFolder) && isFolder.boolValue
    }

    private func json(at url: URL) -> [String: Any]? {
        (try? Data(contentsOf: url)).flatMap { try? JSONSerialization.jsonObject(with: $0) as? [String: Any] }
    }

    private func children(of folder: URL) -> [URL] {
        (try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)) ?? []
    }

    private func markdownFiles(in folder: URL) -> [URL] {
        children(of: folder).sorted { $0.path < $1.path }.flatMap { child in
            isFolder(child) ? markdownFiles(in: child) : child.pathExtension == "md" ? [child] : []
        }
    }

    /// Codex takes the first of these that has anything in it.
    private func firstWithText(_ names: [String], in folder: URL) -> URL? {
        names.lazy.map { folder.appending(path: $0) }.first { text(of: $0) != nil }
    }

    private func text(of url: URL) -> String? {
        guard let values = try? url.resolvingSymlinksInPath().resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey]),
              values.isRegularFile == true, let size = values.fileSize, size > 0, size <= Self.largestFile,
              let text = try? String(contentsOf: url, encoding: .utf8), !text.allSatisfy(\.isWhitespace)
        else { return nil }
        return text
    }
}
