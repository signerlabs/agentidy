import Foundation
import Testing

/// Every test builds a home folder of its own and never looks at the real one.
final class MacScannerTests {
    private let home: URL

    init() throws {
        home = FileManager.default.temporaryDirectory.resolvingSymlinksInPath().appending(path: "agentidy-\(UUID().uuidString)")
        try write("x", to: ".local/share/claude/versions/2.1.354")
        try link(".local/bin/claude", to: ".local/share/claude/versions/2.1.354")
        try write("x", to: ".codex/packages/standalone/releases/0.177.4-aarch64-apple-darwin/bin/codex")
        try link(".local/bin/codex", to: ".codex/packages/standalone/releases/0.177.4-aarch64-apple-darwin/bin/codex")
    }

    deinit { try? FileManager.default.removeItem(at: home) }

    @Test func readsVersionsFromFolderNames() {
        let result = scan()
        #expect(result.installs[.claude] == [ToolInstall(place: .terminal, version: "2.1.354")])
        #expect(result.installs[.codex] == [ToolInstall(place: .terminal, version: "0.177.4")])
        #expect(result.installs[.gemini] == nil)
    }

    @Test func findsPersonalAndProjectRules() throws {
        try write("me", to: ".claude/CLAUDE.md")
        try write("codex", to: ".codex/AGENTS.md")
        try write("gemini", to: ".gemini/GEMINI.md")
        try write("work", to: "Work/CLAUDE.md")
        try write("shop", to: "Work/shop/CLAUDE.md")
        try write("shop agents", to: "Work/shop/AGENTS.md")
        try write("notes", to: "notes/AGENTS.md")
        try useProjects(claude: ["Work/shop", "gone"], codex: ["notes", "Work/shop"])
        // Gemini isn't installed. Claude Code reads AGENTS.md only where there is no CLAUDE.md.
        #expect(agents() == [
            "~/.claude/CLAUDE.md": [.claude], "~/.codex/AGENTS.md": [.codex],
            "~/Work/CLAUDE.md": [.claude], "~/Work/shop/CLAUDE.md": [.claude],
            "~/Work/shop/AGENTS.md": [.codex], "~/notes/AGENTS.md": [.claude, .codex]
        ])
    }

    @Test func countsALinkedFileOnce() throws {
        try write("shared", to: ".claude/CLAUDE.md")
        try link(".codex/AGENTS.md", to: ".claude/CLAUDE.md")
        #expect(agents() == ["~/.claude/CLAUDE.md": [.claude, .codex]])
    }

    @Test func codexStartsAtTheRepositoryAndPrefersOverrides() throws {
        try write("above", to: "Work/AGENTS.md")
        try write("top", to: "Work/repo/AGENTS.md")
        try write("", to: "Work/repo/app/AGENTS.override.md")
        try write("app", to: "Work/repo/app/AGENTS.md")
        try write("override", to: "Work/repo/web/AGENTS.override.md")
        try write("web", to: "Work/repo/web/AGENTS.md")
        try write("x", to: "Work/repo/.git/HEAD")
        try useProjects(claude: [], codex: ["Work/repo/app", "Work/repo/web"])
        let codex = agents().filter { $0.value.contains(.codex) }.keys.sorted()
        #expect(codex == ["~/Work/repo/AGENTS.md", "~/Work/repo/app/AGENTS.md", "~/Work/repo/web/AGENTS.override.md"])
    }

    @Test func leavesOutEmptyFilesCopiesAndPlacesOutsideHome() throws {
        try write(" \n", to: ".claude/CLAUDE.md")
        try write("copy", to: "app/.claude/worktrees/one/CLAUDE.md")
        try useProjects(claude: ["app/.claude/worktrees/one", "../../../../../../../../etc"], codex: [])
        #expect(agents().isEmpty)
    }

    // MARK: Helpers

    private func scan() -> ScanResult { MacScanner(home: home, applications: [], programFolders: []).scan() }
    private func agents() -> [String: Set<AITool>] { Dictionary(uniqueKeysWithValues: scan().ruleFiles.map { ($0.path, $0.agents) }) }

    private func write(_ text: String, to path: String) throws {
        let url = home.appending(path: path)
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try Data(text.utf8).write(to: url)
    }

    private func link(_ path: String, to target: String) throws {
        let url = home.appending(path: path)
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try FileManager.default.createSymbolicLink(at: url, withDestinationURL: home.appending(path: target))
    }

    private func useProjects(claude: [String], codex: [String]) throws {
        let settings = ["projects": Dictionary(uniqueKeysWithValues: claude.map { (home.path + "/" + $0, [String: String]()) })]
        try write(String(decoding: JSONSerialization.data(withJSONObject: settings), as: UTF8.self), to: ".claude.json")
        try write(codex.map { "[projects.\"\(home.path)/\($0)\"]\ntrust_level = \"trusted\"\n" }.joined(separator: "\n"), to: ".codex/config.toml")
    }
}
