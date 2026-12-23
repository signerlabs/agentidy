import Foundation

/// Finds what is wrong with a setup without a language model. Every finding comes with a fix, and
/// anything uncertain is left out: a false alarm costs more trust than a missed problem.
nonisolated struct SetupChecker {
    let home: HomeFolder
    let programs: ProgramFinder
    let scan: ScanResult

    func findings() -> [Finding] {
        let broken = missingPrograms() + missingKeys() + codexLimit() + unreadRules() + skippedGeminiRules() + missingImports() + unseenSkills() + deadLinks()
        return broken + repeatedSkills() + keysInProjects() + keysInRules() + repeatedRules() + pluginRepeats() + unusedSkills()
    }

    // MARK: Shared

    /// Every folder the agents have been used in, and the folders above.
    var folders: [URL] {
        var seen = Set<String>()
        return scan.projects.flatMap { home.folders(downTo: $0) }.filter { seen.insert($0.path).inserted }
    }

    func lines(of url: URL) -> [String] { TextFile(url).map { TextLines($0.text).lines } ?? [] }

    /// The one agent that reads this, for the icon next to a quote.
    func only(_ agents: Set<AITool>) -> AITool? { agents.count == 1 ? agents.first : nil }

    func sorted(_ agents: Set<AITool>) -> [AITool] { AITool.allCases.filter(agents.contains) }
}
