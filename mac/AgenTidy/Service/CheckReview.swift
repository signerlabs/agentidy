import Foundation

/// The second question of a check: a verdict on everything that was found, so that what does not hold
/// is left out and a bad fix gets a better one. AgenTidy's server does the same for its own checks.
nonisolated struct CheckReview {
    typealias Problem = CheckAnswer.Problem

    /// What an AI answers.
    struct Answer: Decodable {
        struct Verdict: Decodable {
            struct Fix: Decodable {
                let title: String
                let changes: [RawAnswer.Problem.Change]
            }

            let finding: Int
            /// Why not to show it.
            let leaveOut: String?
            /// The number of an earlier finding about the same issue.
            let sameAs: Int?
            /// The numbers of the sound options, the best one first.
            let options: [Int]
            let fix: Fix?
            let worth: Int

            private enum CodingKeys: String, CodingKey {
                case finding, options, fix, worth
                case leaveOut = "leave_out", sameAs = "same_as"
            }
        }

        let verdicts: [Verdict]
    }

    /// A finding that passed, and how much it matters: 1 is only tidying up.
    struct Passed: Sendable {
        var problem: Problem
        var worth: Int
    }

    let problems: [Problem]
    let part: CheckPart
    let statements: [Guidance.Statement]

    // MARK: Asking

    /// The findings with their edits as they would be made, then every file and skill they touch.
    func message(marker: String = UUID().uuidString) -> String {
        let shown = problems.enumerated().map { index, problem in
            var lines = ["<finding \(marker) number=\"\(index + 1)\" kind=\"\(problem.kind)\">", problem.title, problem.why]
            if let source = problem.source { lines += statements.filter { $0.url == source.url }.map { "Vendor: \($0.says)" } }
            lines += problem.evidence.map { "Quotes \(Self.place($0.path, $0.line)): \($0.quote)" }
            lines += problem.options.enumerated().map { "Option \($0 + 1): \($1.title)\n\(Self.edits($1))" }
            return (lines + ["</finding \(marker)>"]).joined(separator: "\n")
        }
        let touched = Set(problems.flatMap { $0.evidence.map(\.path) + $0.options.flatMap { $0.changes.map(\.path) } })
        // Personal rules hold everywhere, so they may settle anything.
        let documents = (part.files + part.skills).enumerated().filter { touched.contains($1.path) || $1.path.hasPrefix("~/.") }.map { index, document in
            "<file \(marker) number=\"\(index + 1)\" path=\"\(document.path)\" read_by=\"\(document.readers)\">\n\(CheckPart.numbered(TextLines(document.content).lines))\n</file \(marker)>"
        }
        let servers = part.servers.map { "\($0.agent.name), \($0.path): \(CheckInput.line($0))" }
        let others = servers.isEmpty ? [] : ["<servers \(marker)>\n\(servers.joined(separator: "\n"))\n</servers \(marker)>"]
        return (["Review \(problems.count == 1 ? "this finding" : "these \(problems.count) findings")."] + shown + documents + others).joined(separator: "\n\n")
    }

    private static func place(_ path: String, _ line: Int?) -> String { line.map { "\(path):\($0)" } ?? path }

    private static func edits(_ option: Problem.Option) -> String {
        let changes = option.changes.map { change in
            ([place(change.path, change.line)] + change.removed.map { "- \($0)" } + change.added.map { "+ \($0)" }).joined(separator: "\n")
        }
        return (changes + (option.setAside ?? []).map { "takes out \($0)" } + (option.turnOff ?? []).map { "turns off \($0.name) in \($0.path)" }).joined(separator: "\n")
    }

    // MARK: Reading

    /// What is left of the part.
    func apply(_ answer: Answer) -> [Passed] {
        let checker = AnswerChecker(part, statements: statements)
        var groups: [(problems: [Problem], worth: Int)] = []
        // Which group a finding went into, by its number.
        var places: [Int: Int] = [:]
        for verdict in answer.verdicts {
            guard problems.indices.contains(verdict.finding - 1), verdict.leaveOut == nil, places[verdict.finding] == nil else { continue }
            var problem = problems[verdict.finding - 1]
            var kept: [Problem.Option] = []
            for number in verdict.options where problem.options.indices.contains(number - 1) {
                let option = problem.options[number - 1]
                if !kept.contains(where: { $0.id == option.id }) { kept.append(option) }
            }
            if kept.isEmpty, let fix = verdict.fix, let better = checker.check(fix, kind: problem.kind) { kept = [better] }
            guard !kept.isEmpty else { continue }
            problem.options = kept
            if let place = verdict.sameAs.flatMap({ places[$0] }) {
                groups[place].problems.append(problem)
                groups[place].worth = max(groups[place].worth, verdict.worth)
                places[verdict.finding] = place
            } else {
                places[verdict.finding] = groups.count
                groups.append(([problem], verdict.worth))
            }
        }
        return groups.map { Passed(problem: Self.join($0.problems[0], $0.problems.dropFirst()), worth: $0.worth) }
    }

    // MARK: Putting the parts together

    private static let mostShown = 15
    /// Tidying up only fills a short list. It never makes a long one longer.
    private static let mostWithTidying = 10

    /// The most useful first.
    static func gather(_ parts: [[Passed]]) -> [Problem] {
        var all: [Passed] = []
        for passed in parts.joined() {
            // Projects are checked apart, so a dead pointer they have in common is found once for each.
            if passed.problem.kind == "unclear", let same = all.firstIndex(where: { $0.problem.kind == "unclear" && sharesLine($0.problem, passed.problem) }) {
                all[same].problem = join(all[same].problem, [passed.problem])
                all[same].worth = max(all[same].worth, passed.worth)
            } else { all.append(passed) }
        }
        // Of two that matter equally, what misleads comes before what is only written twice.
        let order = all.enumerated().sorted { a, b in
            let (first, second) = ((-a.element.worth, isRepeat(a.element) ? 1 : 0, a.offset), (-b.element.worth, isRepeat(b.element) ? 1 : 0, b.offset))
            return first < second
        }.map(\.element)
        // Fixes are made one after the other, and the second one for a line would no longer find it. It comes up again next time.
        let apart = order.enumerated().filter { index, passed in
            !order[..<index].contains { overlaps($0.problem.options[0], passed.problem.options[0]) }
        }.map(\.element)
        return apart.enumerated().filter { $0 < ($1.worth > 1 ? mostShown : mostWithTidying) }.map(\.element.problem).enumerated().map { index, problem in
            var problem = problem
            problem.id = "ai-\(index + 1)"
            for number in problem.options.indices { problem.options[number].id = "option-\(number + 1)" }
            return problem
        }
    }

    private static func isRepeat(_ passed: Passed) -> Bool { ["duplicate", "overlap"].contains(passed.problem.kind) }

    private static func sharesLine(_ a: Problem, _ b: Problem) -> Bool {
        a.evidence.contains { quote in quote.line != nil && b.evidence.contains { $0.path == quote.path && $0.line == quote.line } }
    }

    private static func overlaps(_ a: Problem.Option, _ b: Problem.Option) -> Bool {
        a.changes.contains { change in b.changes.contains { $0.overlaps(change) } }
    }

    /// The same fix for the same issue in several places becomes one. Where the user has to choose, the first finding stands alone.
    private static func join(_ first: Problem, _ others: some Sequence<Problem>) -> Problem {
        guard first.options.count == 1 else { return first }
        var joined = first
        for other in others {
            guard other.options.count == 1, !overlaps(joined.options[0], other.options[0]) else { continue }
            let fix = other.options[0]
            let done = joined.options[0].changes
            joined.options[0].changes += fix.changes.map { sameWords(done, $0) }
            let setAside = joined.options[0].setAside ?? [], turnOff = joined.options[0].turnOff ?? []
            joined.options[0].setAside = setAside + (fix.setAside ?? []).filter { !setAside.contains($0) }
            joined.options[0].turnOff = turnOff + (fix.turnOff ?? []).filter { !turnOff.contains($0) }
            for quote in other.evidence where !joined.evidence.contains(where: { $0.path == quote.path && $0.line == quote.line }) { joined.evidence.append(quote) }
            joined.agents = AITool.allCases.map(\.rawValue).filter { joined.agents.contains($0) || other.agents.contains($0) }
        }
        return joined
    }

    /// Where the same words stand in another file, they get the same new words, so that a rule does not end up in several versions.
    private static func sameWords(_ done: [Problem.Change], _ change: Problem.Change) -> Problem.Change {
        guard change.removed.count == 1, let line = change.removed.first else { return change }
        for fixed in done where fixed.removed.count == 1 && fixed.added.count == 1 {
            let before = Array(fixed.removed[0]), after = Array(fixed.added[0]), shorter = min(before.count, after.count)
            var start = 0
            while start < shorter, before[start] == after[start] { start += 1 }
            var end = 0
            while end < shorter - start, before[before.count - 1 - end] == after[after.count - 1 - end] { end += 1 }
            // A few words around it, so that they are surely the same.
            let from = max(0, start - 8)
            let old = String(before[from..<(before.count - end)])
            guard old.count >= 12, line.ranges(of: old).count == 1 else { continue }
            var same = change
            same.added = [line.replacing(old, with: String(after[from..<(after.count - end)]))]
            return same
        }
        return change
    }
}
