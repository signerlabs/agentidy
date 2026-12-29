import Foundation
import Testing

/// What each agent reads of a setup, and what a fix would do to that. All of it is worked out from files
/// in a home folder made for the test.
struct LoadCounterTests {
    private let home = TemporaryHome()

    init() throws {
        for name in ["claude", "codex", "agy"] {
            try home.write("", to: ".local/bin/\(name)")
            try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: home[".local/bin/\(name)"].path)
        }
    }

    // MARK: Claude Code

    @Test func claudeReadsWhatItsFilesPullIn() throws {
        try home.write("Be brief.\n@one.md\n", to: ".claude/CLAUDE.md")
        for (name, next) in [("one", "two"), ("two", "three"), ("three", "four"), ("four", "five")] {
            try home.write("Rule \(name).\n@\(next).md\n", to: ".claude/\(name).md")
        }
        try home.write("Too deep.\n", to: ".claude/five.md")
        let pieces = pieces()
        // Four files deep, and no further.
        #expect(pieces.map(\.name) == ["~/.claude/CLAUDE.md", "~/.claude/one.md", "~/.claude/two.md", "~/.claude/three.md", "~/.claude/four.md"])
        #expect(pieces.allSatisfy { $0.tool == .claude && $0.scope == .always })
        #expect(pieces[1].tokens == tokens("Rule one.\n@two.md\n", .claude))
    }

    @Test func claudeReadsAFileOnce() throws {
        try home.useProjects(claude: ["shop", "blog"], codex: [])
        try home.write("@shared.md\n", to: ".claude/CLAUDE.md")
        try home.write("Shared.\n", to: ".claude/shared.md")
        try home.write("Style.\n", to: "style.md")
        // Already read everywhere, so not again here. The other one is read in each of the two.
        try home.write("@~/.claude/shared.md\n@~/style.md\n", to: "shop/CLAUDE.md")
        try home.write("@~/style.md\n", to: "blog/CLAUDE.md")
        let pieces = pieces()
        #expect(pieces.filter { $0.name == "~/.claude/shared.md" }.map(\.scope) == [.always])
        #expect(Set(pieces.filter { $0.name == "~/style.md" }.map(\.scope)) == [.project("shop"), .project("blog")])
    }

    @Test func claudeLeavesOutCommentsAndWaitsWithRulesForSomeFiles() throws {
        try home.useProjects(claude: ["shop"], codex: [])
        try home.write("Be brief.\n<!-- A note\nfor people. -->\n```\n<!-- kept -->\n```\n", to: "shop/CLAUDE.md")
        try home.write("---\ndescription: Always\n---\nUse euros.\n", to: "shop/.claude/rules/money.md")
        try home.write("---\npaths:\n  - \"src/**\"\n---\nUse tabs.\n", to: "shop/.claude/rules/code/tabs.md")
        let pieces = pieces()
        #expect(pieces.map(\.name) == ["CLAUDE.md in shop", ".claude/rules/code/tabs.md in shop", ".claude/rules/money.md in shop"])
        #expect(pieces.map(\.scope) == [.project("shop"), .whenUsed, .project("shop")])
        #expect(pieces[0].tokens == tokens("Be brief.\n```\n<!-- kept -->\n```\n", .claude))
        // The settings at the top of a rule stay behind.
        #expect(pieces[2].tokens == tokens("Use euros.\n", .claude))
    }

    // MARK: Codex

    @Test func codexStopsAtItsLimit() throws {
        try home.useProjects(claude: [], codex: ["shop/site/admin"])
        try home.write("project_doc_max_bytes = 100\n" + (home.text(".codex/config.toml") ?? ""), to: ".codex/config.toml")
        try home.write("", to: "shop/.git/HEAD")
        try home.write(String(repeating: "a", count: 200) + "\n", to: ".codex/AGENTS.md")
        try home.write(String(repeating: "b", count: 79) + "\n", to: "shop/AGENTS.md")
        try home.write(String(repeating: "c", count: 49) + "\n", to: "shop/site/AGENTS.md")
        try home.write("Never read.\n", to: "shop/site/admin/AGENTS.md")
        let counter = count().counter, pieces = pieces().filter { $0.tool == .codex }
        // Its own file is read whole and doesn't count toward the limit. The third is cut, the fourth is left out.
        #expect(pieces.map(\.name) == ["~/.codex/AGENTS.md", "AGENTS.md in shop", "AGENTS.md in site"])
        #expect(pieces.map(\.isCut) == [false, false, true])
        #expect(pieces.map(\.scope) == [.always, .project("shop"), .project("site")])
        #expect(pieces[2].tokens == tokens(String(repeating: "c", count: 20), .codex))

        let finding = try #require(counter.scan.findings.first { $0.id == "codex-limit" })
        let effect = try #require(counter.effect(of: finding.options[0].changes.compactMap(\.action), on: count().pieces))
        #expect(effect.gain == "Codex starts reading AGENTS.md in admin. Codex reads all of AGENTS.md in site.")
        #expect(effect.changes.map(\.id) == ["codex In site", "codex In admin"])
        #expect(effect.changes.map(\.tokens) == [tokens(String(repeating: "c", count: 49) + "\n", .codex) - pieces[2].tokens, tokens("Never read.\n", .codex)])
    }

    // MARK: Antigravity

    @Test func geminiReadsRulesThatSayWhenTheyApply() throws {
        try home.useProjects(claude: ["shop"], codex: [])
        try home.write("Be brief.\n", to: ".gemini/GEMINI.md")
        try home.write("---\ntrigger: always_on\n---\nUse euros.\n", to: "shop/.agents/rules/money.md")
        try home.write("---\ntrigger: model_decision\ndescription: How to write a product page\n---\nShort titles.\n", to: "shop/.agents/rules/pages.md")
        try home.write("---\ntrigger: glob\nglobs: \"*.css\"\n---\nNo floats.\n", to: "shop/.agents/rules/styles.md")
        try home.write("No word on when it applies.\n", to: "shop/.agents/rules/lost.md")
        try home.write("---\ntrigger: always_on\n---\nToo deep.\n", to: "shop/.agents/rules/more/deep.md")
        try home.write(String(repeating: "A long rule.\n", count: 2_000), to: "shop/AGENTS.md")
        let pieces = pieces().filter { $0.tool == .gemini }
        #expect(pieces.map(\.name) == ["~/.gemini/GEMINI.md", "AGENTS.md in shop", ".agents/rules/money.md in shop", ".agents/rules/pages.md in shop", ".agents/rules/pages.md in shop", ".agents/rules/styles.md in shop"])
        #expect(pieces.map(\.scope) == [.always, .project("shop"), .project("shop"), .project("shop"), .whenUsed, .whenUsed])
        // No more than 24,000 bytes of one file.
        #expect(pieces[1].isCut && pieces[1].tokens == tokens(String(String(repeating: "A long rule.\n", count: 2_000).prefix(24_000)), .gemini))
        #expect(pieces[3].tokens == tokens("- ~/shop/.agents/rules/pages.md: How to write a product page", .gemini))
    }

    // MARK: Skills

    @Test func listsSkillsTheWayEachAgentDoes() throws {
        try home.useProjects(claude: ["shop"], codex: [])
        try home.write("{\"skillOverrides\": {\"quiet\": \"name-only\", \"gone\": \"off\", \"mine\": \"user-invocable-only\"}}", to: ".claude/settings.json")
        try skill("report", "Weekly report.", in: ".claude/skills", more: "when_to_use: On Fridays.\n")
        try skill("quiet", "Only its name is listed.", in: ".claude/skills")
        try skill("gone", "Turned off.", in: ".claude/skills")
        try skill("mine", "Only I start it.", in: ".claude/skills")
        try skill("deploy", "Never on its own.", in: ".claude/skills", more: "disable-model-invocation: true\n")
        // One of the user's own hides the project's.
        try skill("report", "The shop's own report.", in: "shop/.claude/skills")
        try skill("launch", "Launch the shop.", in: "shop/.claude/skills")
        try skill("notes", "Meeting notes.", in: ".agents/skills")

        let pieces = pieces(), listed = pieces.filter { $0.kind == .listing }, read = pieces.filter { $0.kind == .skill }
        #expect(listed.filter { $0.tool == .claude }.map(\.name) == ["quiet", "report", "launch"])
        #expect(listed.filter { $0.tool == .claude }.map(\.scope) == [.always, .always, .project("shop")])
        #expect(listed.first { $0.name == "report" }?.tokens == tokens("- report: Weekly report. On Fridays.", .claude))
        #expect(listed.first { $0.name == "quiet" }?.tokens == tokens("- quiet", .claude))
        // What isn't listed can still be started by the user, unless it is turned off.
        #expect(read.filter { $0.tool == .claude }.map(\.name) == ["deploy", "mine", "quiet", "report", "launch"])
        #expect(read.allSatisfy { $0.scope == .whenUsed })
        #expect(read.first { $0.name == "report" }?.tokens == tokens("Do the report.\n", .claude))

        // Codex lists where a skill is, and Antigravity what it is for too.
        let place = home[".agents/skills/notes"].path
        #expect(listed.first { $0.tool == .codex }?.tokens == tokens("- notes: (file: \(place)/SKILL.md)", .codex))
        #expect(listed.first { $0.tool == .gemini }?.tokens == tokens("- notes: Meeting notes. (\(place))", .gemini))
        #expect(read.first { $0.tool == .codex }?.tokens == tokens("---\nname: notes\ndescription: Meeting notes.\n---\nDo the notes.\n", .codex))
    }

    @Test func codexDescribesSkillsWhenToldTo() throws {
        try skill("notes", "Meeting notes.", in: ".codex/skills")
        try home.write("[features]\nomit_skill_descriptions = false\n", to: ".codex/config.toml")
        #expect(pieces().first { $0.kind == .listing }?.tokens == tokens("- notes: Meeting notes. (file: \(home[".codex/skills/notes"].path)/SKILL.md)", .codex))
    }

    // MARK: Projects

    @Test func tellsProjectsWithOneNameApart() throws {
        try home.useProjects(claude: ["work/app", "play/app", "solo"], codex: [])
        for folder in ["work/app", "play/app", "solo", "work"] { try home.write("A rule for \(folder).\n", to: "\(folder)/CLAUDE.md") }
        #expect(pieces().map(\.scope) == [.project("play/app"), .project("solo"), .project("work"), .project("work/app")])
        #expect(pieces().loads.map(\.id) == ["claude In play/app", "claude In solo", "claude In work", "claude In work/app"])
    }

    // MARK: Fixes

    /// Every fix the checks come up with is counted before it is made, made, and counted again. Both
    /// have to say the same, and taking the fix back has to bring back what was read before. All along,
    /// counting with what was seen of the files before has to come out like looking at them afresh.
    @Test func plansEveryFixTheWayItTurnsOut() throws {
        try home.useProjects(claude: ["shop", "blog"], codex: ["shop"])
        try home.write("", to: "shop/.git/HEAD")
        try home.write("# Me\n\n@missing.md\n\n- Keep paragraphs under four sentences.\n- Ask me before you send anything.\n- Keep paragraphs under four sentences.\n", to: ".claude/CLAUDE.md")
        try home.write("Use npm here.\nPrices are in euros.\n", to: "shop/CLAUDE.md")
        try home.write(String(repeating: "Some rule for the shop.\n", count: 1_500), to: "shop/AGENTS.md")
        try home.write("Write for readers in a hurry.\n", to: "blog/AGENTS.md")
        try home.write("Check every link.\n", to: "blog/CLAUDE.md")
        try home.write("No word on when it applies.\n", to: "blog/.agents/rules/tone.md")
        try home.write("---\ntrigger: glob\n---\nOnly the trigger is wrong.\n", to: ".gemini/config/rules/styles.md")
        try skill("report", "Weekly report.", in: ".gemini/skills")
        try skill("notes", "Meeting notes.", in: ".claude/skills")
        try skill("notes", "Meeting notes.", in: ".agents/skills")
        try skill("launch", "Launch the shop.", in: ".claude/skills")
        try skill("launch", "Another way to launch the shop.", in: "shop/.claude/skills")
        try FileManager.default.createSymbolicLink(atPath: home[".claude/skills/lost"].path, withDestinationPath: home["nowhere"].path)
        try home.write("[mcp_servers.notes]\ncommand = \"no-such-program\"\n" + (home.text(".codex/config.toml") ?? ""), to: ".codex/config.toml")

        let changer = FileChanger(home: home.url), folder = HomeFolder(url: home.url)
        let (counter, before) = count()
        let options = counter.scan.findings.flatMap { finding in finding.options.map { (finding: finding, option: $0) } }
        #expect(Set(counter.scan.findings.map { $0.id.prefix { $0 != ":" } }).isSuperset(of: ["codex-limit", "unread", "skipped-rule", "import", "unseen-skills", "link", "same-skill", "repeat", "program"]))

        func pieces(in home: HomeFolder) -> [LoadPiece] {
            LoadCounter(home: home, scan: MacScanner(home: home).rulesAndSkills(like: counter.scan)).pieces()
        }
        var remembering = folder
        remembering.seen = SeenFiles()
        #expect(pieces(in: remembering) == before)

        var planned = 0
        for (finding, option) in options {
            let actions = option.changes.compactMap(\.action)
            let plan = counter.effect(of: actions, on: before)
            let files = try #require(folder.after(actions).map { MacScanner(home: $0).rulesAndSkills(like: counter.scan) })
            #expect(LoadCounter(home: remembering, scan: MacScanner(home: remembering).rulesAndSkills(like: counter.scan)).effect(of: actions, on: before) == plan, "\(finding.id) \(option.id)")

            let change = try changer.apply(actions, title: finding.title, findingID: finding.id)
            let now = MacScanner(home: folder).rulesAndSkills(like: counter.scan), after = LoadCounter(home: folder, scan: now).pieces()
            // The files as they were planned are the files as they are.
            #expect(files.ruleFiles == now.ruleFiles && files.skills == now.skills && files.rulePlaces == now.rulePlaces && files.codexReads == now.codexReads, "\(finding.id) \(option.id)")
            #expect(plan == ContextEffect(of: actions, from: before, to: after, in: [folder]), "\(finding.id) \(option.id)")
            if plan != nil { planned += 1 }
            remembering = remembering.forgetting(actions.map(\.url))
            #expect(pieces(in: remembering) == after, "\(finding.id) \(option.id)")

            _ = try changer.undo(change)
            #expect(pieces(in: folder) == before, "\(finding.id) \(option.id)")
            remembering = remembering.forgetting(change.steps.map(\.url))
            #expect(pieces(in: remembering) == before, "\(finding.id) \(option.id)")
        }
        // Not for a server that can't start, a link to nothing, or the copy of a skill that Claude Code
        // passed over anyway: none of them is anything an agent reads.
        #expect(planned == options.count - 3)
    }

    /// Fixes made in one go are counted one after the other. What each of them does then can differ
    /// from what it would do alone, and has to be what it does once they are made in that order.
    @Test func plansFixesMadeTogetherInTheirOrder() throws {
        try home.useProjects(claude: ["shop"], codex: ["shop"])
        try home.write("", to: "shop/.git/HEAD")
        try home.write("Use npm here.\n", to: "shop/CLAUDE.md")
        // One long rule, often enough to be more than Codex reads of a project.
        let rule = "- " + String(repeating: "Give every price in euros, with two decimals. ", count: 20) + "\n"
        try home.write(String(repeating: rule, count: 40), to: "shop/AGENTS.md")
        let changer = FileChanger(home: home.url), folder = HomeFolder(url: home.url)
        let (counter, before) = count()
        func fix(_ id: String) throws -> [FileAction] {
            try #require(counter.scan.findings.first { $0.id.hasPrefix(id) }).options[0].changes.compactMap(\.action)
        }
        // Claude Code gets to read the file, Codex all of it, then the file loses what it says twice.
        // The last one can't be made a second time.
        let fixes = [try fix("unread"), try fix("codex-limit"), try fix("repeat"), try fix("repeat")]
        let planned = counter.effects(of: fixes, on: before), alone = fixes.map { counter.effect(of: $0, on: before) }

        var pieces = before, made: [ContextEffect?] = [], done: [FileAction] = []
        for actions in fixes {
            guard (try? changer.apply(actions, title: "", findingID: "")) != nil else {
                made.append(nil)
                continue
            }
            let now = LoadCounter(home: folder, scan: MacScanner(home: folder).rulesAndSkills(like: counter.scan)).pieces()
            made.append(ContextEffect(of: actions, from: pieces, to: now, in: [folder]))
            (pieces, done) = (now, done + actions)
        }
        #expect(planned.each == made)
        #expect(planned.joint == ContextEffect(of: done, from: before, to: pieces, in: [folder]))
        #expect(planned.each[3] == nil && planned.each[2] != nil)

        // The first is counted as it would be alone. The third takes from Claude Code what the first
        // gave it, and alone it would take nothing from an agent that doesn't read the file.
        #expect(planned.each[0] == alone[0])
        let given = try #require(planned.each[0]?.changes.first { $0.tool == .claude }?.tokens)
        let taken = try #require(planned.each[2]?.changes.first { $0.tool == .claude }?.tokens)
        #expect(given > 5_000 && taken < -5_000)
        #expect(alone[2]?.changes.contains { $0.tool == .claude } == false)
        // Together they leave Claude Code with that one rule more, not with all of the file.
        let together = try #require(planned.joint?.changes.first { $0.tool == .claude }?.tokens)
        #expect(together == given + taken && together < 500)
    }

    @Test func saysWhatAnAgentGains() throws {
        try home.useProjects(claude: ["blog"], codex: [])
        try home.write("Write for readers in a hurry.\n", to: "blog/AGENTS.md")
        try home.write("Check every link.\n", to: "blog/CLAUDE.md")
        try skill("report", "Weekly report.", in: ".gemini/skills")
        try skill("minutes", "Meeting notes.", in: ".gemini/skills")
        let (counter, before) = count()
        func effect(_ id: String) throws -> ContextEffect {
            let finding = try #require(counter.scan.findings.first { $0.id.hasPrefix(id) })
            return try #require(counter.effect(of: finding.options[0].changes.compactMap(\.action), on: before))
        }

        let unread = try effect("unread")
        #expect(unread.gain == "Claude Code starts reading AGENTS.md in blog.")
        // The new lines in CLAUDE.md, and the file they pull in.
        let more = tokens("@AGENTS.md\n\nCheck every link.\n", .claude) - tokens("Check every link.\n", .claude) + tokens("Write for readers in a hurry.\n", .claude)
        #expect(unread.changes == [ContextLoad(tool: .claude, scope: .project("blog"), tokens: more, isEstimate: true)])

        let unseen = try effect("unseen-skills")
        #expect(unseen.gain == "Gemini finds minutes and report.")
        #expect(unseen.changes.map(\.id) == ["gemini Every request", "gemini Only when used"])
    }

    @Test func saysNothingAboutWhatItDoesNotCount() throws {
        try home.write("Be brief.\n", to: ".claude/CLAUDE.md")
        try home.write("{}", to: ".claude.json")
        let (counter, before) = count()
        let lines = ["Be brief.", ""]
        // Not a file any agent reads.
        #expect(counter.effect(of: [.edit(home[".claude.json"], [LineEdit(line: 1, removed: ["{}"], added: ["{ }"], in: ["{}"])])], on: before) == nil)
        // Read, but the same size afterwards.
        #expect(counter.effect(of: [.edit(home[".claude/CLAUDE.md"], [LineEdit(line: 1, removed: ["Be brief."], added: ["Be short."], in: lines)])], on: before) == ContextEffect())
        // No longer fits the file.
        #expect(counter.effect(of: [.edit(home[".claude/CLAUDE.md"], [LineEdit(line: 1, removed: ["Be long."], added: [], in: ["Be long.", ""])])], on: before) == nil)
    }

    // MARK: Helpers

    private func count() -> (counter: LoadCounter, pieces: [LoadPiece]) {
        let counter = LoadCounter(home: HomeFolder(url: home.url), scan: MacScanner(home: home.url, applications: [], programFolders: []).scan())
        return (counter, counter.pieces())
    }

    private func pieces() -> [LoadPiece] { count().pieces }

    private func tokens(_ text: String, _ tool: AITool) -> Int { TokenEstimate.tokens(in: text, for: tool) }

    private func skill(_ name: String, _ description: String, in folder: String, more: String = "") throws {
        try home.write("---\nname: \(name)\ndescription: \(description)\n\(more)---\nDo the \(name).\n", to: "\(folder)/\(name)/SKILL.md")
    }
}
