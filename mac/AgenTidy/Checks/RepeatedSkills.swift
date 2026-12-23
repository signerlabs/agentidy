import Foundation

nonisolated extension SetupChecker {
    /// Two skills with one name, where an agent finds both.
    func repeatedSkills() -> [Finding] {
        let quiet = ClaudeSettings(home: home, folders: folders).quietSkills
        return scan.skills.enumerated().flatMap { index, first in
            scan.skills.dropFirst(index + 1).compactMap { second -> Finding? in
                guard first.name == second.name || shownName(of: first) == shownName(of: second) else { return nil }
                let clashes = sorted(first.agents.intersection(second.agents)).compactMap { clash(first, second, for: $0, quiet: quiet) }
                return clashes.isEmpty ? nil : finding(first, second, clashes)
            }
        }
    }

    /// The name in the skill itself. Agents use the name of its folder when there is none.
    func shownName(of skill: Skill) -> String { skill.frontMatter.values["name"].flatMap { $0.isEmpty ? nil : $0 } ?? skill.name }

    /// What takes a skill away from these agents. Nil when an agent would lose it that isn't one of `others`.
    func taking(_ skill: Skill, from agents: Set<AITool>, onlyLostBy others: Set<AITool>) -> [FileChange]? {
        let spots = Set(skill.places.filter { !$0.value.isDisjoint(with: agents) }.keys.map(SkillShelf.spot))
        let places = skill.places.filter { spots.contains(SkillShelf.spot(of: $0.key)) }
        // When the folder itself goes, every link to it has to go too.
        let isMoved = !places.keys.allSatisfy(SkillShelf.isLink)
        let losing = isMoved ? skill.agents : places.values.reduce(into: Set()) { $0.formUnion($1) }
        return losing.isSubset(of: others) ? SkillShelf.changes(settingAside: skill, for: isMoved ? nil : agents, home: home) : nil
    }

    /// True for the folders that every project gets its skills from.
    func isPersonal(_ place: URL) -> Bool {
        [".claude/skills", ".codex/skills", ".gemini/config/skills", ".agents/skills"].contains { home[$0].path == place.deletingLastPathComponent().path }
    }

    /// True when two folders hold the same files, byte for byte.
    func isSame(_ first: URL, _ second: URL) -> Bool {
        func files(in folder: URL) -> [String]? {
            (try? FileManager.default.subpathsOfDirectory(atPath: folder.path))?.filter { !$0.hasSuffix(".DS_Store") }.sorted()
        }
        guard let names = files(in: first), names == files(in: second) else { return false }
        return names.allSatisfy { name in
            let first = first.appending(path: name), second = second.appending(path: name)
            return home.isFolder(first) ? home.isFolder(second) : FileManager.default.contentsEqual(atPath: first.path, andPath: second.path)
        }
    }

    // MARK: Pieces

    /// Two places in which one agent finds skills with the same name.
    private struct Clash {
        let agent: AITool
        let places: [URL]
        /// The one the agent uses. Nil when it takes either.
        let winner: URL?
    }

    private func clash(_ first: Skill, _ second: Skill, for agent: AITool, quiet: Set<String>) -> Clash? {
        func places(of skill: Skill) -> [URL] { skill.places.filter { $0.value.contains(agent) }.keys.sorted { $0.path < $1.path } }
        for one in places(of: first) {
            for other in places(of: second) {
                let personal = [one, other].filter(isPersonal), isSameFolder = one.lastPathComponent == other.lastPathComponent
                switch agent {
                case .claude:
                    // The folder counts, and two skills of a project keep out of each other's way.
                    if isSameFolder, personal.count == 1, !quiet.contains(one.lastPathComponent) { return Clash(agent: agent, places: [one, other], winner: personal[0]) }
                case .codex:
                    guard shownName(of: first) == shownName(of: second) else { continue }
                    let folders = [one, other].map { $0.deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent().path + "/" }
                    if !personal.isEmpty || folders[0].hasPrefix(folders[1]) || folders[1].hasPrefix(folders[0]) { return Clash(agent: agent, places: [one, other], winner: nil) }
                case .gemini:
                    // Which of the two names counts isn't documented, nor which of two folders in a project.
                    guard isSameFolder, shownName(of: first) == shownName(of: second), !personal.isEmpty, !isListed(one), !isListed(other) else { continue }
                    let own = home[".gemini/config/skills"].path
                    let winner = personal.count == 1 ? (one == personal[0] ? other : one) : one.path.hasPrefix(own) ? one : other
                    return Clash(agent: agent, places: [one, other], winner: winner)
                }
            }
        }
        return nil
    }

    /// Antigravity can be told to leave skills out in a list next to the folder.
    private func isListed(_ place: URL) -> Bool {
        let list = place.deletingLastPathComponent().deletingLastPathComponent().appending(path: "skills.json")
        return home.text(of: list)?.contains("\"\(place.lastPathComponent)\"") == true
    }

    private func finding(_ first: Skill, _ second: Skill, _ clashes: [Clash]) -> Finding? {
        let agents = Set(clashes.map(\.agent)), copies = [first, second], places = clashes[0].places, name = shownName(of: first)
        let folders = places.map { home.shortPath($0.deletingLastPathComponent()) }
        func shown(_ place: URL) -> String { folders[0] == folders[1] ? home.shortPath(place) : home.shortPath(place.deletingLastPathComponent()) }
        /// Takes the other one away.
        func keeping(_ index: Int) -> [FileChange]? { taking(copies[1 - index], from: agents, onlyLostBy: copies[index].agents) }

        let isRepeat = isSame(first.url, second.url)
        // A team may keep a copy in the project for those who don't have it.
        if isRepeat, !clashes.allSatisfy({ $0.places.allSatisfy(isPersonal) }) { return nil }
        let options: [FixOption]
        if isRepeat {
            let used = clashes.lazy.compactMap { clash in clash.winner.flatMap(clash.places.firstIndex) }.first
            let best = used ?? (places[0].path.hasPrefix(home[".codex/skills"].path) ? 1 : 0)
            guard let index = [best, 1 - best].first(where: { keeping($0) != nil }), let changes = keeping(index) else { return nil }
            options = [FixOption(id: "fix", title: "Keep the one in \(shown(places[index]))", changes: changes)]
        } else {
            options = [0, 1].compactMap { index in
                keeping(index).map { FixOption(id: "keep:" + home.shortPath(places[index]), title: "Keep the one in \(shown(places[index]))", changes: $0) }
            }
        }
        guard !options.isEmpty else { return nil }

        var why = isRepeat ? ["Both copies are the same, so one is enough."] : clashes.map { clash in
            clash.winner.map { "\(clash.agent.name) uses the one in \(home.shortPath($0.deletingLastPathComponent())) and hides the other." } ?? "\(clash.agent.name) lists both and may pick either."
        }
        if let personal = places.first(where: isPersonal), !places.allSatisfy(isPersonal) { why.append("The one in \(shown(personal)) also works in your other projects.") }
        return Finding(
            id: "same-skill:" + places.map(home.shortPath).sorted().joined(separator: ":"), group: isRepeat ? .tidy : .conflict, kind: .skill, tools: sorted(agents),
            title: isRepeat ? "The skill \(name) is there twice" : "Two different skills are called \(name)",
            evidence: zip(places, copies).map { Evidence(tool: only($1.agents), path: home.shortPath($0), quote: summary(of: $1)) },
            why: why.joined(separator: " "),
            sourceTitle: "\(clashes[0].agent.name) docs", sourceURL: Self.skillDocs[clashes[0].agent],
            isClearCut: isRepeat, options: options
        )
    }

    /// What it says it is for.
    func summary(of skill: Skill) -> String {
        let text = skill.frontMatter.values["description"] ?? ""
        return text.isEmpty ? "No description" : SecretRemover.mask(text.count > 160 ? text.prefix(160) + "…" : text)
    }

    static let skillDocs: [AITool: URL] = [
        .claude: URL(string: "https://code.claude.com/docs/en/skills#resolve-skills-that-share-a-name")!,
        .codex: URL(string: "https://learn.chatgpt.com/docs/build-skills")!,
        .gemini: URL(string: "https://antigravity.google/docs/customization-discovery#which-customization-wins")!
    ]
}
