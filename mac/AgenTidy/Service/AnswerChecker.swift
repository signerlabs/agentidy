import Foundation

/// Keeps only what can be proven against what was sent: every quote and every line to be changed is in the
/// file at the place it names. The rest is thrown away, so a made-up quote never reaches the user.
///
/// AgenTidy's server does the same for its own checks. This is for checks with the user's own key.
nonisolated struct AnswerChecker {
    private typealias Problem = CheckAnswer.Problem

    /// Something that was sent, under the number the AI knows it by.
    private struct Item {
        let asset: AssetKind
        let path: String
        let agents: Set<AITool>
        let lines: [String]
        var server: Problem.ServerName?
    }

    private static let mostFindings = 10
    /// How far off a line number may be before the text counts as not found.
    private static let slack = 3

    private let items: [Item]
    private let statements: [Guidance.Statement]

    init(_ part: CheckPart, statements: [Guidance.Statement]) {
        self.statements = statements
        items = part.files.map { Item(asset: .rules, path: $0.path, agents: $0.agents, lines: TextLines($0.content).lines) }
            + part.skills.map { Item(asset: .skill, path: $0.path, agents: $0.agents, lines: TextLines($0.content).lines) }
            + part.servers.map {
                Item(asset: .mcp, path: $0.path, agents: [$0.agent], lines: [CheckInput.line($0)], server: Problem.ServerName(name: $0.name, agent: $0.agent.rawValue, path: $0.path))
            }
    }

    func check(_ answer: RawAnswer) -> [CheckAnswer.Problem] {
        var problems: [Problem] = []
        for raw in answer.findings where problems.count < Self.mostFindings {
            if let problem = check(raw, number: problems.count + 1) { problems.append(problem) }
        }
        return problems
    }

    private func check(_ raw: RawAnswer.Problem, number: Int) -> CheckAnswer.Problem? {
        guard ["conflict", "unclear", "outdated", "duplicate", "overlap"].contains(raw.kind), !raw.evidence.isEmpty else { return nil }
        var evidence: [Problem.Quote] = [], quoted: [Int] = []
        for quote in raw.evidence {
            guard items.indices.contains(quote.file - 1), let found = find(quote, in: items[quote.file - 1]) else { return nil }
            evidence.append(found)
            quoted.append(quote.file - 1)
        }
        if ["conflict", "duplicate"].contains(raw.kind), evidence.count < 2 { return nil }
        if raw.kind == "overlap", !isOverlap(Set(quoted)) { return nil }

        var options: [Problem.Option] = [], touched = Set(quoted)
        for option in raw.options {
            guard let checked = check(option, kind: raw.kind, quoted: Set(quoted), number: options.count + 1) else { continue }
            options.append(checked)
            touched.formUnion(option.changes.map { $0.file - 1 })
        }
        guard !options.isEmpty else { return nil }

        let involved = touched.map { items[$0].agents }
        let agents = raw.kind == "overlap" ? shared(Set(quoted)) : involved.reduce(Set()) { $0.union($1) }
        let source = statements.first { $0.id == raw.guidance }
        let assets = quoted.map { items[$0].asset }
        return Problem(
            id: "ai-\(number)", kind: raw.kind, asset: assets.max { a, b in assets.count { $0 == a } < assets.count { $0 == b } }?.rawValue,
            title: raw.title.trimmingCharacters(in: .whitespacesAndNewlines), why: raw.why.trimmingCharacters(in: .whitespacesAndNewlines),
            agents: AITool.allCases.filter(agents.contains).map(\.rawValue),
            source: source.map { Problem.Source(title: $0.title, url: $0.url) }, evidence: evidence, options: options
        )
    }

    // MARK: Options

    private func check(_ option: RawAnswer.Problem.Option, kind: String, quoted: Set<Int>, number: Int) -> Problem.Option? {
        guard let changes = changes(option.changes), let removals = removals(option, quoted: quoted), !changes.isEmpty || !removals.isEmpty else { return nil }
        // Only an overlap is a reason to take something out, and what is taken out needs no edit.
        if !removals.isEmpty, kind != "overlap" || changes.contains(where: { change in removals.contains { items[$0].path == change.path } }) { return nil }
        let taken = removals.sorted().map { items[$0] }
        return Problem.Option(
            id: "option-\(number)", title: option.title.trimmingCharacters(in: .whitespacesAndNewlines), changes: changes,
            setAside: taken.filter { $0.server == nil }.map(\.path), turnOff: taken.compactMap(\.server)
        )
    }

    /// A fix the review wrote in place of a bad one. It may only change words.
    func check(_ fix: CheckReview.Answer.Verdict.Fix, kind: String) -> CheckAnswer.Problem.Option? {
        check(RawAnswer.Problem.Option(title: fix.title, changes: fix.changes, setAside: [], turnOff: []), kind: kind, quoted: [], number: 1)
    }

    /// Nil when one of them is not possible, as half of a solution is worse than none.
    private func changes(_ raw: [RawAnswer.Problem.Change]) -> [Problem.Change]? {
        var changes: [Problem.Change] = [], pieces: [Piece] = []
        for change in raw {
            guard items.indices.contains(change.file - 1) else { return nil }
            let item = items[change.file - 1]
            if let found = find(change, in: item) { changes.append(found) } else if let piece = piece(change, in: item) { pieces.append(piece) } else { return nil }
        }
        // One change for all pieces of a line.
        for (place, pieces) in Dictionary(grouping: pieces, by: { Place(path: $0.path, line: $0.line) }).sorted(by: { ($0.key.path, $0.key.line) < ($1.key.path, $1.key.line) }) {
            let old = pieces[0].text
            var new = old, next = old.endIndex
            // From the end, so that the places of the others stay right.
            for piece in pieces.sorted(by: { $0.range.lowerBound > $1.range.lowerBound }) {
                guard piece.range.upperBound <= next else { return nil }
                next = piece.range.lowerBound
                new = String(old[..<next]) + piece.replace + new.dropFirst(old.distance(from: old.startIndex, to: piece.range.upperBound))
            }
            // Without a letter or a digit, only a bullet is left of the rule.
            let added = new.contains(/[\p{L}\p{N}]/) ? TextLines(new.replacing(/\s+$/, with: "")).lines : []
            guard Self.isAllowed([old], added) else { return nil }
            changes.append(Problem.Change(path: place.path, line: place.line, removed: [old], added: added))
        }
        for (index, change) in changes.enumerated() where changes[..<index].contains(where: { $0.overlaps(change) }) { return nil }
        return changes
    }

    /// Nil when that is not backed by the evidence, or would leave an agent without any of the things that do the job.
    private func removals(_ option: RawAnswer.Problem.Option, quoted: Set<Int>) -> Set<Int>? {
        var removals = Set<Int>()
        for (numbers, asset) in [(option.setAside, AssetKind.skill), (option.turnOff, .mcp)] {
            for index in numbers.map({ $0 - 1 }) {
                guard items.indices.contains(index), items[index].asset == asset, quoted.contains(index), !isAmbiguous(items[index]) else { return nil }
                removals.insert(index)
            }
        }
        let kept = quoted.subtracting(removals).reduce(Set<AITool>()) { $0.union(items[$1].agents) }
        return removals.allSatisfy { items[$0].agents.isSubset(of: kept) } ? removals : nil
    }

    /// One file can hold a server of the same name twice, for the user and for a project.
    private func isAmbiguous(_ item: Item) -> Bool { item.server.map { server in items.count { $0.server == server } > 1 } ?? false }

    private func isOverlap(_ quoted: Set<Int>) -> Bool {
        let assets = Set(quoted.map { items[$0].asset })
        return quoted.count >= 2 && assets.count == 1 && assets.first != .rules && !shared(quoted).isEmpty
    }

    private func shared(_ indices: Set<Int>) -> Set<AITool> { indices.reduce(Set(AITool.allCases)) { $0.intersection(items[$1].agents) } }

    // MARK: Finding the words

    private func find(_ quote: RawAnswer.Problem.Quote, in item: Item) -> Problem.Quote? {
        let wanted = Self.lines(of: quote.quote)
        guard let first = wanted.first else { return nil }
        if let server = item.server {
            // The name alone will do. Whatever was quoted, the whole line is shown.
            let part = Self.bare(first)
            return part == server.name || (part.count >= 4 && item.lines[0].contains(part)) ? Problem.Quote(path: item.path, line: nil, quote: item.lines[0]) : nil
        }
        if let index = nearest(quote.line, in: item, where: { Self.stand(wanted, at: $0, in: item.lines) }) {
            return Problem.Quote(path: item.path, line: index + 1, quote: wanted.map(Self.bare).joined(separator: "\n"))
        }
        // Part of a single line is fine for evidence, as nothing is changed by it.
        let part = Self.bare(first)
        guard wanted.count == 1, part.count >= 4 else { return nil }
        return nearest(quote.line, in: item) { item.lines[$0].contains(part) }.map { Problem.Quote(path: item.path, line: $0 + 1, quote: part) }
    }

    private func find(_ change: RawAnswer.Problem.Change, in item: Item) -> Problem.Change? {
        // A server's line is ours, not one in its settings file.
        guard item.server == nil else { return nil }
        let wanted = Self.lines(of: change.find)
        guard !wanted.isEmpty, let start = nearest(change.line, in: item, where: { Self.stand(wanted, at: $0, in: item.lines) }) else { return nil }
        let end = start + wanted.count
        let removed = Array(item.lines[start..<end])
        let new = change.replace.replacing(/\s+$/, with: "")
        let added = new.allSatisfy(\.isWhitespace) ? [] : TextLines(new).lines
        guard Self.isAllowed(removed, added) else { return nil }
        if item.asset == .skill, !Self.isDescription(removed, added, next: end < item.lines.count ? item.lines[end] : nil) { return nil }
        return Problem.Change(path: item.path, line: start + 1, removed: removed, added: added)
    }

    private struct Place: Hashable {
        let path: String
        let line: Int
    }

    /// A few words of a line, and what they become.
    private struct Piece {
        let path: String
        let line: Int
        let text: String
        let range: Range<String.Index>
        let replace: String
    }

    /// The words have to be in the line exactly once, so that it is clear which ones are meant.
    private func piece(_ change: RawAnswer.Problem.Change, in item: Item) -> Piece? {
        guard item.asset == .rules, Self.lines(of: change.find).count == 1 else { return nil }
        let words = change.find.trimmingCharacters(in: .newlines)
        guard let index = nearest(change.line, in: item, where: { item.lines[$0].contains(words) }) else { return nil }
        let ranges = item.lines[index].ranges(of: words)
        guard ranges.count == 1 else { return nil }
        return Piece(path: item.path, line: index + 1, text: item.lines[index], range: ranges[0], replace: change.replace)
    }

    private static func isAllowed(_ removed: [String], _ added: [String]) -> Bool {
        removed != added && !(removed + added).contains { $0.contains(SecretRemover.placeholder) }
    }

    /// The place nearest to `line` where this holds. Nil when none is close, or two are equally near.
    private func nearest(_ line: Int, in item: Item, where holds: (Int) -> Bool) -> Int? {
        for distance in 0...Self.slack {
            let hits = Set([line - 1 - distance, line - 1 + distance]).filter { item.lines.indices.contains($0) && holds($0) }
            if hits.count == 1 { return hits.first }
            if hits.count > 1 { return nil }
        }
        return nil
    }

    private static func stand(_ wanted: [String], at index: Int, in lines: [String]) -> Bool {
        wanted.enumerated().allSatisfy { offset, line in bare(index + offset < lines.count ? lines[index + offset] : "") == bare(line) }
    }

    /// Without the blank lines an AI likes to put around a copied block.
    private static func lines(of text: String) -> [String] {
        let lines = TextLines(text).lines
        guard let first = lines.firstIndex(where: { !bare($0).isEmpty }), let last = lines.lastIndex(where: { !bare($0).isEmpty }) else { return [] }
        return Array(lines[first...last])
    }

    /// Copies may lose the blanks around a line. The words have to match exactly.
    private static func bare(_ line: String) -> String { line.trimmingCharacters(in: .whitespaces) }

    /// An agent does not load a skill whose front matter it cannot read. So an edit may only put one sound
    /// description in the place of the whole old one, continued lines included.
    private static func isDescription(_ removed: [String], _ added: [String], next: String?) -> Bool {
        guard removed[0].hasPrefix("description:"), added.count == 1 else { return false }
        guard removed.dropFirst().allSatisfy({ $0.isEmpty || $0.first?.isWhitespace == true }), next?.contains(/^\s+\S/) != true else { return false }
        // In quotes, or plain without ": " and " #", which mean something else in YAML.
        return added[0].wholeMatch(of: /description: (?:"(?:[^"\\]|\\["\\])+"|'(?:[^']|'')+'|[^\s"'\[\]{}>|*&!%#`@,?:\-](?:(?!: | #).)*[^\s:])/) != nil
    }
}
