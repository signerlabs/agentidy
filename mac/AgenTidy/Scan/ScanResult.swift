import Foundation

/// What a scan of this Mac found.
nonisolated struct ScanResult: Sendable {
    var installs: [AITool: [ToolInstall]] = [:]
    var ruleFiles: [RuleFile] = []
    /// Where each agent comes across its rule files, in the order it looks. A file that two places lead to is listed once.
    var rulePlaces: [AITool: [URL]] = [:]
    var skills: [Skill] = []
    var servers: [MCPServer] = []
    /// Plugins that are turned on, per agent.
    var plugins: [AITool: Set<String>] = [:]
    /// Where the files of those plugins are, for the ones that could be found.
    var pluginFolders: [AITool: [String: URL]] = [:]
    /// When Claude Code last used each skill, by name. The other agents don't note it. Empty when it is unknown.
    var skillUse: [String: Date] = [:]
    /// The folders the agents have been used in.
    var projects: [URL] = []
    /// The rules Codex joins together for each project, topmost first.
    var codexReads: [[URL]] = []
    /// What is wrong with all this, as far as that can be told without a language model.
    var findings: [Finding] = []
    /// Every place the scan looked in and found, in order.
    var visited: [String] = []
}
