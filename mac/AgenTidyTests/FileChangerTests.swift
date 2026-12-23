import Foundation
import Testing

struct FileChangerTests {
    private let home = TemporaryHome()
    private var changer: FileChanger { FileChanger(home: home.url) }

    @Test func changesAFileAndPutsItBack() throws {
        let original = "\u{FEFF}# Rules\r\nUse tabs.\r\nBe brief.\r\n\r\nLast line without an ending"
        try home.write(original, to: "a.md")
        try FileManager.default.setAttributes([.posixPermissions: 0o640], ofItemAtPath: home["a.md"].path)
        let change = try changer.apply([edit("a.md", line: 2, ["Use tabs."], ["Use spaces.", "Two of them."])], title: "Spaces", findingID: "x")
        #expect(try bytes("a.md") == Data("\u{FEFF}# Rules\r\nUse spaces.\r\nTwo of them.\r\nBe brief.\r\n\r\nLast line without an ending".utf8))
        #expect(try permissions("a.md") == 0o640)

        // A new start of the app only knows what is on disk.
        let saved = changer.load()
        #expect(saved.count == 1 && saved.first?.steps == change.steps && saved.first?.isUndone == false)
        #expect(try changer.undo(try #require(saved.first)).isUndone)
        #expect(try bytes("a.md") == Data(original.utf8))
        #expect(try permissions("a.md") == 0o640)
        #expect(changer.load().map(\.isUndone) == [true])
    }

    @Test func keepsCopiesPrivate() throws {
        try home.write("one\n", to: "a.md")
        let change = try changer.apply([edit("a.md", line: 1, ["one"], ["two"])], title: "", findingID: "")
        let folder = changer.folder.appending(path: change.id.uuidString)
        #expect(try permissions(folder) == 0o700)
        #expect(try permissions(folder.appending(path: "1-a.md")) == 0o600)
        #expect(try String(contentsOf: folder.appending(path: "1-a.md"), encoding: .utf8) == "one\n")
    }

    @Test func leavesAFileAloneThatHasOtherWords() throws {
        try home.write("a\nb\nc\n", to: "a.md")
        let action = edit("a.md", line: 2, ["b"], ["B"])
        try home.write("a\nb!\nc\n", to: "a.md")
        #expect(throws: ChangeProblem.fileChanged(home["a.md"])) { try changer.apply([action], title: "", findingID: "") }
        #expect(home.text("a.md") == "a\nb!\nc\n")
        #expect(changer.load().isEmpty)
    }

    @Test func findsLinesThatMoved() throws {
        try home.write("a\nsame\nb\nsame\nc\n", to: "a.md")
        let action = edit("a.md", line: 4, ["same"], ["changed"])
        try home.write("new\nnew\na\nsame\nb\nsame\nc\n", to: "a.md")
        _ = try changer.apply([action], title: "", findingID: "")
        #expect(home.text("a.md") == "new\nnew\na\nsame\nb\nchanged\nc\n")
    }

    @Test func doesNotGuessBetweenTwoPlaces() throws {
        let block = "x\nsame\ny\nz\nw\n"
        try home.write(block, to: "a.md")
        let action = edit("a.md", line: 2, ["same"], ["changed"])
        try home.write("1\n2\n3\n" + block + block, to: "a.md")
        #expect(throws: ChangeProblem.self) { try changer.apply([action], title: "", findingID: "") }
    }

    @Test func changesEveryFileOrNone() throws {
        try home.write("a\n", to: "a.md")
        try home.write("b\n", to: "locked/b.md")
        let actions = [edit("a.md", line: 1, ["a"], ["A"]), edit("locked/b.md", line: 1, ["b"], ["B"])]
        // The second file can be written to, but not replaced.
        try FileManager.default.setAttributes([.posixPermissions: 0o500], ofItemAtPath: home["locked"].path)
        defer { try? FileManager.default.setAttributes([.posixPermissions: 0o700], ofItemAtPath: home["locked"].path) }
        #expect(throws: ChangeProblem.notWritable(home["locked/b.md"])) { try changer.apply(actions, title: "", findingID: "") }
        #expect(home.text("a.md") == "a\n" && home.text("locked/b.md") == "b\n")
        #expect(changer.load().isEmpty)
    }

    @Test func undoKeepsWhatWasWrittenSince() throws {
        try home.write("a\nb\nc\nd\n", to: "a.md")
        let change = try changer.apply([edit("a.md", line: 2, ["b"], [])], title: "", findingID: "")
        try home.write("a\nc\nd\nmine\n", to: "a.md")
        _ = try changer.undo(change)
        #expect(home.text("a.md") == "a\nb\nc\nd\nmine\n")
    }

    @Test func undoStopsWhenTheSameLinesChanged() throws {
        try home.write("a\nb\nc\n", to: "a.md")
        let change = try changer.apply([edit("a.md", line: 2, ["b"], ["B"])], title: "", findingID: "")
        try home.write("a\nmine\nc\n", to: "a.md")
        #expect(throws: ChangeProblem.self) { try changer.undo(change) }
        #expect(home.text("a.md") == "a\nmine\nc\n")
        #expect(changer.load().map(\.isUndone) == [false])
    }

    @Test func undoesTwoChangesInAnyOrder() throws {
        let original = "a\nb\nc\nd\ne\nf\n"
        try home.write(original, to: "a.md")
        let first = try changer.apply([edit("a.md", line: 2, ["b"], [])], title: "", findingID: "")
        let second = try changer.apply([edit("a.md", line: 4, ["e"], ["E", "EE"])], title: "", findingID: "")
        #expect(home.text("a.md") == "a\nc\nd\nE\nEE\nf\n")
        _ = try changer.undo(first)
        _ = try changer.undo(second)
        #expect(home.text("a.md") == original)
    }

    @Test func addsAndRemovesLinksAndFiles() throws {
        try home.write("x", to: "old/skill/SKILL.md")
        try FileManager.default.createSymbolicLink(atPath: home["dead"].path, withDestinationPath: "nowhere")
        let change = try changer.apply([
            .addLink(home["new/skill"], to: home["old/skill"].path), .removeLink(home["dead"], to: "nowhere"), .create(home["made/b.txt"], "b\n")
        ], title: "", findingID: "")
        #expect(home.text("new/skill/SKILL.md") == "x" && home.text("made/b.txt") == "b\n")
        #expect(throws: (any Error).self) { try FileManager.default.destinationOfSymbolicLink(atPath: home["dead"].path) }

        _ = try changer.undo(change)
        #expect(!FileManager.default.fileExists(atPath: home["new/skill"].path) && home.text("made/b.txt") == nil)
        #expect(try FileManager.default.destinationOfSymbolicLink(atPath: home["dead"].path) == "nowhere")
        #expect(home.text("old/skill/SKILL.md") == "x")
    }

    @Test func neverReplacesSomethingNew() throws {
        try home.write("mine", to: "a.txt")
        #expect(throws: ChangeProblem.self) { try changer.apply([.create(home["a.txt"], "b")], title: "", findingID: "") }
        #expect(throws: ChangeProblem.self) { try changer.apply([.addLink(home["a.txt"], to: "b")], title: "", findingID: "") }
        #expect(throws: ChangeProblem.self) { try changer.apply([.removeLink(home["a.txt"], to: "b")], title: "", findingID: "") }
        #expect(home.text("a.txt") == "mine")
    }

    @Test func neverBreaksASettingsFile() throws {
        try home.write("{\n  \"a\": 1,\n  \"b\": 2\n}\n", to: "s.json")
        #expect(throws: ChangeProblem.self) { try changer.apply([edit("s.json", line: 3, ["  \"b\": 2"], [])], title: "", findingID: "") }
        #expect(home.text("s.json") == "{\n  \"a\": 1,\n  \"b\": 2\n}\n")
    }

    // MARK: Helpers

    @Test func setsAFolderAsideAndBringsItBack() throws {
        try home.write("old", to: ".claude/skills/x/SKILL.md")
        try home.write("more", to: ".claude/skills/x/docs/a.md")
        let before = try home.contents()
        let change = try changer.apply([.setAside(home[".claude/skills/x"])], title: "", findingID: "")
        #expect(home.children(".claude/skills") == [])
        _ = try changer.undo(change)
        #expect(try home.contents() == before)
    }

    @Test func putsAnotherFolderInThePlaceOfOne() throws {
        try home.write("old", to: ".claude/skills/x/SKILL.md")
        try home.write("more", to: ".claude/skills/x/docs/a.md")
        let before = try home.contents(), folder = home[".claude/skills/x"]
        let change = try changer.apply([
            .setAside(folder),
            .createFile(folder.appending(path: "SKILL.md"), Data("new".utf8), isExecutable: false),
            .createFile(folder.appending(path: "bin/run.sh"), Data("echo".utf8), isExecutable: true)
        ], title: "", findingID: "")
        #expect(home.text(".claude/skills/x/SKILL.md") == "new" && home.children(".claude/skills/x") == ["SKILL.md", "bin"])
        #expect(try permissions(".claude/skills/x/bin/run.sh") == 0o700)

        // Something of the user's own in there is never lost.
        try home.write("mine", to: ".claude/skills/x/mine.md")
        #expect(throws: ChangeProblem.self) { try changer.undo(change) }
        #expect(home.text(".claude/skills/x/mine.md") == "mine")
        try FileManager.default.removeItem(at: home[".claude/skills/x/mine.md"])
        _ = try changer.undo(change)
        #expect(try home.contents() == before)
    }

    @Test func replacesAWholeFileAndTakesItBack() throws {
        try home.write("mine", to: "real.md")
        try home.link("linked.md", to: "real.md")
        let change = try changer.apply([.replaceFile(home["linked.md"], Data("theirs".utf8))], title: "", findingID: "")
        // The link stays a link.
        #expect(home.text("real.md") == "theirs" && home.text("linked.md") == "theirs")
        #expect((try? FileManager.default.destinationOfSymbolicLink(atPath: home["linked.md"].path)) != nil)
        _ = try changer.undo(change)
        #expect(home.text("real.md") == "mine")
    }

    @Test func leavesNoEmptyFoldersBehind() throws {
        try home.write("x", to: "a.md")
        let before = try home.contents()
        let change = try changer.apply([.create(home[".codex/deep/AGENTS.md"], "x")], title: "", findingID: "")
        _ = try changer.undo(change)
        #expect(try home.contents() == before && !home.children(".").contains(".codex"))
    }

    @Test func putsEverythingBackWhenOnePartFails() throws {
        try home.write("old", to: ".claude/skills/x/SKILL.md")
        try home.write("file", to: "blocked")
        let before = try home.contents()
        #expect(throws: ChangeProblem.self) {
            try changer.apply([.setAside(home[".claude/skills/x"]), .create(home["blocked/inside.md"], "x")], title: "", findingID: "")
        }
        #expect(try home.contents() == before)
        #expect(changer.load().isEmpty)
    }

    private func edit(_ path: String, line: Int, _ removed: [String], _ added: [String]) -> FileAction {
        .edit(home[path], [LineEdit(line: line, removed: removed, added: added, in: TextFile(home[path]).map { TextLines($0.text).lines } ?? [])])
    }

    private func bytes(_ path: String) throws -> Data { try Data(contentsOf: home[path]) }

    private func permissions(_ path: String) throws -> Int { try permissions(home[path]) }
    private func permissions(_ url: URL) throws -> Int {
        try #require(FileManager.default.attributesOfItem(atPath: url.path)[.posixPermissions] as? Int)
    }
}
