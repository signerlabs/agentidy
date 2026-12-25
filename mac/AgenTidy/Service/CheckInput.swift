import Foundation

/// What goes to an AI for a check. The same as in AgenTidy's server.
nonisolated struct CheckInput: Sendable {
    /// A rule file, or the front matter of a skill.
    struct Document: Sendable {
        let path: String
        let agents: Set<AITool>
        let content: String
    }

    /// The same limits as the server's.
    static let mostFiles = 60
    static let mostSkills = 200
    static let mostServers = 100
    static let mostBytes = 300_000

    let files: [RuleFile]
    let skills: [Skill]
    let servers: [MCPServer]
    /// Without keys. Nil until `cleaned()`, as that takes a moment for long files.
    private var cleanFiles: [Document]?
    private var cleanSkills: [Document]?

    init(files: [RuleFile], skills: [Skill], servers: [MCPServer]) {
        self.files = files
        self.skills = skills.filter { !$0.frontMatter.text.isEmpty }
        self.servers = servers.filter { $0.isOn && !$0.runs.isEmpty }
    }

    var documents: [Document] { cleanFiles ?? files.map { Document(path: $0.path, agents: $0.agents, content: $0.safeContent) } }
    /// Lines keep their numbers, as the front matter starts at the top of the file.
    var skillDocuments: [Document] { cleanSkills ?? skills.map { Document(path: Self.path(of: $0), agents: $0.agents, content: SecretRemover.clean($0.frontMatter.text)) } }

    /// The same, with everything read that will be sent.
    @concurrent
    func cleaned() async -> CheckInput {
        var input = CheckInput(files: files.compactMap(\.current), skills: skills, servers: servers)
        input.cleanFiles = input.documents
        input.cleanSkills = input.skillDocuments
        return input
    }

    static func path(of skill: Skill) -> String { skill.path + "/SKILL.md" }
    static func runs(_ server: MCPServer) -> String { String(server.runs.replacing(/[\r\n]+/, with: " ").prefix(500)) }
    static func line(_ server: MCPServer) -> String { "\(server.name): \(runs(server))" }

    /// Before keys are taken out, which hardly changes it.
    var bytes: Int {
        files.reduce(0) { $0 + $1.content.utf8.count } + skills.reduce(0) { $0 + $1.frontMatter.text.utf8.count } + servers.reduce(0) { $0 + Self.line($1).utf8.count }
    }

    /// One server alone leaves nothing to compare.
    var isEmpty: Bool { files.isEmpty && skills.isEmpty && servers.count < 2 }
    var isTooMuch: Bool { files.count > Self.mostFiles || skills.count > Self.mostSkills || servers.count > Self.mostServers || bytes > Self.mostBytes }
}
