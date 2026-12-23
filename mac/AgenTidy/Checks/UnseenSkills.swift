import Foundation

nonisolated extension SetupChecker {
    /// Gemini CLI kept its skills in a folder that Antigravity doesn't look in.
    func unseenSkills() -> [Finding] {
        guard scan.installs[.gemini] != nil, programs.find("gemini") == nil else { return [] }
        let folder = home[".gemini/config/skills"], places = [folder, home[".agents/skills"]]
        let skills = home.children(of: home[".gemini/skills"]).filter { skill in
            home.exists(skill.appending(path: "SKILL.md")) && !places.contains { home.exists($0.appending(path: skill.lastPathComponent)) }
        }
        guard !skills.isEmpty else { return [] }
        return [Finding(
            id: "unseen-skills", group: .broken, kind: .skill, tools: [.gemini],
            title: skills.count == 1 ? "Gemini can’t find a skill" : "Gemini can’t find \(skills.count) skills",
            evidence: [Evidence(tool: .gemini, path: "~/.gemini/skills", quote: skills.map(\.lastPathComponent).joined(separator: ", "))],
            why: "They’re in the old Gemini CLI folder. Antigravity looks somewhere else.",
            sourceTitle: "Antigravity docs", sourceURL: URL(string: "https://antigravity.google/docs/skills"),
            options: [FixOption(id: "fix", title: "Link them where Gemini looks", changes: skills.map { skill in
                let link = folder.appending(path: skill.lastPathComponent), target = skill.resolvingSymlinksInPath()
                return FileChange(path: home.shortPath(link), lines: [DiffLine(id: 0, kind: .added, text: "→ " + home.shortPath(target))], action: .addLink(link, to: target.path))
            })]
        )]
    }
}
