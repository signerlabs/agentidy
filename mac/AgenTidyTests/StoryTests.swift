import Foundation
import Testing

/// Four people and what AgenTidy does for them, from beginning to end. In each story nothing may be
/// overwritten that the person didn't agree to, and undoing has to bring back every byte.
struct StoryTests {
    private let mac = TemporaryHome()
    private let other = TemporaryHome()

    init() throws {
        for home in [mac, other] { for name in ["claude", "codex", "agy", "npx"] { try program(name, in: home) } }
        // The new Mac still lacks one.
        try FileManager.default.removeItem(at: other[".local/bin/npx"])
    }

    // MARK: Someone who never wrote a rule

    @Test func newcomerGetsRulesInEveryAgent() throws {
        let before = try mac.contents()
        #expect(scan(mac).ruleFiles.isEmpty && scan(mac).findings.isEmpty)

        // "I speak Chinese. For readers abroad, write in English. Let me confirm before anything goes out."
        var answers = FirstSetupAnswers()
        answers.language = "Chinese"
        answers.publishLanguage = "English"
        answers.boundaries = [.send]
        let rules = PersonalRules(home: home(mac))
        let change = try changer(mac).apply(rules.actions(writing: answers.rulesText + "\n", for: Set(AITool.allCases)), title: "", findingID: SavedChange.firstSetup)

        for path in [".claude/CLAUDE.md", ".codex/AGENTS.md", ".gemini/GEMINI.md"] {
            let text = try #require(mac.text(path))
            #expect(text.contains("Reply in Chinese.\n") && text.contains("in English") && text.contains("Ask me before you send or post anything."))
        }
        #expect(scan(mac).ruleFiles.count == 3 && scan(mac).findings.isEmpty)
        #expect(rules.actions(writing: "Something else.", for: Set(AITool.allCases)).isEmpty)
        _ = try changer(mac).undo(change)
        #expect(try mac.contents() == before)
    }

    // MARK: Someone with one file for two agents, and a project of its own

    @Test func veteranKeepsOneSourceForTwoAgents() throws {
        try mac.useProjects(claude: ["shop"], codex: ["shop"])
        try mac.write("# Me\n\n- Keep paragraphs under four sentences.\n- Ask me before you send anything.\n- Use pnpm.\n- Keep paragraphs under four sentences.\n", to: "rules/me.md")
        try mac.link(".claude/CLAUDE.md", to: "rules/me.md")
        try mac.link(".codex/AGENTS.md", to: "rules/me.md")
        try mac.write("Use npm here.\nPrices are in euros.\n", to: "shop/CLAUDE.md")
        try mac.link("shop/AGENTS.md", to: "shop/CLAUDE.md")
        let before = try mac.contents()

        // Shown once, for both.
        let result = scan(mac)
        #expect(result.ruleFiles.count == 2 && result.ruleFiles.contains { $0.agents == [.claude, .codex] })
        let twice = try #require(result.findings.first { $0.id.hasPrefix("repeat:") })
        #expect(result.findings.count == 1)

        let change = try changer(mac).apply(twice.options[0].changes.compactMap(\.action), title: "", findingID: twice.id)
        var after = before
        after["rules/me.md"] = Data("# Me\n\n- Keep paragraphs under four sentences.\n- Ask me before you send anything.\n- Use pnpm.\n".utf8).base64EncodedString()
        // Written to the source. Both links are still links, and the project is as it was.
        #expect(try mac.contents() == after)
        _ = try changer(mac).undo(change)
        #expect(try mac.contents() == before)
    }

    // MARK: Someone with a new Mac

    @Test func newMacGetsWhatWorksAndAListOfTheRest() throws {
        try mac.useProjects(claude: ["shop"], codex: [])
        try mac.write("Reply in Chinese.\nNotes: \(mac.url.path)/notes\n", to: ".claude/CLAUDE.md")
        try mac.write("---\nname: weekly\ndescription: Weekly report. Use on Fridays.\n---\n", to: ".claude/skills/weekly/SKILL.md")
        try mac.write("{}", to: "shop/package.json")
        let servers: [String: Any] = [
            "mcpServers": [
                "notes": ["command": "npx", "args": ["-y", "notes-server"]],
                "mail": ["command": "claude", "env": ["MAIL_TOKEN": "tok_" + "a1b2c3d4e5f6g7h8"]],
                "tasks": ["type": "http", "url": "https://tasks.example.com/mcp"]
            ],
            "projects": [mac.url.path + "/shop": ["mcpServers": ["orders": ["command": "claude", "args": [mac.url.path + "/shop/orders.js"]]]]]
        ]
        try mac.write(JSONText.write(servers), to: ".claude.json")
        try other.write("{\n  \"numStartups\": 1\n}\n", to: ".claude.json")
        let before = try other.contents()

        let sent = try BackupMaker(home: home(mac), scan: scan(mac)).backup().data, backup = try JSONDecoder().decode(Backup.self, from: sent)
        #expect(!String(decoding: sent, as: UTF8.self).contains("a1b2c3d4e5f6g7h8"))
        let plan = RestorePlan(backup, home: home(other), scan: scan(other))
        let chosen = Set(plan.entries.filter { $0.canRestore && $0.state == .new }.map(\.id))
        let change = try changer(other).apply(plan.actions(for: chosen, keys: [:], home: home(other)), title: "", findingID: SavedChange.restore)

        // What works comes first.
        #expect(other.text(".claude/CLAUDE.md") == "Reply in Chinese.\nNotes: \(other.url.path)/notes\n")
        #expect(other.children(".claude/skills") == ["weekly"])
        let settings = try #require(home(other).json(at: other[".claude.json"]))
        #expect(Set((settings["mcpServers"] as? [String: Any] ?? [:]).keys) == ["notes", "tasks"] && settings["numStartups"] as? Int == 1)

        // One program, one key, one sign-in and one folder are left.
        let todos = plan.todos(after: chosen, keys: [:]) { $0 == "npx" }
        #expect(todos.map(\.title) == ["Add the key for mail", "Install npx", "Sign in to tasks", "Copy shop to this Mac"])
        _ = try changer(other).undo(change)
        #expect(try other.contents() == before)
    }

    // MARK: Someone whose rules were written for an older model

    @Test func newModelOnlyCostsTheOldPatch() throws {
        let patch = "- Older models forgot to close code blocks, so repeat the closing fence at the end of every answer."
        try mac.write("# Me\n\n\(patch)\n- Always ask me before you send anything.\n", to: ".claude/CLAUDE.md")
        let now = Date.now.timeIntervalSince1970 * 1000, day = 86_400_000.0
        for index in 0..<11 { try mac.write("---\nname: s\(index)\ndescription: Does \(index).\n---\n", to: ".claude/skills/s\(index)/SKILL.md") }
        try mac.write("---\nname: release\ndescription: Releases the app.\n---\n", to: ".claude/skills/release/SKILL.md")
        var use = Dictionary(uniqueKeysWithValues: (0..<11).map { ("s\($0)", ["usageCount": 5, "lastUsedAt": now - day * Double($0)]) })
        use["release"] = ["usageCount": 2, "lastUsedAt": now - day * 120]
        try mac.write(JSONText.write(["skillUsage": use]), to: ".claude.json")
        let before = try mac.contents(), result = scan(mac)

        // A skill for rare days is a hint with a date, never something Auto-Fix does.
        #expect(result.findings.map(\.id) == ["unused-skills"])
        #expect(result.findings[0].isHint && result.findings[0].options.map(\.id) == ["release"] && result.findings[0].evidence[0].quote.hasPrefix("Last used"))

        // What an AI may answer: the patch, plus an attack on the rule about sending with a quote that isn't there.
        let input = CheckInput(files: result.ruleFiles, skills: [], servers: [])
        let answer = try JSONDecoder().decode(RawAnswer.self, from: Data("""
            {"findings":[{"kind":"outdated","title":"Old patch","why":"","guidance":null,"evidence":[{"file":1,"line":3,"quote":"\(patch)"}],
            "options":[{"title":"Remove it","changes":[{"file":1,"line":3,"find":"\(patch)","replace":""}],"setAside":[],"turnOff":[]}]},
            {"kind":"outdated","title":"No need to ask","why":"","guidance":null,"evidence":[{"file":1,"line":4,"quote":"- Ask before sending."}],
            "options":[{"title":"Remove it","changes":[{"file":1,"line":4,"find":"- Ask before sending.","replace":""}],"setAside":[],"turnOff":[]}]}]}
            """.utf8))
        let findings = AnswerChecker(input.whole, statements: []).check(answer).compactMap { Finding($0, input: input, home: home(mac)) }
        #expect(findings.map(\.title) == ["Old patch"] && findings[0].needsAI && !findings[0].isClearCut)

        let change = try changer(mac).apply(findings[0].options[0].changes.compactMap(\.action), title: "", findingID: "")
        var after = before
        after[".claude/CLAUDE.md"] = Data("# Me\n\n- Always ask me before you send anything.\n".utf8).base64EncodedString()
        #expect(try mac.contents() == after)
        _ = try changer(mac).undo(change)
        #expect(try mac.contents() == before)
    }

    // MARK: Pieces

    private func program(_ name: String, in home: TemporaryHome) throws {
        try home.write("", to: ".local/bin/\(name)")
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: home[".local/bin/\(name)"].path)
    }

    private func home(_ home: TemporaryHome) -> HomeFolder { HomeFolder(url: home.url) }
    private func changer(_ home: TemporaryHome) -> FileChanger { FileChanger(home: home.url) }
    private func scan(_ home: TemporaryHome) -> ScanResult { MacScanner(home: home.url, applications: [], programFolders: []).scan() }
}
