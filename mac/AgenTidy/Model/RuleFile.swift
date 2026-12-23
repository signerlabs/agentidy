import Foundation

/// One rule file on this Mac and the agents that read it.
nonisolated struct RuleFile: Identifiable, Equatable, Sendable {
    /// Starts with "~" when the file is in the home folder.
    let path: String
    let url: URL
    /// Several when a link makes one file serve more than one agent.
    var agents: Set<AITool>
    let content: String

    var id: String { path }

    /// Read again. Nil when it is gone.
    var current: RuleFile? { TextFile(url).map { RuleFile(path: path, url: url, agents: agents, content: $0.text) } }

    /// What may leave this Mac: the text without keys and passwords.
    var safeContent: String { SecretRemover.clean(content) }
}
