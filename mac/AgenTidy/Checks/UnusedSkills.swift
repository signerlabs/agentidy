import Foundation

nonisolated extension SetupChecker {
    /// Skills that weren't used for a long time. Only Claude Code notes when it uses one.
    func unusedSkills(now: Date = .now) -> [Finding] {
        let day: TimeInterval = 86_400, long = now.addingTimeInterval(-90 * day)
        let own = scan.skills.compactMap { skill in
            skill.places.keys.first { $0.deletingLastPathComponent().path == home[".claude/skills"].path }.map { (skill: skill, place: $0) }
        }
        // Without enough notes, "never used" may only mean "never noted".
        guard own.count >= 10, scan.skillUse.count >= 5, scan.skillUse.values.contains(where: { $0 > now.addingTimeInterval(-14 * day) }) else { return [] }

        let quiet = ClaudeSettings(home: home, folders: folders).quietSkills
        // The notes don't tell a personal skill from a project's with the same name.
        let inProjects = Set(scan.skills.filter { $0.agents.contains(.claude) }.flatMap { $0.places.keys.filter { !isPersonal($0) }.map(\.lastPathComponent) })
        let unused = own.compactMap { skill, place -> (skill: Skill, name: String, use: Date?, changes: [FileChange])? in
            let name = place.lastPathComponent
            // These take no room, as Claude Code doesn't list their descriptions.
            guard !quiet.contains(name), !inProjects.contains(name), skill.frontMatter.values["disable-model-invocation"] != "true" else { return nil }
            let use = [name, shownName(of: skill)].compactMap { scan.skillUse[$0] }.max()
            guard use ?? newestDate(of: skill, at: place) ?? now < long else { return nil }
            // Another agent may use it, and doesn't note that.
            return taking(skill, from: [.claude], onlyLostBy: [.claude]).map { (skill, name, use, $0) }
        }
        guard !unused.isEmpty else { return [] }

        let format = Date.FormatStyle(date: .long, time: .omitted, locale: Locale(identifier: "en_US"))
        return [Finding(
            id: "unused-skills", group: .tidy, kind: .skill, tools: [.claude],
            title: unused.count == 1 ? "You may not need the skill \(unused[0].name)" : "You may not need \(unused.count) skills",
            evidence: unused.map { Evidence(tool: .claude, path: $0.skill.path, quote: $0.use.map { "Last used \($0.formatted(format))" } ?? "No use noted") },
            why: "Just a hint, nothing is wrong. Claude Code has little room for skill descriptions, and drops those of the skills you use least first.",
            sourceTitle: "Claude Code docs", sourceURL: URL(string: "https://code.claude.com/docs/en/skills#skill-descriptions-are-cut-short"),
            isClearCut: false, isHint: true, allowsSeveral: true,
            options: unused.map { FixOption(id: $0.name, title: "Set \($0.name) aside", changes: $0.changes) }
        )]
    }

    /// When something about it last changed: the folder, its link or its text.
    private func newestDate(of skill: Skill, at place: URL) -> Date? {
        [place, skill.url, skill.url.appending(path: "SKILL.md")]
            .compactMap { try? FileManager.default.attributesOfItem(atPath: $0.path) }
            .flatMap { [$0[.creationDate], $0[.modificationDate]].compactMap { $0 as? Date } }
            .max()
    }
}
