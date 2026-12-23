import Foundation

/// One skill folder on this Mac and the agents that load it.
nonisolated struct Skill: Equatable, Sendable {
    let name: String
    /// Starts with "~" when the folder is in the home folder.
    let path: String
    /// The real folder, where several places link to it.
    let url: URL
    var agents: Set<AITool>
}
