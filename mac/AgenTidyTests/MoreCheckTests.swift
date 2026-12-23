import Foundation
import Testing

/// Rule files without a trigger, skills and servers that are there twice, missing keys and unused skills.
/// Every check has to find its problem, fix it, put everything back, and stay silent when in doubt.
struct MoreCheckTests {
    private let home = TemporaryHome()

    init() throws {
        for name in ["claude", "codex", "agy", "notes-server"] { try program(name) }
    }

    // MARK: Rule files Antigravity skips

    @Test func letsRulesWithoutATriggerApply() throws {
        try home.write("# Style\nBe brief.\n", to: ".gemini/config/rules/style.md")
        let finding = try only()
        #expect(finding.id == "skipped-rule:~/.gemini/config/rules/style.md" && finding.group == .broken && finding.isClearCut)
        #expect(finding.evidence.map(\.quote) == ["# Style"])
        try fixAndUndo(finding) { #expect(home.text(".gemini/config/rules/style.md") == "---\ntrigger: always_on\n---\n\n# Style\nBe brief.\n") }
    }

    @Test func correctsTriggersInAProject() throws {
        try home.write("x", to: "shop/.git/HEAD")
        try home.write("---\r\ndescription: Tests\r\ntrigger: modelDecision # often\r\n---\r\nRun them.\r\n", to: "shop/.agents/rules/tests.md")
        try home.write("---\ntrigger: \"always-on\"\n---\nBe brief.\n", to: "shop/app/.agents/rules/style.md")
        try home.write("---\nglobs: \"*.ts\"\nalwaysApply: false\n---\nNo any.\n", to: "shop/app/.agents/rules/types.md")
        try home.useProjects(claude: [], codex: ["shop/app"])
        let findings = scan().findings
        #expect(findings.map(\.options[0].title) == ["Correct it to model_decision", "Let it always apply", "Add the missing line"])
        #expect(findings.allSatisfy(\.isClearCut) && findings.map { $0.evidence[0].line } == [3, 2, 2])
        try fixAndUndo(findings[0]) { #expect(home.text("shop/.agents/rules/tests.md") == "---\r\ndescription: Tests\r\ntrigger: model_decision\r\n---\r\nRun them.\r\n") }
        try fixAndUndo(findings[1]) { #expect(home.text("shop/app/.agents/rules/style.md") == "---\ntrigger: always_on\n---\nBe brief.\n") }
        try fixAndUndo(findings[2]) { #expect(home.text("shop/app/.agents/rules/types.md")?.hasPrefix("---\ntrigger: glob\nglobs:") == true) }
    }

    @Test func asksWhenATriggerLacksTheRest() throws {
        try home.write("---\ntrigger: glob\n---\nNo any.\n", to: ".gemini/config/rules/types.md")
        let finding = try only()
        #expect(!finding.isClearCut && finding.why.contains("also needs globs"))
        try fixAndUndo(finding) { #expect(home.text(".gemini/config/rules/types.md") == "---\ntrigger: always_on\n---\nNo any.\n") }
    }

    @Test func putsManySkippedRulesTogether() throws {
        for name in ["a", "b", "c", "d"] { try home.write("Rule \(name).\n", to: ".gemini/config/rules/\(name).md") }
        let finding = try only()
        #expect(finding.id == "skipped-rules" && finding.evidence.count == 4 && finding.options[0].changes.count == 4)
        try fixAndUndo(finding) { #expect(home.text(".gemini/config/rules/d.md")?.hasPrefix("---\ntrigger: always_on\n---\n") == true) }
    }

    @Test func leavesRulesAloneThatGeminiReads() throws {
        for (name, block) in [
            ("a", "trigger: always_on"), ("b", "trigger: 'manual' # for releases"), ("c", "trigger: model_decision\ndescription: >\n  Tests"),
            ("d", "trigger: glob\nglob: \"*.ts\""), ("e", "trigger : always_on"), ("f", "trigger: glob\nglobs:\n  - \"*.ts\"")
        ] { try home.write("---\n\(block)\n---\nText.\n", to: ".gemini/config/rules/\(name).md") }
        // Files with these names need no trigger, others lie too deep, are no rules, or were left out on purpose.
        for name in ["AGENTS.md", "GEMINI.md", "README.md", "deeper/g.md", "h.txt", "draft.md"] { try home.write("Text.\n", to: ".gemini/config/rules/" + name) }
        try home.write(" \n", to: ".gemini/config/rules/empty.md")
        try home.write("\n---\ntrigger: always_on\n---\nText.\n", to: ".gemini/config/rules/late.md")
        try home.write("{\"exclude\": [\"draft.md\"]}", to: ".gemini/config/rules.json")
        // Not in the repository of the project.
        try home.write("Text.\n", to: "work/.agents/rules/i.md")
        try home.write("x", to: "work/shop/.git/HEAD")
        try home.useProjects(claude: [], codex: ["work/shop"])
        #expect(titles() == [])
    }

    @Test func leavesRulesAloneWithoutAntigravity() throws {
        try home.write("Text.\n", to: ".gemini/config/rules/a.md")
        try FileManager.default.moveItem(at: home[".local/bin/agy"], to: home[".local/bin/gemini"])
        #expect(scan().installs[.gemini] != nil && titles() == [])
    }

    // MARK: Skills with the same name

    @Test func keepsOneOfTwoSameSkills() throws {
        for folder in [".codex/skills", ".agents/skills"] {
            try skill("report", in: folder)
            try home.write("print(1)", to: folder + "/report/run.py")
        }
        let finding = try only()
        #expect(finding.group == .tidy && finding.isClearCut && finding.options.map(\.title) == ["Keep the one in ~/.agents/skills"])
        #expect(finding.tools == [.codex])
        try fixAndUndo(finding) {
            #expect(home.children(".codex/skills").isEmpty && home.children(".agents/skills/report") == ["SKILL.md", "run.py"])
        }
    }

    @Test func keepsTheSharedCopyWhenItServesAnotherAgent() throws {
        // Gemini prefers its own folder, but Codex would lose the shared one.
        for folder in [".gemini/config/skills", ".agents/skills"] { try skill("report", in: folder) }
        let finding = try only()
        #expect(finding.tools == [.gemini] && finding.options.map(\.title) == ["Keep the one in ~/.agents/skills"])
        try fixAndUndo(finding) { #expect(scan().skills.map(\.agents) == [[.codex, .gemini]]) }
    }

    @Test func asksWhichOfTwoDifferentSkillsToKeep() throws {
        try skill("report", in: ".claude/skills", about: "Weekly numbers")
        try skill("report", in: "shop/.claude/skills", about: "Bug reports")
        try home.useProjects(claude: ["shop"], codex: [])
        let finding = try only()
        #expect(finding.group == .conflict && !finding.isClearCut && finding.needsDecision && finding.evidence.map(\.quote) == ["Weekly numbers", "Bug reports"])
        #expect(finding.options.map(\.title) == ["Keep the one in ~/.claude/skills", "Keep the one in ~/shop/.claude/skills"])
        #expect(finding.why == "Claude Code uses the one in ~/.claude/skills and hides the other. The one in ~/.claude/skills also works in your other projects.")
        try fixAndUndo(finding, option: 0) { #expect(home.children("shop/.claude/skills").isEmpty && !home.children(".claude/skills").isEmpty) }
        try fixAndUndo(finding, option: 1) { #expect(home.children(".claude/skills").isEmpty && !home.children("shop/.claude/skills").isEmpty) }
    }

    @Test func saysWhatEachAgentDoes() throws {
        try skill("report", in: ".agents/skills", about: "Weekly numbers")
        try skill("report", in: "shop/.agents/skills", about: "Bug reports")
        // Every link to a skill goes with it.
        try home.link(".claude/skills/report", to: ".agents/skills/report")
        try home.link("shop/.claude/skills/report", to: "shop/.agents/skills/report")
        try home.useProjects(claude: ["shop"], codex: [])
        let finding = try only()
        #expect(finding.tools == [.claude, .codex, .gemini])
        #expect(finding.why.hasPrefix("Claude Code uses the one in ~/.claude/skills and hides the other. Codex lists both and may pick either. Gemini uses the one in ~/shop/.agents/skills"))
        try fixAndUndo(finding, option: 0) { #expect(home.children("shop/.claude/skills") + home.children("shop/.agents/skills") == []) }
        try fixAndUndo(finding, option: 1) { #expect(home.children(".claude/skills") + home.children(".agents/skills") == []) }
    }

    @Test func offersOnlyWhatNoAgentLosesBy() throws {
        try skill("report", in: ".codex/skills", about: "Weekly numbers")
        try skill("report", in: ".agents/skills", about: "Bug reports")
        // Without the shared one, Gemini would have none.
        let finding = try only()
        #expect(finding.group == .conflict && finding.options.map(\.title) == ["Keep the one in ~/.agents/skills"])
        try fixAndUndo(finding) { #expect(home.children(".codex/skills").isEmpty) }
    }

    @Test func leavesSkillsAloneThatDoNotClash() throws {
        // Two unrelated projects.
        try skill("report", in: "shop/.claude/skills", about: "One")
        try skill("report", in: "blog/.claude/skills", about: "Two")
        // The same skill for everyone, and once more for the team.
        try skill("test", in: ".claude/skills")
        try skill("test", in: "shop/.claude/skills")
        // One folder, two ways in.
        try skill("draw", in: ".agents/skills")
        try home.link(".codex/skills/draw", to: ".agents/skills/draw")
        // Read by different agents.
        try skill("mail", in: ".claude/skills", about: "One")
        try skill("mail", in: ".codex/skills", about: "Two")
        // Codex goes by the name in the skill, not by its folder.
        try home.write("---\nname: plan-a\n---\n", to: ".codex/skills/plan/SKILL.md")
        try home.write("---\nname: plan-b\n---\n", to: ".agents/skills/plan/SKILL.md")
        // Turned off in the settings.
        try skill("quiet", in: ".claude/skills", about: "One")
        try skill("quiet", in: "shop/.claude/skills", about: "Two")
        try home.write("{\"skillOverrides\": {\"quiet\": \"off\"}}", to: ".claude/settings.json")
        try home.useProjects(claude: ["shop", "blog"], codex: [])
        #expect(titles() == [])
    }

    @Test func leavesSkillsAloneThatCodexTurnedOff() throws {
        try skill("report", in: ".codex/skills", about: "One")
        try skill("report", in: ".agents/skills", about: "Two")
        try home.write("[[skills.config]]\npath = \"\(home[".codex/skills/report/SKILL.md"].path)\"\nenabled = false\n", to: ".codex/config.toml")
        #expect(titles() == [])
    }

    // MARK: Missing keys

    @Test func addsAVariableForClaude() throws {
        try home.write("{\n  \"mcpServers\": {\n    \"notion\": {\n      \"type\": \"http\",\n      \"url\": \"https://example.com/mcp\",\n      \"headers\": {\n        \"Authorization\": \"Bearer ${NOTION_TOKEN}\"\n      }\n    }\n  }\n}\n", to: ".claude.json")
        try home.write("{\n  \"env\": {\n    \"MODE\": \"fast\"\n  },\n  \"model\": \"x\"\n}\n", to: ".claude/settings.json")
        try home.write("# export NOTION_TOKEN=old\nexport OTHER=1 # NOTION_TOKEN=x\n", to: ".zshrc")
        let finding = try only()
        #expect(finding.id == "missing-key:claude:NOTION_TOKEN" && finding.group == .broken && !finding.isClearCut)
        #expect(finding.evidence == [Evidence(tool: .claude, path: "~/.claude.json", line: 7, quote: "\"Authorization\": \"Bearer ${NOTION_TOKEN}\"")])
        #expect(finding.options.map(\.title) == ["Add the key", "Remove notion"] && finding.options[0].input == FixInput(name: "NOTION_TOKEN"))
        #expect(shown(finding, 0).contains("    \"NOTION_TOKEN\": \"your key\""))
        try fixAndUndo(finding, option: 0, value: "k\"1") {
            #expect(home.text(".claude/settings.json") == "{\n  \"env\": {\n    \"MODE\": \"fast\",\n    \"NOTION_TOKEN\": \"k\\\"1\"\n  },\n  \"model\": \"x\"\n}\n")
        }
        try fixAndUndo(finding, option: 1) { #expect(scan().servers.isEmpty) }
    }

    @Test func makesTheSettingsFileWhenThereIsNone() throws {
        try home.write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"command\": \"notes-server\",\n      \"args\": [\"--key\", \"${NOTES_KEY}\"]\n    },\n    \"b\": {\n      \"command\": \"notes-server\",\n      \"env\": {\n        \"KEY\": \"${NOTES_KEY}\"\n      }\n    }\n  }\n}\n", to: ".claude.json")
        // One variable, one finding.
        let finding = try only()
        #expect(finding.title == "2 servers are missing a key" && finding.evidence.map(\.quote) == ["${NOTES_KEY}", "\"KEY\": \"${NOTES_KEY}\""])
        #expect(shown(finding, 0) == ["{", "  \"env\": {", "    \"NOTES_KEY\": \"your key\"", "  }", "}"])
        try fixAndUndo(finding, option: 0, value: "k1") { #expect(home.text(".claude/settings.json") == "{\n  \"env\": {\n    \"NOTES_KEY\": \"k1\"\n  }\n}\n") }
        try fixAndUndo(finding, option: 1) { #expect(scan().servers.isEmpty) }
    }

    @Test func addsAVariableForCodex() throws {
        try home.write("""
        [mcp_servers.notion]
        url = "https://example.com/mcp"
        bearer_token_env_var = "NOTION_TOKEN"

        [mcp_servers.notes]
        command = "notes-server"
        env_vars = ["NOTES_KEY", "LOG_LEVEL"]

        """, to: ".codex/config.toml")
        try home.write("A=1", to: ".codex/.env")
        let findings = scan().findings
        #expect(findings.map(\.id) == ["missing-key:codex:NOTES_KEY", "missing-key:codex:NOTION_TOKEN"])
        #expect(findings[1].evidence == [Evidence(tool: .codex, path: "~/.codex/config.toml", line: 3, quote: "bearer_token_env_var = \"NOTION_TOKEN\"")])
        #expect(shown(findings[1], 0).last == "NOTION_TOKEN='your key'")
        try fixAndUndo(findings[1], option: 0, value: "it's") { #expect(home.text(".codex/.env") == "A=1\nNOTION_TOKEN='it'\\''s'") }
        try fixAndUndo(findings[1], option: 1) { #expect(scan().servers.map(\.isOn) == [false, true]) }
        try FileManager.default.removeItem(at: home[".codex/.env"])
        try fixAndUndo(scan().findings[0], option: 0, value: "k1") { #expect(home.text(".codex/.env") == "NOTES_KEY='k1'\n") }
    }

    @Test func fillsInExamplesFromTheDocs() throws {
        try home.write("{\n  \"mcpServers\": {\n    \"maps\": {\n      \"command\": \"notes-server\",\n      \"env\": {\n        \"MAPS_API_KEY\": \"YOUR_API_KEY\",\n        \"MODE\": \"xxx\"\n      }\n    }\n  }\n}\n", to: ".gemini/config/mcp_config.json")
        try home.write("[mcp_servers.mail]\nurl = \"https://example.com/mcp\"\nhttp_headers = { \"X-Team\" = \"a\", \"Authorization\" = \"Bearer <token>\" }\n\n[mcp_servers.notes]\ncommand = \"notes-server\"\n[mcp_servers.notes.env]\nNOTES_TOKEN = '' # soon\n", to: ".codex/config.toml")
        let findings = scan().findings
        #expect(findings.map(\.title) == ["mail is missing its key", "notes is missing its key", "maps is missing its key"])
        #expect(findings.map { $0.evidence[0].line } == [3, 8, 6])
        #expect(shown(findings[2], 0).contains("        \"MAPS_API_KEY\": \"YOUR_API_KEY\",") && shown(findings[2], 0).contains("        \"MAPS_API_KEY\": \"your key\","))
        try fixAndUndo(findings[0], option: 0, value: "k1") { #expect(home.text(".codex/config.toml")?.contains("\"X-Team\" = \"a\", \"Authorization\" = \"Bearer k1\" }") == true) }
        try fixAndUndo(findings[1], option: 0, value: "k1") { #expect(home.text(".codex/config.toml")?.contains("NOTES_TOKEN = \"k1\" # soon") == true) }
        try fixAndUndo(findings[2], option: 0, value: "k1") { #expect(home.text(".gemini/config/mcp_config.json")?.contains("\"MAPS_API_KEY\": \"k1\",\n        \"MODE\": \"xxx\"") == true) }
        try fixAndUndo(findings[2], option: 1) { #expect(scan().servers.last?.isOn == false) }
    }

    @Test func keepsKeysOutOfSharedFiles() throws {
        try home.write("{\n  \"mcpServers\": {\n    \"maps\": {\n      \"type\": \"http\",\n      \"url\": \"https://example.com/mcp\",\n      \"headers\": {\n        \"Authorization\": \"Bearer YOUR_TOKEN\"\n      }\n    }\n  }\n}\n", to: "shop/.mcp.json")
        try home.write("x", to: "shop/.git/HEAD")
        try home.write("{\"enabledMcpjsonServers\": [\"maps\"]}", to: "shop/.claude/settings.local.json")
        try home.useProjects(claude: ["shop"], codex: [])
        let finding = try only()
        try fixAndUndo(finding, option: 0, value: "k1") {
            #expect(home.text("shop/.mcp.json")?.contains("\"Authorization\": \"Bearer ${MAPS_TOKEN}\"") == true)
            #expect(home.text(".claude/settings.json") == "{\n  \"env\": {\n    \"MAPS_TOKEN\": \"k1\"\n  }\n}\n")
        }
    }

    @Test func onlyTurnsOffWhatNeedsAReservedName() throws {
        try home.write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"type\": \"http\",\n      \"url\": \"https://example.com/${ANTHROPIC_TEST_KEY}\"\n    }\n  }\n}\n", to: ".claude.json")
        #expect(try only().options.map(\.title) == ["Remove a"])
    }

    @Test func leavesKeysAloneThatAreSet() throws {
        try home.write("""
        {
          "mcpServers": {
            "a": {
              "command": "notes-server",
              "args": ["${SET_IN_SETTINGS}", "${SET_IN_SHELL}", "${SET_FURTHER_ON}", "${WITH_DEFAULT:-x}", "${HOME}/a", "${OWN_KEY}", "${lowercase}"],
              "env": {
                "OWN_KEY": "k1",
                "THEME": "",
                "API_KEY": "sk-1",
                "DB_PASSWORD": "password"
              }
            },
            "b": {
              "command": "sh",
              "args": ["-c", "X=1; echo ${X_LATER}"]
            },
            "c": {
              "command": "no-such-program",
              "args": ["${NEVER_SET}"]
            }
          }
        }
        """, to: ".claude.json")
        try home.write("{\"env\": {\"SET_IN_SETTINGS\": \"\"}}", to: ".claude/settings.json")
        try home.write("export SET_IN_SHELL=1 B=2\neval \"$(/opt/homebrew/bin/brew shellenv)\"\nsource <(kubectl completion zsh)\n[ -s \"$NVM_DIR/nvm.sh\" ] && \\. \"$NVM_DIR/nvm.sh\"\nif [ -f ~/.more ]; then . ~/.more; fi\nsource ~/.zshrc\n", to: ".zshrc")
        try home.write("typeset -x SET_FURTHER_ON\n", to: ".more")
        try home.write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"SET_FOR_CODEX\"\n\n[mcp_servers.b]\ncommand = \"notes-server\"\nenabled = false\nenv_vars = [\"NEVER_SET_KEY\"]\n", to: ".codex/config.toml")
        try home.write("SET_FOR_CODEX=1\n", to: ".codex/.env")
        // Antigravity doesn't fill in variables, so nothing is known about this one.
        try home.write("{\"mcpServers\": {\"a\": {\"command\": \"notes-server\", \"env\": {\"A_KEY\": \"${NEVER_SET}\"}}}}", to: ".gemini/config/mcp_config.json")
        #expect(titles() == ["c can’t start in Claude Code"])
    }

    @Test(arguments: [
        "source \"$DOTFILES/keys.zsh\"", "eval \"$(direnv hook zsh)\"", "eval \"$(my-keys)\"", "for f in ~/.zsh/*; do source $f; done", "export $(cat ~/.keys | xargs)",
        "source <(my-keys)", "op signin", "export ZDOTDIR=~/.config/zsh"
    ])
    func staysSilentWhenTheShellMaySetMore(line: String) throws {
        try home.write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"NEVER_SET\"\n", to: ".codex/config.toml")
        #expect(scan().findings.count == 1)
        try home.write(line + "\n", to: ".zshrc")
        #expect(titles() == [])
        // It makes no difference to an example from the docs.
        try home.write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nhttp_headers = { X-Api-Key = \"changeme\" }\n", to: ".codex/config.toml")
        #expect(scan().findings.count == 1)
    }

    @Test func leavesServersAloneThatAreNotInUse() throws {
        let server = "{\"mcpServers\": {\"a\": {\"command\": \"notes-server\", \"env\": {\"A_KEY\": \"${NEVER_SET}\", \"B_KEY\": \"\"}}}}"
        try home.write(server, to: "shop/.mcp.json")
        try home.write("[mcp_servers.a]\ncommand = \"notes-server\"\nenv_vars = [\"NEVER_SET_KEY\"]\n", to: "blog/.codex/config.toml")
        // Not approved by the user, and not trusted by Codex.
        try home.useProjects(claude: ["shop", "blog"], codex: [])
        #expect(titles() == [])
        try home.write("{\"enableAllProjectMcpServers\": true}", to: ".claude/settings.json")
        #expect(scan().findings.count == 2)
        try home.write("{\"disabledMcpjsonServers\": [\"a\"]}", to: "shop/.claude/settings.local.json")
        #expect(titles() == [])
        try home.useProjects(claude: ["shop"], codex: ["blog"])
        #expect(scan().findings.map(\.id) == ["missing-key:codex:NEVER_SET_KEY"])
    }

    @Test(arguments: ["YOUR_API_KEY", "your-key-here", "<token>", "xxx", "sk-xxxxxxxx", "ghp_...", "changeme", "[your token]", "PASTE_TOKEN_HERE", "", "Bearer YOUR_TOKEN"])
    func knowsExamples(value: String) throws {
        try home.write("{\"mcpServers\": {\"a\": {\"url\": \"https://example.com\", \"headers\": {\"Authorization\": \"\(value)\"}}}}", to: ".gemini/config/mcp_config.json")
        #expect(scan().findings.count == 1)
    }

    @Test(arguments: ["password", "secret", "dummy", "ntn_4f9a8b7c6d5e", "Bearer abc123", "op://work/notion/key", "${A_KEY}", "xoxb-12", "hunter2", "none"])
    func leavesValuesAloneThatMayBeReal(value: String) throws {
        try home.write("{\"mcpServers\": {\"a\": {\"url\": \"https://example.com\", \"headers\": {\"Authorization\": \"\(value)\"}}}}", to: ".gemini/config/mcp_config.json")
        #expect(titles() == [])
    }

    // MARK: Plugins

    @Test func prefersTheSkillOfAPlugin() throws {
        try plugin("office@company", for: .claude)
        try skill("report", in: "plugins/office/skills", about: "Weekly numbers")
        try skill("report", in: ".claude/skills", about: "Weekly numbers")
        let finding = try only()
        #expect(finding.id == "plugin-skill:~/.claude/skills/report" && finding.group == .tidy && finding.isClearCut)
        try fixAndUndo(finding) { #expect(home.children(".claude/skills").isEmpty) }
        // Changed by the user, so worth a look.
        try home.write("---\nname: report\ndescription: Weekly numbers\n---\nIn blue.\n", to: ".claude/skills/report/SKILL.md")
        #expect(try only().isClearCut == false)
    }

    @Test func readsSkillsListedInAMarketplace() throws {
        try plugin("office@company", for: .claude, manifest: nil)
        try home.write("{\"plugins\": [{\"name\": \"office\", \"skills\": [\"./skills/report\"]}]}", to: ".claude/plugins/marketplaces/company/.claude-plugin/marketplace.json")
        for name in ["report", "draw"] {
            try skill(name, in: "plugins/office/skills")
            try skill(name, in: ".claude/skills")
        }
        // The other one is in the folder, but belongs to another plugin.
        #expect(titles() == ["The skill report is also in a plugin"])
    }

    @Test func leavesSkillsAloneThatNoPluginReplaces() throws {
        try plugin("office@company", for: .claude)
        try plugin("office@company", for: .codex)
        try skill("report", in: "plugins/office/skills", about: "Weekly numbers")
        try skill("draw", in: ".codex/plugins/cache/company/office/1.0.0/skills")
        // About something else.
        try skill("report", in: ".claude/skills", about: "Bug reports")
        // Belongs to a project.
        try skill("report", in: "shop/.claude/skills", about: "Weekly numbers")
        // Gemini has no such plugin and would lose it.
        try skill("draw", in: ".agents/skills")
        // The plugin leads to the user's own folder.
        try skill("mail", in: ".claude/skills")
        try home.link("plugins/office/skills/mail", to: ".claude/skills/mail")
        #expect(titles() == [])
        // Turned off.
        try skill("plan", in: "plugins/office/skills")
        try skill("plan", in: ".claude/skills")
        #expect(scan().findings.count == 1)
        try home.write("{\"enabledPlugins\": {\"office@company\": false}}", to: ".claude/settings.json")
        #expect(titles() == [])
    }

    @Test func turnsOffServersThatAPluginStarts() throws {
        try plugin("office@company", for: .codex)
        try home.write("{\"mcpServers\": {\"wiki\": {\"type\": \"http\", \"url\": \"https://example.com/mcp\"}}}", to: ".codex/plugins/cache/company/office/1.0.0/.mcp.json")
        try home.write((home.text(".codex/config.toml") ?? "") + "\n[mcp_servers.docs]\nurl = \"https://example.com/mcp\"\n", to: ".codex/config.toml")
        try home.write("{\"name\": \"pics\"}", to: ".gemini/config/plugins/pics/plugin.json")
        try home.write("{\"mcpServers\": {\"draw\": {\"command\": \"notes-server\", \"args\": [\"--fast\"]}}}", to: ".gemini/config/plugins/pics/mcp_config.json")
        try home.write("{\n  \"mcpServers\": {\n    \"draw\": {\n      \"command\": \"notes-server\",\n      \"args\": [\"--fast\"]\n    }\n  }\n}\n", to: ".gemini/config/mcp_config.json")
        let findings = scan().findings
        #expect(findings.map(\.title) == ["docs runs twice in Codex", "draw runs twice in Gemini"] && findings.allSatisfy { $0.group == .tidy && !$0.isClearCut })
        for finding in findings { try fixAndUndo(finding) { #expect(scan().servers.count { !$0.isOn } == 1) } }

        // The plugin's own one is off already.
        try home.write((home.text(".codex/config.toml") ?? "") + "\n[plugins.\"office@company\".mcp_servers.wiki]\nenabled = false\n", to: ".codex/config.toml")
        #expect(titles() == ["draw runs twice in Gemini"])
    }

    @Test func leavesServersAloneThatRunOnce() throws {
        for agent in [AITool.claude, .codex] { try plugin("office@company", for: agent) }
        // Claude Code connects once by itself.
        try home.write("{\"wiki\": {\"command\": \"notes-server\"}}", to: "plugins/office/.mcp.json")
        try home.write("{\"mcpServers\": {\"docs\": {\"command\": \"notes-server\"}}}", to: ".claude.json")
        // Another key, another address, and a name that Codex only starts once.
        let servers = ["a": ["url": "https://example.com/a"], "b": ["url": "https://example.com/b"], "c": ["url": "https://example.com/c"]]
        try home.write(JSONText.write(["mcpServers": servers]), to: ".codex/plugins/cache/company/office/1.0.0/mcp.json")
        try home.write((home.text(".codex/config.toml") ?? "") + """

        [mcp_servers.a2]
        url = "https://example.com/a"
        http_headers = { X-Team = "1" }
        [mcp_servers.b2]
        url = "https://example.com/b?x=1"
        [mcp_servers.c]
        url = "https://example.com/c"

        """, to: ".codex/config.toml")
        #expect(scan().servers.count == 4 && titles() == [])
    }

    @Test func turnsOffTheSecondOfTwoSameServers() throws {
        try home.write("[mcp_servers.docs]\nurl = \"https://example.com/mcp\"\n\n[mcp_servers.wiki]\nurl = \"https://example.com/mcp\"\n\n[mcp_servers.more]\nurl = \"https://example.com/mcp\"\n", to: ".codex/config.toml")
        let finding = try only()
        #expect(finding.title == "3 servers are the same one" && finding.options.map(\.title) == ["Turn the 2 servers off"])
        try fixAndUndo(finding) { #expect(scan().servers.map(\.isOn) == [true, false, false]) }
        try home.write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"command\": \"notes-server\"\n    },\n    \"b\": {\n      \"command\": \"notes-server\"\n    }\n  }\n}\n", to: ".claude.json")
        try home.write("", to: ".codex/config.toml")
        try fixAndUndo(try only()) { #expect(scan().servers.map(\.name) == ["a"]) }
    }

    @Test func leavesServersAloneThatDiffer() throws {
        let server = ["command": "notes-server"]
        let settings: [String: Any] = [
            "mcpServers": ["a": server, "b": ["command": "notes-server", "env": ["TEAM": "1"]], "c": ["command": "notes-server", "env": ["TEAM": "2"]]],
            // For one project only, and the same name wins there.
            "projects": [home["shop"].path: ["mcpServers": ["d": server]]]
        ]
        try home.write(JSONText.write(settings), to: ".claude.json")
        try home.write("x", to: "shop/a.txt")
        try home.write("[mcp_servers.a]\ncommand = \"notes-server\"\n[mcp_servers.b]\ncommand = \"notes-server\"\nenabled = false\n", to: ".codex/config.toml")
        #expect(scan().servers.count == 6 && titles() == [])
    }

    // MARK: Unused skills

    @Test func suggestsSkillsNobodyUses() throws {
        try manySkills(used: ["s1": 1, "s2": 5, "s3": 20, "s4": 80, "s5": 200, "gone": 400])
        try age(["s6"], days: 100)
        let findings = checker().unusedSkills(now: Self.now)
        let finding = try #require(findings.first)
        #expect(findings.count == 1 && finding.isHint && finding.allowsSeveral && finding.id == "unused-skills")
        #expect(finding.options.map(\.id) == ["s5", "s6"] && finding.evidence.map(\.quote) == ["Last used June 6, 2026", "No use noted"])

        let before = try home.contents()
        let change = try changer.apply(try #require(FixOption.joining(finding.options)).changes.compactMap(\.action), title: "x", findingID: finding.id)
        #expect(home.children(".claude/skills").count == 10 && checker().unusedSkills(now: Self.now).isEmpty)
        _ = try changer.undo(change)
        #expect(try home.contents() == before)
    }

    @Test func leavesSkillsAloneThatMayBeUsed() throws {
        try manySkills(used: ["s1": 1, "s2": 200, "s3": 200, "s4": 200, "s5": 200, "s6": 200, "s8": 200])
        // A project has one with the same name.
        try skill("s2", in: "shop/.claude/skills")
        // Codex reads the same folder.
        try home.link(".codex/skills/s3", to: ".claude/skills/s3")
        // These take no room.
        try home.write("---\nname: s4\ndisable-model-invocation: true\n---\n", to: ".claude/skills/s4/SKILL.md")
        try home.write("{\"skillOverrides\": {\"s5\": \"name-only\"}}", to: ".claude/settings.json")
        // Noted under the name in the skill.
        try home.write("---\nname: s1\n---\n", to: ".claude/skills/s6/SKILL.md")
        // Only linked lately, and nobody has used it yet.
        try skill("s13", in: "tools")
        try home.link(".claude/skills/s13", to: "tools/s13")
        #expect(checker().unusedSkills(now: Self.now).first?.options.map(\.id) == ["s8"])
    }

    @Test func staysSilentWithTooFewNotes() throws {
        try manySkills(used: ["s1": 1, "s2": 200, "s3": 3, "s4": 4])
        #expect(checker().unusedSkills(now: Self.now).isEmpty)
        // Claude Code hasn't been used for a while.
        try manySkills(used: ["s1": 20, "s2": 200, "s3": 30, "s4": 40, "s5": 50])
        #expect(checker().unusedSkills(now: Self.now).isEmpty)
        // Few skills, so there is room for all of them.
        try manySkills(used: ["s1": 1, "s2": 200, "s3": 3, "s4": 4, "s5": 5])
        #expect(checker().unusedSkills(now: Self.now).count == 1)
        for number in 6...12 { try FileManager.default.removeItem(at: home[".claude/skills/s\(number)"]) }
        #expect(checker().unusedSkills(now: Self.now).isEmpty)
    }

    // MARK: Links that lead nowhere

    @Test func survivesLinksToNothing() throws {
        let places = [
            ".gemini/config/rules/a.md", ".gemini/config/rules.json", ".claude/skills/a", ".codex/skills/a", ".gemini/config/skills/a", ".agents/skills/a", ".zshrc", ".codex/.env",
            ".claude/settings.json", "shop/.agents/rules/a.md", "shop/.claude/skills/a", "shop/.mcp.json", ".gemini/config/plugins/a", ".gemini/config/plugins/b/skills"
        ]
        for place in places { try home.link(place, to: "gone/" + place) }
        try home.write("{}", to: ".gemini/config/plugins/b/plugin.json")
        try home.write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"NEVER_SET\"\n\n[projects.\"\(home["shop"].path)\"]\ntrust_level = \"trusted\"\n", to: ".codex/config.toml")
        let findings = scan().findings
        #expect(findings.filter { !$0.id.hasPrefix("link:") }.map(\.id) == ["missing-key:codex:NEVER_SET"])
        // There is no place to put the key.
        #expect(findings.first?.options.map(\.title) == ["Turn a off"])
    }

    @Test func takesAwayASkillInALinkedFolderOnce() throws {
        try skill("report", in: ".agents/skills")
        try home.link(".codex/skills", to: ".agents/skills")
        try skill("report", in: ".gemini/config/skills")
        let finding = try only()
        try fixAndUndo(finding) { #expect(scan().skills.count == 1) }
        let own = try #require(scan().skills.first { $0.places.count == 2 })
        #expect(SkillShelf.changes(settingAside: own, home: HomeFolder(url: home.url)).count == 1)
    }

    // MARK: Helpers

    private static let now = Date(timeIntervalSince1970: 1_798_027_200)

    private var changer: FileChanger { FileChanger(home: home.url) }
    private var scanner: MacScanner { MacScanner(home: home.url, applications: [], programFolders: []) }

    private func scan() -> ScanResult { scanner.scan() }
    private func titles() -> [String] { scan().findings.map(\.title) }
    private func checker() -> SetupChecker { SetupChecker(home: HomeFolder(url: home.url), programs: scanner.programs, scan: scan()) }

    private func only() throws -> Finding {
        let findings = scan().findings
        #expect(findings.count == 1, "\(findings.map(\.title))")
        return try #require(findings.first)
    }

    /// The lines on screen. The mark for the key never gets there.
    private func shown(_ finding: Finding, _ option: Int) -> [String] {
        let lines = finding.options[option].changes.flatMap(\.lines).map(\.text)
        #expect(!lines.contains { $0.contains(FixInput.mark) })
        return lines
    }

    private func program(_ name: String) throws {
        try home.write("x", to: ".local/bin/" + name)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: home[".local/bin/" + name].path)
    }

    private func skill(_ name: String, in folder: String, about: String = "Some help") throws {
        try home.write("---\nname: \(name)\ndescription: \(about)\n---\nText.\n", to: "\(folder)/\(name)/SKILL.md")
    }

    /// Turned on, and with its files where the agent notes them.
    private func plugin(_ id: String, for agent: AITool, manifest: String? = "{\"name\": \"office\"}") throws {
        if agent == .claude {
            try home.write("{\"enabledPlugins\": {\"\(id)\": true}}", to: ".claude/settings.json")
            try home.write("{\"plugins\": {\"\(id)\": [{\"installPath\": \"\(home["plugins/office"].path)\"}]}}", to: ".claude/plugins/installed_plugins.json")
            if let manifest { try home.write(manifest, to: "plugins/office/.claude-plugin/plugin.json") }
        } else {
            try home.write("[plugins.\"\(id)\"]\nenabled = true\n", to: ".codex/config.toml")
            if let manifest { try home.write(manifest, to: ".codex/plugins/cache/company/office/1.0.0/.codex-plugin/plugin.json") }
        }
    }

    /// Twelve skills for Claude Code, and how many days ago some were used.
    private func manySkills(used: [String: Double]) throws {
        for number in 1...12 { try skill("s\(number)", in: ".claude/skills") }
        let use = used.mapValues { ["usageCount": 1, "lastUsedAt": (Self.now.timeIntervalSince1970 - $0 * 86_400) * 1000] }
        try home.write(JSONText.write(["skillUsage": use, "projects": [home["shop"].path: [String: Any]()]]), to: ".claude.json")
        try home.write("x", to: "shop/a.txt")
        try age((1...12).map { "s\($0)" }, days: 1)
    }

    private func age(_ skills: [String], days: Double) throws {
        let date = Self.now.addingTimeInterval(-days * 86_400)
        for skill in skills {
            for path in ["/SKILL.md", ""] { try FileManager.default.setAttributes([.creationDate: date, .modificationDate: date], ofItemAtPath: home[".claude/skills/" + skill + path].path) }
        }
    }

    /// Makes the change, checks that the problem is gone, and puts everything back as it was.
    private func fixAndUndo(_ finding: Finding, option: Int = 0, value: String = "", check: () throws -> Void) throws {
        let before = try home.contents()
        let change = try changer.apply(finding.options[option].filled(with: value).changes.compactMap(\.action), title: finding.title, findingID: finding.id)
        try check()
        #expect(!scan().findings.contains { $0.id == finding.id })
        _ = try changer.undo(change)
        #expect(try home.contents() == before)
        #expect(scan().findings.contains { $0.id == finding.id })
    }
}
