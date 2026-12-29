import Foundation

/// Works out what each agent reads of the user's rules and skills, and when it reads it: with every
/// request, only while it works in one project, or only once it uses something. Follows what the makers
/// say about their agents, as it stood on 2026-12-29:
/// - Claude Code 2.1.358: https://code.claude.com/docs/en/memory and /skills
/// - Codex 0.180.0: https://learn.chatgpt.com/docs/agent-configuration/agents-md and /docs/build-skills
/// - Antigravity: https://antigravity.google/docs/rules and /skills
///
/// Left out: what MCP servers and plugins add, what an agent has noted for itself, and what it brings
/// along, like its system prompt. So is the room each agent keeps for its list of skills, which depends
/// on the model: with very many skills an agent shortens the list, and reads less than is counted here.
nonisolated struct LoadCounter {
    let home: HomeFolder
    let scan: ScanResult
    /// Every folder the agents have been used in, and the folders above.
    private let folders: [URL]
    /// What to call each of these folders, so that no two share a name.
    private let names: [String: String]
    /// The text of each rule file, by its path.
    private let texts: [String: String]

    init(home: HomeFolder, scan: ScanResult) {
        self.home = home
        self.scan = scan
        var seen = Set<String>()
        folders = scan.projects.flatMap { home.folders(downTo: $0) }.filter { seen.insert($0.path).inserted }
        // The name of the folder, with the folders above it where that isn't enough.
        var names: [String: String] = [:], open = folders
        for count in 1...3 {
            let groups = Dictionary(grouping: open) { $0.pathComponents.suffix(count).joined(separator: "/") }
            for (name, group) in groups where group.count == 1 { names[group[0].path] = name }
            open = groups.values.filter { $0.count > 1 }.flatMap(\.self)
        }
        for folder in open { names[folder.path] = home.shortPath(folder) }
        self.names = names
        texts = Dictionary(scan.ruleFiles.map { ($0.url.path, $0.content) }, uniquingKeysWith: { first, _ in first })
    }

    /// Everything the agents read, piece by piece.
    func pieces() -> [LoadPiece] {
        let codex = home.toml(at: home[".codex/config.toml"])
        return claudeRules() + codexRules(codex) + geminiRules() + AITool.allCases.flatMap { skills(for: $0, codex: codex) }
    }

    /// What these changes would do to what the agents read. Nil when they no longer fit the files, or
    /// are about something that isn't counted here.
    func effect(of actions: [FileAction], on before: [LoadPiece]) -> ContextEffect? {
        effects(of: [actions], on: before).joint
    }

    /// The same for several changes made one after the other: what each does once the ones before it
    /// are made, and what all of them do together. One can change what another does, so adding up what
    /// each would do alone can come out wrong. One that no longer fits is left out, as it is when they
    /// are made.
    func effects(of changes: [[FileAction]], on before: [LoadPiece]) -> (each: [ContextEffect?], joint: ContextEffect?) {
        var planned = home, pieces = before, made: [FileAction] = [], each: [ContextEffect?] = []
        for actions in changes {
            guard let next = planned.after(actions) else {
                each.append(nil)
                continue
            }
            let after = LoadCounter(home: next, scan: MacScanner(home: next).rulesAndSkills(like: scan)).pieces()
            each.append(ContextEffect(of: actions, from: pieces, to: after, in: [planned, next]))
            (planned, pieces) = (next, after)
            made += actions
        }
        return (each, made.isEmpty ? nil : ContextEffect(of: made, from: before, to: pieces, in: [home, planned]))
    }

    // MARK: Rules

    /// Claude Code reads its files whole, with what they pull in, but without comments.
    private func claudeRules() -> [LoadPiece] {
        typealias Place = (place: URL, file: URL, text: String, folder: URL?, scope: ContextLoad.Scope)
        let places = (scan.rulePlaces[.claude] ?? []).compactMap { place -> Place? in
            let file = home.real(place), folder = folder(of: place)
            guard var text = texts[file.path] else { return nil }
            var scope = scope(of: folder)
            if place.path.contains("/.claude/rules/") {
                // The settings at the top of a rule stay behind. With paths, it waits for a file that matches.
                if isSet("paths", in: FrontMatter(of: text)) { scope = .whenUsed }
                text = Self.body(of: text)
            }
            return (place, file, text, folder, scope)
        }
        var pieces: [LoadPiece] = []
        /// What is counted already at each time it reads: it takes in a file once.
        var seen: [ContextLoad.Scope: Set<String>] = [:]
        for place in places { seen[place.scope, default: []].insert(place.file.path) }

        func add(_ text: String, at place: URL, file: URL, folder: URL?, scope: ContextLoad.Scope, depth: Int) {
            pieces.append(rules(Self.withoutComments(text), at: place, file: file, for: .claude, in: folder, scope: scope))
            // A file can pull in others, and those can too, four files deep.
            guard depth < 4 else { return }
            for other in RuleImports.files(in: text, at: place, home: home) {
                let real = home.real(other)
                guard seen[.always]?.contains(real.path) != true, seen[scope, default: []].insert(real.path).inserted, let text = home.text(of: other) else { continue }
                add(text, at: other, file: real, folder: folder, scope: scope, depth: depth + 1)
            }
        }
        for place in places { add(place.text, at: place.place, file: place.file, folder: place.folder, scope: place.scope, depth: 0) }
        return pieces
    }

    /// Codex reads its own file whole. For a project it joins the files from the top of the repository
    /// down, and stops after so many bytes, in the middle of a file if need be.
    private func codexRules(_ settings: TOMLText?) -> [LoadPiece] {
        var pieces: [LoadPiece] = [], counted = Set<String>()
        for place in scan.rulePlaces[.codex] ?? [] where folder(of: place) == nil {
            let file = home.real(place)
            guard let text = texts[file.path], counted.insert(file.path).inserted else { continue }
            pieces.append(rules(text, at: place, file: file, for: .codex, in: nil))
        }
        let limit = max(settings?.entry("project_doc_max_bytes")?.number ?? 32 * 1024, 0)
        for files in scan.codexReads {
            var left = limit
            for place in files {
                let file = home.real(place)
                guard let text = texts[file.path] else { continue }
                let size = text.utf8.count, taken = min(size, left)
                left -= taken
                guard taken > 0, counted.insert(file.path).inserted else { continue }
                pieces.append(rules(String(decoding: text.utf8.prefix(taken), as: UTF8.self), at: place, file: file, for: .codex, in: folder(of: place), isCut: taken < size))
            }
        }
        return pieces
    }

    /// Antigravity reads AGENTS.md and GEMINI.md whole. A file in a rules folder says itself when it applies.
    private func geminiRules() -> [LoadPiece] {
        var pieces: [LoadPiece] = []
        for place in scan.rulePlaces[.gemini] ?? [] {
            let file = home.real(place), folder = folder(of: place)
            guard let whole = texts[file.path] else { continue }
            // It stops after so many bytes of any one file.
            let limit = 24_000, isCut = whole.utf8.count > limit, text = isCut ? String(decoding: whole.utf8.prefix(limit), as: UTF8.self) : whole
            func add(_ text: String, scope: ContextLoad.Scope? = nil, isCut: Bool = false) {
                pieces.append(rules(text, at: place, file: file, for: .gemini, in: folder, scope: scope, isCut: isCut))
            }
            guard place.path.contains("/.gemini/config/rules/") || place.path.contains("/.agents/rules/") else {
                add(text, isCut: isCut)
                continue
            }
            // Only the files right in the folder count.
            guard place.deletingLastPathComponent().lastPathComponent == "rules" else { continue }
            let block = FrontMatter(of: whole)
            let trigger = (block.values["trigger"] ?? "").replacing(/\s#.*/, with: "").trimmingCharacters(in: CharacterSet(charactersIn: " \t\"'"))
            switch trigger {
            case "always_on":
                add(text, isCut: isCut)
            case "model_decision" where isSet("description", in: block):
                // Where it is and what it is for, until a task matches.
                add("- \(home.shortPath(place)): \(block.values["description"] ?? "")")
                add(text, scope: .whenUsed, isCut: isCut)
            case "glob" where isSet("globs", in: block) || isSet("glob", in: block), "manual":
                add(text, scope: .whenUsed, isCut: isCut)
            // Without a word on when it applies, it is never read.
            default: break
            }
        }
        return pieces
    }

    private func rules(_ text: String, at place: URL, file: URL, for tool: AITool, in folder: URL?, scope: ContextLoad.Scope? = nil, isCut: Bool = false) -> LoadPiece {
        LoadPiece(
            tool: tool, kind: .rules, scope: scope ?? self.scope(of: folder), place: place, file: file, name: name(of: place, in: folder),
            tokens: TokenEstimate.tokens(in: text, for: tool), isCut: isCut
        )
    }

    // MARK: Skills

    /// Every agent keeps a list of its skills in each request, and reads a skill itself once it uses it.
    private func skills(for tool: AITool, codex settings: TOMLText?) -> [LoadPiece] {
        guard scan.installs[tool] != nil else { return [] }
        let own = [".claude/skills", ".codex/skills", ".gemini/config/skills", ".agents/skills"].map { home[$0].path }
        func isOwn(_ place: URL) -> Bool { own.contains(place.deletingLastPathComponent().path) }
        // One place for each skill: the user's own before a project's.
        let found = scan.skills.compactMap { skill -> (skill: Skill, place: URL)? in
            let places = skill.places.filter { $0.value.contains(tool) }.keys.sorted { $0.path < $1.path }
            return (places.first(where: isOwn) ?? places.first).map { (skill, $0) }
        }
        let listing = tool == .claude ? ClaudeSettings(home: home, folders: folders).skillListing : [:]
        let describes = tool != .codex || codexDescribesSkills(settings)

        var pieces: [LoadPiece] = []
        for (skill, place) in found {
            let folderName = place.lastPathComponent
            func isHidden(by folder: String) -> Bool {
                found.contains { $0.skill.url != skill.url && $0.place.lastPathComponent == folderName && $0.place.deletingLastPathComponent().path == home[folder].path }
            }
            var isListed = true, isDescribed = describes
            switch tool {
            case .claude:
                // One of the user's own hides a project's skill of the same name.
                if !isOwn(place), isHidden(by: ".claude/skills") { continue }
                let setting = listing[folderName]
                if setting == "off" { continue }
                if setting == "name-only" { isDescribed = false }
                if setting == "user-invocable-only" || skill.frontMatter.values["disable-model-invocation"] == "true" { isListed = false }
            case .codex: break
            case .gemini:
                // Of its two folders for the user's own skills, this one comes second.
                if place.deletingLastPathComponent().path == home[".agents/skills"].path, isHidden(by: ".gemini/config/skills") { continue }
            }

            let values = skill.frontMatter.values, name = values["name"].flatMap { $0.isEmpty ? nil : $0 } ?? folderName
            let description = [values["description"], tool == .claude ? values["when_to_use"] : nil].compactMap(\.self).filter { !$0.isEmpty }.joined(separator: " ")
            // Each agent has its own way to write the list, and cuts a long description short.
            let line = switch tool {
            case .claude: "- \(name)" + (isDescribed && !description.isEmpty ? ": \(description.prefix(1_536))" : "")
            case .codex: "- \(name): " + (isDescribed && !description.isEmpty ? "\(description.prefix(1_024)) " : "") + "(file: \(place.path)/SKILL.md)"
            case .gemini: "- \(name): \(description) (\(place.path))"
            }
            let file = skill.url.appending(path: "SKILL.md"), folder = folder(of: place)
            if isListed {
                pieces.append(LoadPiece(tool: tool, kind: .listing, scope: scope(of: folder), place: place, file: file, name: name, tokens: TokenEstimate.tokens(in: line, for: tool)))
            }
            guard let text = home.text(of: place.appending(path: "SKILL.md")) else { continue }
            // Claude Code leaves the settings at the top behind. The others open the file as it is.
            let tokens = TokenEstimate.tokens(in: tool == .claude ? Self.body(of: text) : text, for: tool)
            pieces.append(LoadPiece(tool: tool, kind: .skill, scope: .whenUsed, place: place, file: file, name: name, tokens: tokens))
        }
        return pieces
    }

    /// Codex left the descriptions out of its list with 0.176.0. A setting says otherwise.
    private func codexDescribesSkills(_ settings: TOMLText?) -> Bool {
        if let value = settings?.entry("omit_skill_descriptions", in: ["features"])?.value { return value == "false" }
        let versions = (scan.installs[.codex] ?? []).compactMap(\.version)
        return !versions.isEmpty && versions.allSatisfy { $0.compare("0.176.0", options: .numeric) == .orderedAscending }
    }

    // MARK: Places

    /// The folder a rule file or a skill is for. Nil for what an agent reads wherever it works.
    private func folder(of place: URL) -> URL? {
        if [".claude", ".codex", ".gemini", ".agents"].contains(where: { place.path.hasPrefix(home[$0].path + "/") }) { return nil }
        let parts = place.deletingLastPathComponent().pathComponents
        guard let index = parts.lastIndex(where: { [".claude", ".agents"].contains($0) }) else { return place.deletingLastPathComponent() }
        return URL(filePath: "/" + parts[1..<index].joined(separator: "/"))
    }

    private func scope(of folder: URL?) -> ContextLoad.Scope {
        folder.map { .project(names[$0.path] ?? home.shortPath($0)) } ?? .always
    }

    /// "AGENTS.md in shop", or the whole path for a file that isn't in a project.
    private func name(of file: URL, in folder: URL?) -> String {
        guard let folder, file.path.hasPrefix(folder.path + "/") else { return home.shortPath(file) }
        return "\(file.path.dropFirst(folder.path.count + 1)) in \(folder.lastPathComponent)"
    }

    // MARK: Texts

    /// True when the settings at the top of a file give this, as a value or as a list.
    private func isSet(_ key: String, in block: FrontMatter) -> Bool {
        guard let value = block.values[key] else { return false }
        let lines = TextLines(block.text).lines
        let next = lines.firstIndex { $0.hasPrefix(key + ":") }.flatMap { lines.dropFirst($0 + 1).first } ?? ""
        return !value.isEmpty || next.trimmingCharacters(in: .whitespaces).hasPrefix("-")
    }

    /// The text without the settings at its top.
    static func body(of text: String) -> String {
        let block = FrontMatter(of: text)
        guard !block.text.isEmpty else { return text }
        return TextLines(text).lines.dropFirst(TextLines(block.text).lines.count).joined(separator: "\n")
    }

    /// Claude Code leaves out comments that stand on lines of their own, except in a code block.
    static func withoutComments(_ text: String) -> String {
        guard text.contains("<!--") else { return text }
        let lines = TextLines(text).lines
        var kept: [String] = [], fence: String?, index = 0
        while index < lines.count {
            let line = lines[index], start = line.trimmingCharacters(in: .whitespaces)
            if let open = fence {
                if start.hasPrefix(open) { fence = nil }
            } else if start.hasPrefix("```") || start.hasPrefix("~~~") {
                fence = String(start.prefix(3))
            } else if start.hasPrefix("<!--"), let end = lines[index...].firstIndex(where: { $0.contains("-->") }) {
                index = end + 1
                continue
            }
            kept.append(line)
            index += 1
        }
        return kept.joined(separator: "\n")
    }
}
