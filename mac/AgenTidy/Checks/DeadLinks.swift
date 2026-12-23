import Foundation

nonisolated extension SetupChecker {
    /// Links to rules and skills that were moved or deleted.
    func deadLinks() -> [Finding] {
        rulesThatLeadNowhere() + skillsThatLeadNowhere()
    }

    private func rulesThatLeadNowhere() -> [Finding] {
        var places: [(URL, AITool)] = [(home[".claude/CLAUDE.md"], .claude), (home[".codex/AGENTS.md"], .codex), (home[".gemini/GEMINI.md"], .gemini)]
        for folder in folders {
            places += [("CLAUDE.md", .claude), ("AGENTS.md", .codex), ("GEMINI.md", .gemini)].map { (folder.appending(path: $0), $1) }
        }
        return places.compactMap { link, agent in
            guard scan.installs[agent] != nil, let target = deadTarget(of: link) else { return nil }
            return finding(
                [(link, target)], kind: .rules, agents: [agent],
                title: "\(link.lastPathComponent) in \(link.deletingLastPathComponent().lastPathComponent) leads nowhere",
                why: "It’s a link to a file that was moved or deleted, so \(agent.name) gets no rules from it.",
                // The rules it stood for are missing, which is worth knowing.
                isClearCut: false
            )
        }
    }

    private func skillsThatLeadNowhere() -> [Finding] {
        var places: [(URL, Set<AITool>)] = [
            (home[".claude/skills"], [.claude]), (home[".codex/skills"], [.codex]), (home[".gemini/config/skills"], [.gemini]), (home[".agents/skills"], [.codex, .gemini])
        ]
        for folder in folders {
            places.append((folder.appending(path: ".claude/skills"), [.claude]))
            places.append((folder.appending(path: ".agents/skills"), [.codex, .gemini]))
        }
        // Left behind by Gemini CLI. Nothing is missing without them.
        let old = home[".gemini/skills"]
        places.append((old, [.gemini]))
        return places.compactMap { folder, readers in
            let agents = readers.filter { scan.installs[$0] != nil }
            let links = home.children(of: folder).compactMap { link in deadTarget(of: link).map { (link, $0) } }
            guard !agents.isEmpty, let first = links.first else { return nil }
            return finding(
                links, group: folder == old ? .tidy : .broken, kind: .skill, agents: agents,
                title: links.count == 1 ? "The skill \(first.0.lastPathComponent) leads nowhere" : "\(links.count) skills lead nowhere",
                why: links.count == 1 ? "It’s a link to a folder that was moved or deleted." : "They’re links to folders that were moved or deleted.",
                isClearCut: true
            )
        }
    }

    private func deadTarget(of link: URL) -> String? {
        // A disk that isn't plugged in right now.
        home.deadTarget(of: link).flatMap { $0.hasPrefix("/Volumes/") ? nil : $0 }
    }

    private func finding(_ links: [(url: URL, target: String)], group: FindingGroup = .broken, kind: AssetKind, agents: Set<AITool>, title: String, why: String, isClearCut: Bool) -> Finding {
        func shown(_ target: String) -> String { "→ " + (target.hasPrefix("/") ? home.shortPath(URL(filePath: target)) : target) }
        return Finding(
            id: "link:" + links.map { home.shortPath($0.url) }.joined(separator: ":"), group: group, kind: kind, tools: sorted(agents), title: title,
            evidence: links.map { Evidence(tool: only(agents), path: home.shortPath($0.url), quote: shown($0.target)) },
            why: why, isClearCut: isClearCut,
            options: [FixOption(id: "fix", title: links.count == 1 ? "Remove the link" : "Remove the \(links.count) links", changes: links.map {
                FileChange(path: home.shortPath($0.url), lines: [DiffLine(id: 0, kind: .removed, text: shown($0.target))], action: .removeLink($0.url, to: $0.target))
            })]
        )
    }
}
