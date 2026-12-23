import Foundation
import Testing

/// Every check is run on a setup with that one problem, fixed, and run again.
struct SetupCheckerTests {
    private let home = TemporaryHome()

    init() throws {
        try home.write("x", to: ".local/share/claude/versions/2.1.354")
        try home.link(".local/bin/claude", to: ".local/share/claude/versions/2.1.354")
        try program("codex")
        try program("agy")
    }

    // MARK: Programs

    @Test func pointsToWhereAProgramWent() throws {
        try program("node")
        try home.write("model = \"x\"\n\n[mcp_servers.notes]\ncommand = \"/usr/local/bin/node\" # old\nargs = [\"a.js\"]\n", to: ".codex/config.toml")
        let finding = try only()
        #expect(finding.title == "notes can’t start in Codex" && finding.isClearCut && finding.evidence.first?.line == 4)
        try fixAndUndo(finding) {
            #expect(home.text(".codex/config.toml")?.contains("command = \"\(home[".local/bin/node"].path)\" # old\n") == true)
        }
    }

    @Test func turnsOffServersThatCannotStart() throws {
        try home.write("[mcp_servers.notes]\ncommand = \"no-such-program\"\n\n[mcp_servers.off]\ncommand = \"no-such-program\"\nenabled = false\n", to: ".codex/config.toml")
        try home.write("{\n  \"mcpServers\": {\n    \"mail\": {\n      \"command\": \"no-such-program\"\n    }\n  }\n}\n", to: ".gemini/config/mcp_config.json")
        let findings = scan().findings
        #expect(findings.map(\.id) == ["program:~/.codex/config.toml:notes", "program:~/.gemini/config/mcp_config.json:mail"])
        #expect(findings.allSatisfy { !$0.isClearCut })
        try fixAndUndo(findings[0]) { #expect(home.text(".codex/config.toml")?.hasPrefix("[mcp_servers.notes]\nenabled = false\ncommand") == true) }
        try fixAndUndo(findings[1]) { #expect(home.text(".gemini/config/mcp_config.json")?.contains("\"mail\": {\n      \"disabled\": true,\n") == true) }
    }

    @Test func removesAServerFromClaudeWithoutACopyOfTheSignIn() throws {
        let settings = """
        {
          "oauthAccount": "private",
          "mcpServers": {
            "good": {
              "command": "/bin/sh"
            },
            "gone": {
              "command": "no-such-program",
              "args": []
            }
          }
        }
        """
        try home.write(settings, to: ".claude.json")
        let finding = try only()
        try fixAndUndo(finding) {
            let servers = (try? JSONSerialization.jsonObject(with: Data(contentsOf: home[".claude.json"])) as? [String: Any])?["mcpServers"] as? [String: Any]
            #expect(servers?.keys.sorted() == ["good"])
            let kept = FileManager.default.enumerator(at: changer.folder, includingPropertiesForKeys: nil)?.compactMap { $0 as? URL }.filter { $0.pathExtension == "json" }
            #expect(kept?.map(\.lastPathComponent) == ["change.json"])
            let record = try String(contentsOf: try #require(kept?.first), encoding: .utf8)
            #expect(!record.contains("private"))
        }
    }

    @Test func leavesServersAloneThatMayWork() throws {
        try home.write("""
        [mcp_servers.a]
        command = "sh"
        [mcp_servers.b]
        command = "./run.sh"
        [mcp_servers.c]
        command = "/Volumes/Work/run"
        [mcp_servers.d]
        url = "https://example.com/mcp"
        """, to: ".codex/config.toml")
        #expect(scan().servers.count == 4 && scan().findings.isEmpty)
    }

    // MARK: Rules

    @Test func raisesTheLimitOfCodex() throws {
        try home.write(String(repeating: "Some rule for the shop.\n", count: 1500), to: "shop/AGENTS.md")
        try home.useProjects(claude: [], codex: ["shop"])
        let finding = try only()
        #expect(finding.id == "codex-limit" && finding.isClearCut)
        try fixAndUndo(finding) { #expect(home.text(".codex/config.toml")?.hasPrefix("project_doc_max_bytes = 65536\n[projects.") == true) }
        try home.write("project_doc_max_bytes = 40_000\n" + (home.text(".codex/config.toml") ?? ""), to: ".codex/config.toml")
        #expect(scan().findings.isEmpty)
    }

    @Test func includesRulesClaudeSkips() throws {
        try home.write("# Shop\nAsk before you deploy.\n", to: "shop/AGENTS.md")
        try home.write("# Shop\nBe brief.\n", to: "shop/CLAUDE.md")
        try home.useProjects(claude: ["shop"], codex: [])
        let finding = try only()
        #expect(finding.evidence.map(\.quote) == ["Ask before you deploy.", "Be brief."] && !finding.isClearCut)
        try fixAndUndo(finding) { #expect(home.text("shop/CLAUDE.md") == "@AGENTS.md\n\n# Shop\nBe brief.\n") }

        try home.write("First read AGENTS.md.\n", to: "shop/CLAUDE.md")
        #expect(scan().findings.isEmpty)
        try home.write("# Shop\nAsk before you deploy.\n", to: "shop/CLAUDE.md")
        #expect(scan().findings.isEmpty)
    }

    @Test func findsWhereAnImportWent() throws {
        try home.write("Follow the tone in @docs/style.md, always.\n", to: "shop/CLAUDE.md")
        try home.write("x", to: "shop/writing/style.md")
        try home.useProjects(claude: ["shop"], codex: [])
        let finding = try only()
        #expect(finding.isClearCut)
        try fixAndUndo(finding) { #expect(home.text("shop/CLAUDE.md") == "Follow the tone in @writing/style.md, always.\n") }
    }

    @Test func takesOutImportsOfNothing() throws {
        try home.write("""
        # Me
        @gone.md
        See @here.md. Ask @ada, use @types/node, or `@code.md`.
        ```
        @fenced.md
        ```
        <!-- @comment.md -->
        Read @~/nowhere/more.md first.

        """, to: ".claude/CLAUDE.md")
        try home.write("x", to: ".claude/here.md")
        let findings = scan().findings
        #expect(findings.map(\.id) == ["import:~/.claude/CLAUDE.md:gone.md", "import:~/.claude/CLAUDE.md:~/nowhere/more.md"])
        #expect(findings.map(\.isClearCut) == [true, false])
        try fixAndUndo(findings[0]) { #expect(home.text(".claude/CLAUDE.md")?.hasPrefix("# Me\nSee @here.md") == true) }
    }

    @Test func keepsOneOfTheSameRules() throws {
        let rule = "- Run every test before you push anything."
        try home.write("# A\n\(rule)\n- Short one.\n- Short one.\n\(rule)\n  with more below it\n\(rule)\n", to: ".claude/CLAUDE.md")
        let finding = try only()
        #expect(finding.isClearCut && finding.evidence.map(\.line) == [2, 7])
        try fixAndUndo(finding) { #expect(home.text(".claude/CLAUDE.md") == "# A\n\(rule)\n- Short one.\n- Short one.\n\(rule)\n  with more below it\n") }

        try home.write("# A\n\(rule)\n\n# B\n\(rule)\n", to: ".claude/CLAUDE.md")
        #expect(try only().isClearCut == false)
        try home.write("```\n\(rule)\n\(rule)\n```\n", to: ".claude/CLAUDE.md")
        #expect(scan().findings.isEmpty)
    }

    // MARK: Skills and links

    @Test func linksOldGeminiSkills() throws {
        try home.write("x", to: ".gemini/skills/report/SKILL.md")
        try home.write("x", to: ".gemini/skills/shared/SKILL.md")
        try home.write("x", to: ".agents/skills/shared/SKILL.md")
        let finding = try only()
        #expect(finding.evidence.map(\.quote) == ["report"])
        try fixAndUndo(finding) {
            #expect(home.text(".gemini/config/skills/report/SKILL.md") == "x")
            #expect(scan().skills.map(\.name) == ["report", "shared"])
        }
        // Gemini CLI still reads the old folder.
        try program("gemini")
        #expect(scan().findings.isEmpty)
    }

    @Test func removesLinksToNothing() throws {
        try home.link(".claude/skills/gone", to: "old/gone")
        try home.write("x", to: ".claude/skills/here/SKILL.md")
        try FileManager.default.createSymbolicLink(atPath: home[".claude/skills/away"].path, withDestinationPath: "/Volumes/Away/skill")
        let finding = try only()
        #expect(finding.title == "The skill gone leads nowhere" && finding.isClearCut)
        try fixAndUndo(finding) { #expect(home.children(".claude/skills") == ["away", "here"]) }
    }

    @Test func tidiesLinksLeftByGeminiCLI() throws {
        try home.link(".gemini/skills/one", to: "old/one")
        try home.link(".gemini/skills/two", to: "old/two")
        let finding = try only()
        #expect(finding.group == .tidy && finding.title == "2 skills lead nowhere")
        try fixAndUndo(finding) { #expect(home.children(".gemini/skills").isEmpty) }
    }

    // MARK: Keys

    @Test func movesKeysOutOfSharedFiles() throws {
        let key = "ntn_4f9a8b7c6d5e4f3a2b1c"
        try home.write("{\n  \"mcpServers\": {\n    \"notion\": {\n      \"command\": \"sh\",\n      \"env\": {\n        \"NOTION_TOKEN\": \"\(key)\",\n        \"MODE\": \"fast\"\n      }\n    }\n  }\n}\n", to: "shop/.mcp.json")
        try home.write("x", to: "shop/.git/HEAD")
        try home.write("export A=1\n", to: ".zshenv")
        try home.useProjects(claude: ["shop"], codex: [])
        let finding = try only()
        #expect(!String(describing: finding.evidence).contains(key) && !String(describing: finding.options[0].changes.map(\.lines)).contains(key))
        try fixAndUndo(finding) {
            #expect(home.text("shop/.mcp.json")?.contains("\"NOTION_TOKEN\": \"${NOTION_TOKEN}\",\n        \"MODE\": \"fast\"") == true)
            #expect(home.text(".zshenv") == "export A=1\nexport NOTION_TOKEN='\(key)'\n")
        }
        try home.write(".mcp.json\n", to: "shop/.gitignore")
        #expect(scan().findings.isEmpty)
    }

    @Test func takesKeysOutOfRules() throws {
        let key = "sk-proj-AbCdEfGh1234567890abcd"
        try home.write("# Me\nUse \(key) for images.\n", to: ".claude/CLAUDE.md")
        let finding = try only()
        #expect(!finding.isClearCut && !String(describing: finding.evidence).contains(key))
        try fixAndUndo(finding) { #expect(home.text(".claude/CLAUDE.md") == "# Me\nUse [ask me for this key] for images.\n") }
    }

    // MARK: Helpers

    private var changer: FileChanger { FileChanger(home: home.url) }

    private func scan() -> ScanResult { MacScanner(home: home.url, applications: [], programFolders: []).scan() }

    private func only() throws -> Finding {
        let findings = scan().findings
        #expect(findings.count == 1)
        return try #require(findings.first)
    }

    private func program(_ name: String) throws {
        try home.write("x", to: ".local/bin/" + name)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: home[".local/bin/" + name].path)
    }

    /// Makes the change, checks that the problem is gone, and puts everything back as it was.
    private func fixAndUndo(_ finding: Finding, check: () throws -> Void) throws {
        let before = try home.contents()
        let change = try changer.apply(finding.options[0].changes.compactMap(\.action), title: finding.title, findingID: finding.id)
        try check()
        #expect(!scan().findings.contains { $0.id == finding.id })
        _ = try changer.undo(change)
        #expect(try home.contents() == before)
        #expect(scan().findings.contains { $0.id == finding.id })
    }
}
