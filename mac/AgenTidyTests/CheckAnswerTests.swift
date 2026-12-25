import Foundation
import Testing

/// What an AI says only counts when it can be found in the files, and its fixes have to work on disk.
struct CheckAnswerTests {
    private let home = TemporaryHome()

    init() throws {
        for name in ["claude", "codex", "sh"] {
            try home.write("", to: ".local/bin/\(name)")
            try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: home[".local/bin/\(name)"].path)
        }
        for name in ["draft", "write"] { try home.write("---\nname: \(name)\ndescription: Writes the newsletter\n---\nSteps.\n", to: ".claude/skills/\(name)/SKILL.md") }
        try home.write("{\n  \"mcpServers\": {\n    \"figma\": {\n      \"command\": \"sh\"\n    },\n    \"figma-web\": {\n      \"url\": \"https://mcp.figma.com/mcp\"\n    }\n  }\n}\n", to: ".claude.json")
    }

    @Test func setsASkillAsideAndTurnsAServerOff() async throws {
        let input = await input().cleaned(), before = try home.contents()
        #expect(input.whole.message(marker: "M").contains("figma-web: https://mcp.figma.com/mcp"))
        let findings = try found("""
            {"kind":"overlap","title":"Skills","why":"","guidance":null,"evidence":[{"file":1,"line":3,"quote":"description: Writes the newsletter"},{"file":2,"line":3,"quote":"description: Writes the newsletter"}],
             "options":[{"title":"Keep draft","changes":[],"setAside":[2],"turnOff":[]},{"title":"Keep neither","changes":[],"setAside":[1,2],"turnOff":[]}]},
            {"kind":"overlap","title":"Servers","why":"","guidance":null,"evidence":[{"file":3,"line":0,"quote":"figma"},{"file":4,"line":0,"quote":"figma-web"}],
             "options":[{"title":"Keep the web one","changes":[],"setAside":[],"turnOff":[3]}]}
            """, in: input)
        try #require(findings.map(\.kind) == [.skill, .mcp] && findings.allSatisfy { $0.group == .conflict && $0.tools == [.claude] })
        // Without both of them nobody would write the newsletter.
        #expect(findings[0].options.map(\.title) == ["Keep draft"])

        let changer = FileChanger(home: home.url)
        let first = try changer.apply(findings[0].options[0].changes.compactMap(\.action), title: "", findingID: "")
        #expect(home.children(".claude/skills") == ["draft"])
        let second = try changer.apply(findings[1].options[0].changes.compactMap(\.action), title: "", findingID: "")
        #expect((HomeFolder(url: home.url).json(at: home[".claude.json"])?["mcpServers"] as? [String: Any])?.keys.sorted() == ["figma-web"])
        _ = try changer.undo(second)
        _ = try changer.undo(first)
        #expect(try home.contents() == before)
    }

    @Test func onlyRewritesADescriptionTheAgentCanRead() async throws {
        let input = await input().cleaned()
        let options = ["description: Writes the newsletter. Use on Mondays.", "description: Use when: Monday", "name: other"].map {
            "{\"title\":\"\($0)\",\"changes\":[{\"file\":1,\"line\":3,\"find\":\"description: Writes the newsletter\",\"replace\":\"\($0)\"}],\"setAside\":[],\"turnOff\":[]}"
        }
        let findings = try found("{\"kind\":\"unclear\",\"title\":\"When?\",\"why\":\"\",\"guidance\":null,\"evidence\":[{\"file\":1,\"line\":3,\"quote\":\"description: Writes the newsletter\"}],\"options\":[\(options.joined(separator: ","))]}", in: input)
        #expect(findings.first?.options.map(\.title) == ["description: Writes the newsletter. Use on Mondays."])
        _ = try FileChanger(home: home.url).apply(try #require(findings.first).options[0].changes.compactMap(\.action), title: "", findingID: "")
        #expect(home.text(".claude/skills/draft/SKILL.md") == "---\nname: draft\ndescription: Writes the newsletter. Use on Mondays.\n---\nSteps.\n")
    }

    @Test func mentionsNothingTwice() throws {
        let known = finding(.skill, [("~/.codex/skills/voice", nil), ("~/.agents/skills/voice", nil)])
        #expect(finding(.skill, [("~/.agents/skills/voice/SKILL.md", 2), ("~/.codex/skills/voice/SKILL.md", 2)]).repeats(known))
        // Another problem with one of them is news.
        #expect(!finding(.skill, [("~/.agents/skills/voice/SKILL.md", 3)]).repeats(known))
        #expect(!finding(.skill, [("~/.agents/skills/voice/SKILL.md", 3), ("~/.agents/skills/tone/SKILL.md", 3)]).repeats(known))
        #expect(finding(.rules, [("~/a.md", 4)]).repeats(finding(.rules, [("~/a.md", 4), ("~/b.md", 1)])))
        #expect(!finding(.rules, [("~/a.md", 5)]).repeats(finding(.rules, [("~/a.md", 4)])))
    }

    @Test func remembersWhatIsNew() {
        let known = KnownFindings(home: HomeFolder(url: home.url)), a = finding(.rules, [("a", 1)]), b = finding(.rules, [("b", 1)])
        #expect(known.new(in: [a]).isEmpty)
        known.save([a])
        #expect(known.new(in: [a, b]) == [b.id])
        known.add([b])
        // Said once in a notification, and still new for someone who opens the app.
        #expect(known.new(in: [a, b]).isEmpty && known.new(in: [a, b], isOpen: true) == [b.id])
        known.save([a, b])
        #expect(known.new(in: [a, b], isOpen: true).isEmpty)
    }

    // MARK: Pieces

    private func input() -> CheckInput {
        let scan = MacScanner(home: home.url, applications: [], programFolders: []).scan()
        return CheckInput(files: scan.ruleFiles, skills: scan.skills.sorted { $0.name < $1.name }, servers: scan.servers.sorted { $0.name < $1.name })
    }

    private func found(_ problems: String, in input: CheckInput) throws -> [Finding] {
        let answer = try JSONDecoder().decode(RawAnswer.self, from: Data("{\"findings\":[\(problems)]}".utf8))
        return AnswerChecker(input.whole, statements: []).check(answer).compactMap { Finding($0, input: input, home: HomeFolder(url: home.url)) }
    }

    private func finding(_ kind: AssetKind, _ places: [(String, Int?)]) -> Finding {
        Finding(id: places.map(\.0).joined(), group: .conflict, kind: kind, tools: [], title: "", evidence: places.map { Evidence(path: $0.0, line: $0.1, quote: "x") }, why: "", options: [])
    }
}
