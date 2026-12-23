import Foundation

/// One skill folder on this Mac and the agents that load it.
nonisolated struct Skill: Equatable, Sendable {
    let name: String
    /// Starts with "~" when the folder is in the home folder.
    let path: String
    /// The real folder, where several places link to it.
    let url: URL
    var agents: Set<AITool>
    /// Every place that leads to it, and the agents that look there. The first one is `path`.
    var places: [URL: Set<AITool>] = [:]
    /// The project folder it is for. Nil for one that works everywhere.
    var project: URL?
    /// What the agents see of it before they open it.
    var frontMatter = FrontMatter(of: "")
}
