import Foundation
import Testing

/// Splitting a setup, edits of a few words, and what the review does with what was found. The cases are those of AgenTidy's server.
struct CheckPartTests {
    // MARK: Parts

    private func file(_ path: String, _ content: String = String(repeating: "x", count: 9_000)) -> RuleFile {
        RuleFile(path: path, url: URL(filePath: "/x"), agents: [.claude], content: content)
    }

    private func shown(_ files: [RuleFile]) -> [[[String]]] {
        CheckInput(files: files, skills: [], servers: []).parts.map { [$0.files.prefix($0.shared).map(\.path), $0.files.dropFirst($0.shared).map(\.path)] }
    }

    @Test func asksOnceAboutASmallSetup() {
        #expect(shown([file("~/.claude/CLAUDE.md", "a"), file("~/a/CLAUDE.md", "b")]) == [[[], ["~/.claude/CLAUDE.md", "~/a/CLAUDE.md"]]])
    }

    @Test func putsEveryFileNextToTheOnesReadWithIt() {
        let me = "~/.claude/CLAUDE.md", work = "~/work/CLAUDE.md", rule = "~/work/.claude/rules/a.md", shop = "~/work/shop/CLAUDE.md", blog = "~/work/blog/CLAUDE.md", notes = "~/workshop/CLAUDE.md"
        #expect(shown([me, work, rule, shop, blog, notes].map { file($0) }) == [
            [[], [me]],
            // Both are about the same folder, so they stay together although they are too much for one part.
            [[me], [work, rule]],
            [[me, work, rule], [blog]],
            [[me, work, rule], [shop]],
            // Not a folder in ~/work, only one that starts with the same letters.
            [[me], [notes]]
        ])
    }

    @Test func checksSmallProjectsTogether() {
        let me = "~/.codex/AGENTS.md", small = String(repeating: "x", count: 6_000)
        #expect(shown([file(me)] + ["a", "b", "c"].map { file("~/\($0)/AGENTS.md", small) }) == [[[], [me]], [[me], ["~/a/AGENTS.md", "~/b/AGENTS.md"]], [[me], ["~/c/AGENTS.md"]]])
    }

    @Test func marksWhatIsOnlyThereToCompareWith() {
        let message = CheckInput(files: [file("~/.claude/CLAUDE.md"), file("~/a/CLAUDE.md")], skills: [], servers: []).parts[1].message(marker: "M")
        #expect(message.contains("path=\"~/.claude/CLAUDE.md\" read_by=\"Claude Code\" lines=\"1\" shared=\"yes\">"))
        #expect(message.contains("path=\"~/a/CLAUDE.md\" read_by=\"Claude Code\" lines=\"1\">"))
    }

    // MARK: Edits of a few words

    private func change(line: Int = 2, _ edits: (find: String, replace: String)...) -> [[String]]? {
        let part = CheckPart(files: [.init(path: "~/a/CLAUDE.md", agents: [.claude], content: "# A\n- Port 5173, wait 8 seconds, then retry. Port 80 is taken.\n- Ask first.\n")])
        let fix = CheckReview.Answer.Verdict.Fix(title: "Fix", changes: edits.map { .init(file: 1, line: line, find: $0.find, replace: $0.replace) })
        return AnswerChecker(part, statements: []).check(fix, kind: "unclear")?.changes.map(\.added)
    }

    @Test func changesAFewWordsOfALine() {
        #expect(change(("5173", "5273")) == [["- Port 5273, wait 8 seconds, then retry. Port 80 is taken."]])
        #expect(change(("8 seconds", "5 seconds"), ("5173", "52730")) == [["- Port 52730, wait 5 seconds, then retry. Port 80 is taken."]])
        #expect(change(("wait 8 seconds", ""), ("8 seconds", "5 seconds")) == nil)
        // There twice, or not at all.
        #expect(change(("Port", "Socket")) == nil)
        #expect(change(("9 seconds", "")) == nil)
        // Only the bullet would be left.
        #expect(change(line: 3, ("Ask first.", "")) == [[]])
    }

    // MARK: The review

    private let part = CheckPart(files: [
        .init(path: "~/CLAUDE.md", agents: [.claude], content: "See below.\n"), .init(path: "~/a/CLAUDE.md", agents: [.claude], content: "one\ntwo\nthree\n"),
        .init(path: "~/b/CLAUDE.md", agents: [.claude], content: "one\n")
    ])

    private func problem(_ title: String, _ path: String, _ line: Int, kind: String = "conflict", added: [String] = []) -> CheckAnswer.Problem {
        .init(id: "", kind: kind, asset: "rules", title: title, why: "", agents: ["claude"], source: nil, evidence: [.init(path: path, line: line, quote: title)],
              options: [.init(id: "", title: title, changes: [.init(path: path, line: line, removed: [title], added: added)], setAside: [], turnOff: [])])
    }

    private func review(_ problems: [CheckAnswer.Problem], _ verdicts: String...) throws -> [CheckAnswer.Problem] {
        let all = verdicts.enumerated().map { index, more in
            let given = Dictionary(uniqueKeysWithValues: more.split(separator: ";").map { ($0.split(separator: "=")[0], $0.split(separator: "=", maxSplits: 1)[1]) })
            return "{\"finding\":\(index + 1),\"leave_out\":\(given["leave_out"] ?? "null"),\"same_as\":\(given["same_as"] ?? "null"),\"options\":\(given["options"] ?? "[1]"),\"fix\":\(given["fix"] ?? "null"),\"worth\":\(given["worth"] ?? "2")}"
        }
        let answer = try JSONDecoder().decode(CheckReview.Answer.self, from: Data("{\"verdicts\":[\(all.joined(separator: ","))]}".utf8))
        return CheckReview.gather([CheckReview(problems: problems, part: part, statements: []).apply(answer)])
    }

    @Test func showsTheMostUsefulFirst() throws {
        let found = [problem("one", "~/a/CLAUDE.md", 1, kind: "duplicate"), problem("two", "~/a/CLAUDE.md", 2), problem("three", "~/a/CLAUDE.md", 3), problem("one", "~/b/CLAUDE.md", 1)]
        let shown = try review(found, "", "", "worth=3", "leave_out=\"settled\"")
        #expect(shown.map(\.title) == ["three", "two", "one"] && shown.map(\.id) == ["ai-1", "ai-2", "ai-3"])
        // Two fixes for one line cannot both be made.
        #expect(try review([found[1], problem("also two", "~/a/CLAUDE.md", 2), found[2]], "", "worth=3", "").map(\.title) == ["also two", "three"])
    }

    @Test func takesABetterFixWhenItIsProven() throws {
        func better(_ find: String) throws -> [CheckAnswer.Problem] {
            try review([problem("two", "~/a/CLAUDE.md", 2)], "options=[];fix={\"title\":\"Better\",\"changes\":[{\"file\":2,\"line\":2,\"find\":\"\(find)\",\"replace\":\"2\"}]}")
        }
        #expect(try better("two").first?.options.map(\.title) == ["Better"])
        #expect(try better("made up").isEmpty)
    }

    @Test func makesOneOfTheSameIssueInSeveralPlaces() throws {
        let joined = try review([problem("one", "~/a/CLAUDE.md", 1), problem("one", "~/b/CLAUDE.md", 1)], "", "same_as=1")
        #expect(joined.count == 1 && joined[0].options[0].changes.map(\.path) == ["~/a/CLAUDE.md", "~/b/CLAUDE.md"])

        // The same words get the same new words.
        func pointer(_ path: String, _ start: String, _ added: String) -> CheckAnswer.Problem { problem("\(start) (how: see \"Overview\" in the workspace file)", path, 1, added: [added]) }
        let fixed = try review([pointer("~/a/CLAUDE.md", "Shop", "Shop (how: see \"Overview\" in notes.md)"), pointer("~/b/CLAUDE.md", "Blog", "Blog")], "", "same_as=1")
        #expect(fixed[0].options[0].changes.map(\.added) == [["Shop (how: see \"Overview\" in notes.md)"], ["Blog (how: see \"Overview\" in notes.md)"]])
    }

    @Test func joinsADeadPointerThatPartsHaveInCommon() {
        func pointing(_ path: String, _ kind: String) -> [CheckReview.Passed] {
            var one = problem("one", path, 1, kind: kind)
            one.evidence.append(.init(path: "~/CLAUDE.md", line: 1, quote: "See below."))
            return [.init(problem: one, worth: 2)]
        }
        let joined = CheckReview.gather([pointing("~/a/CLAUDE.md", "unclear"), pointing("~/b/CLAUDE.md", "unclear")])
        #expect(joined.count == 1 && joined[0].evidence.count == 3 && joined[0].options[0].changes.count == 2)
        #expect(CheckReview.gather([pointing("~/a/CLAUDE.md", "conflict"), pointing("~/b/CLAUDE.md", "conflict")]).count == 2)
    }

    @Test func fillsAShortListWithTidyingUp() {
        func passed(_ worth: Int, _ count: Int) -> [CheckReview.Passed] { (0..<count).map { .init(problem: problem("\(worth)", "~/\(worth)/\($0)", 1), worth: worth) } }
        #expect(CheckReview.gather([passed(1, 12), passed(2, 2)]).map(\.title) == ["2", "2"] + Array(repeating: "1", count: 8))
        #expect(CheckReview.gather([passed(1, 9), passed(3, 20)]).map(\.title) == Array(repeating: "3", count: 15))
    }
}
