import Foundation
import Testing

/// Every test builds a home folder of its own and never looks at the real one.
struct MacScannerTests {
    private let home = TemporaryHome()

    init() throws {
        try home.write("x", to: ".local/share/claude/versions/2.1.354")
        try home.link(".local/bin/claude", to: ".local/share/claude/versions/2.1.354")
        try home.write("x", to: ".codex/packages/standalone/releases/0.177.4-aarch64-apple-darwin/bin/codex")
        try home.link(".local/bin/codex", to: ".codex/packages/standalone/releases/0.177.4-aarch64-apple-darwin/bin/codex")
    }

    @Test func readsVersionsFromFolderNames() {
        let result = scan()
        #expect(result.installs[.claude] == [ToolInstall(place: .terminal, version: "2.1.354")])
        #expect(result.installs[.codex] == [ToolInstall(place: .terminal, version: "0.177.4")])
        #expect(result.installs[.gemini] == nil)
    }

    @Test func findsPersonalAndProjectRules() throws {
        try home.write("me", to: ".claude/CLAUDE.md")
        try home.write("codex", to: ".codex/AGENTS.md")
        try home.write("gemini", to: ".gemini/GEMINI.md")
        try home.write("work", to: "Work/CLAUDE.md")
        try home.write("shop", to: "Work/shop/CLAUDE.md")
        try home.write("shop agents", to: "Work/shop/AGENTS.md")
        try home.write("notes", to: "notes/AGENTS.md")
        try home.useProjects(claude: ["Work/shop", "gone"], codex: ["notes", "Work/shop"])
        // Gemini isn't installed. Claude Code reads AGENTS.md only where there is no CLAUDE.md.
        #expect(agents() == [
            "~/.claude/CLAUDE.md": [.claude], "~/.codex/AGENTS.md": [.codex],
            "~/Work/CLAUDE.md": [.claude], "~/Work/shop/CLAUDE.md": [.claude],
            "~/Work/shop/AGENTS.md": [.codex], "~/notes/AGENTS.md": [.claude, .codex]
        ])
    }

    @Test func countsALinkedFileOnce() throws {
        try home.write("shared", to: ".claude/CLAUDE.md")
        try home.link(".codex/AGENTS.md", to: ".claude/CLAUDE.md")
        #expect(agents() == ["~/.claude/CLAUDE.md": [.claude, .codex]])
    }

    @Test func codexStartsAtTheRepositoryAndPrefersOverrides() throws {
        try home.write("above", to: "Work/AGENTS.md")
        try home.write("top", to: "Work/repo/AGENTS.md")
        try home.write("", to: "Work/repo/app/AGENTS.override.md")
        try home.write("app", to: "Work/repo/app/AGENTS.md")
        try home.write("override", to: "Work/repo/web/AGENTS.override.md")
        try home.write("web", to: "Work/repo/web/AGENTS.md")
        try home.write("x", to: "Work/repo/.git/HEAD")
        try home.useProjects(claude: [], codex: ["Work/repo/app", "Work/repo/web"])
        let codex = agents().filter { $0.value.contains(.codex) }.keys.sorted()
        #expect(codex == ["~/Work/repo/AGENTS.md", "~/Work/repo/app/AGENTS.md", "~/Work/repo/web/AGENTS.override.md"])
    }

    @Test func startsAtTheInnerRepository() throws {
        try home.write("outer", to: "Work/AGENTS.md")
        try home.write("inner", to: "Work/repo/AGENTS.md")
        try home.write("app", to: "Work/repo/app/AGENTS.md")
        try home.write("x", to: "Work/.git/HEAD")
        try home.write("x", to: "Work/repo/.git/HEAD")
        try home.useProjects(claude: [], codex: ["Work/repo/app"])
        // Claude Code goes on above the repository.
        #expect(agents() == ["~/Work/AGENTS.md": [.claude], "~/Work/repo/AGENTS.md": [.claude, .codex], "~/Work/repo/app/AGENTS.md": [.claude, .codex]])
    }

    @Test func claudeReadsAgentsFilesAsItsSettingSays() throws {
        try home.write("claude", to: "shop/CLAUDE.md")
        try home.write("agents", to: "shop/AGENTS.md")
        try home.write("hidden", to: "notes/.claude/AGENTS.md")
        try home.useProjects(claude: ["shop", "notes"], codex: [])
        func claude() -> [String] { agents().filter { $0.value.contains(.claude) }.keys.sorted() }
        func choose(_ files: String) throws {
            try home.write(#"{"pluginConfigs":{"cc-plugin-agents-md@builtin":{"options":{"instructionFiles":"\#(files)"}}}}"#, to: ".claude/settings.json")
        }
        #expect(claude() == ["~/notes/.claude/AGENTS.md", "~/shop/CLAUDE.md"])
        try choose("claude-md-and-agents-md")
        #expect(claude() == ["~/notes/.claude/AGENTS.md", "~/shop/AGENTS.md", "~/shop/CLAUDE.md"])
        try choose("claude-md")
        #expect(claude() == ["~/shop/CLAUDE.md"])
    }

    @Test func codexLeavesOutProjectsItDoesNotTrust() throws {
        try home.write("top", to: "repo/AGENTS.md")
        try home.write("app", to: "repo/app/AGENTS.md")
        try home.write("x", to: "repo/.git/HEAD")
        func codex(_ levels: [(String, String)]) throws -> [String] {
            try home.write(levels.map { "[projects.\"\(home.url.path)/\($0)\"]\ntrust_level = \"\($1)\"\n" }.joined(), to: ".codex/config.toml")
            return agents().filter { $0.value.contains(.codex) }.keys.sorted()
        }
        #expect(try codex([("repo", "untrusted")]).isEmpty)
        #expect(try codex([("repo", "trusted"), ("repo/app", "untrusted")]) == ["~/repo/AGENTS.md"])
        #expect(try codex([("repo", "untrusted"), ("repo/app", "trusted")]) == ["~/repo/AGENTS.md", "~/repo/app/AGENTS.md"])
    }

    @Test func geminiReadsOnlyFilesRightInARulesFolder() throws {
        try home.write("x", to: ".local/bin/agy")
        try home.write("a", to: ".gemini/config/rules/one.md")
        try home.write("b", to: ".gemini/config/rules/more/two.md")
        try home.write("c", to: "shop/.agents/rules/three.md")
        try home.write("d", to: "shop/.agents/rules/more/four.md")
        try home.useProjects(claude: ["shop"], codex: [])
        #expect(agents().keys.sorted() == ["~/.gemini/config/rules/one.md", "~/shop/.agents/rules/three.md"])
    }

    @Test func leavesOutEmptyFilesCopiesAndPlacesOutsideHome() throws {
        try home.write(" \n", to: ".claude/CLAUDE.md")
        try home.write("copy", to: "app/.claude/worktrees/one/CLAUDE.md")
        try home.useProjects(claude: ["app/.claude/worktrees/one", "../../../../../../../../etc"], codex: [])
        #expect(agents().isEmpty)
    }

    // MARK: Helpers

    private func scan() -> ScanResult { MacScanner(home: home.url, applications: [], programFolders: []).scan() }
    private func agents() -> [String: Set<AITool>] { Dictionary(uniqueKeysWithValues: scan().ruleFiles.map { ($0.path, $0.agents) }) }
}
