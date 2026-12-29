import Foundation
import Testing

struct ContextLoadTests {
    private let before = [
        ContextLoad(tool: .claude, scope: .always, tokens: 5_694),
        ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 417),
        ContextLoad(tool: .codex, scope: .always, tokens: 1_236)
    ]

    @Test func addsUpWhatAFixChanges() {
        let after = before.applying([
            ContextLoad(tool: .claude, scope: .always, tokens: -2_310),
            ContextLoad(tool: .claude, scope: .always, tokens: -17),
            ContextLoad(tool: .gemini, scope: .whenUsed, tokens: 1_874)
        ])
        #expect(after.map(\.tokens) == [3_367, 417, 1_236, 1_874])
        // What wasn't touched is left out, and each agent's lines stay together.
        let lines = LoadChange.lines(from: before, to: after)
        #expect(lines.map(\.id) == ["claude Every request", "gemini Only when used"])
        #expect(lines.last?.before.tokens == 0)
    }

    @Test func showsWhatIsNoLongerRead() {
        let lines = LoadChange.lines(from: before, to: Array(before.prefix(2)))
        #expect(lines.map(\.after.tokens) == [0])
        #expect(lines.first?.before.tokens == 1_236)
    }

    @Test func callsASmallChangeAboutTheSame() {
        // One rule swapped for another of the same length: nobody would notice seven tokens.
        let effect = ContextEffect(changes: [
            ContextLoad(tool: .claude, scope: .always, tokens: 7),
            ContextLoad(tool: .codex, scope: .always, tokens: -2),
            ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 41)
        ])
        #expect(effect.noticeable.map(\.tokens) == [41])
        // Every request counts what one agent reads anywhere and in a project together.
        #expect(effect.everyRequest.map(\.tokens) == [48])
        #expect(LoadChange.lines(from: before, to: before.applying(effect.changes)).map(\.id) == ["claude In newsletter"])
    }

    @Test func countsARequestInOneProjectAtATime() {
        // The same line in three projects. No request reads it three times.
        let line = ContextEffect(changes: ["shop", "blog", "newsletter"].map { ContextLoad(tool: .claude, scope: .project($0), tokens: 5) })
        #expect(line.everyRequest.isEmpty)
        #expect(line.sameSize == "What your agents read stays about the same size.")
        // Where projects differ, it is the one that changes most. What is always read counts in all of them.
        let effect = ContextEffect(changes: [
            ContextLoad(tool: .codex, scope: .project("shop"), tokens: 40),
            ContextLoad(tool: .claude, scope: .always, tokens: 20),
            ContextLoad(tool: .claude, scope: .project("shop"), tokens: -320),
            ContextLoad(tool: .claude, scope: .project("blog"), tokens: 30),
            ContextLoad(tool: .gemini, scope: .whenUsed, tokens: 900)
        ])
        #expect(effect.everyRequest.map(\.id) == ["codex Every request", "claude Every request"])
        #expect(effect.everyRequest.map(\.tokens) == [40, -300])
        #expect(effect.sameSize == nil)
        // A project that takes back what is added everywhere: the others still read more.
        let moved = ContextEffect(changes: [ContextLoad(tool: .claude, scope: .always, tokens: 60), ContextLoad(tool: .claude, scope: .project("shop"), tokens: -60)])
        #expect(moved.everyRequest.map(\.tokens) == [60])
        #expect(ContextEffect().sameSize == "Nothing your agents read changes size.")
    }

    @Test func marksAnEstimateAndKeepsItsDigits() {
        let load = ContextLoad(tool: .codex, scope: .always, tokens: 1_236)
        #expect(load.text == "1,236")
        #expect(load.estimated.text == "~1,236")
        #expect(ContextLoad(tool: .codex, scope: .always, tokens: -2_352).estimated.signedText == "~−2,352")
        #expect(ContextLoad(tool: .codex, scope: .always, tokens: 96).estimated.signedText == "~+96")
        #expect(ContextLoad(tool: .codex, scope: .always, tokens: 0).estimated.text == "0")
        // Two tokens fewer are no line in the picture, and forty are one. Rounded to two digits, the
        // first would look like a hundred and the second like none.
        let loads = [ContextLoad(tool: .codex, scope: .always, tokens: 5_651)].map(\.estimated)
        #expect(LoadChange.lines(from: loads, to: loads.applying([ContextLoad(tool: .codex, scope: .always, tokens: -2)])).isEmpty)
        #expect(LoadChange.lines(from: loads, to: loads.applying([ContextLoad(tool: .codex, scope: .always, tokens: -40)])).map(\.after.text) == ["~5,611"])
    }

    @Test func showsTheLargestOfManyLines() {
        let loads = (1...10).map { ContextLoad(tool: .claude, scope: .project("p\($0 + 10)"), tokens: $0 == 3 ? 500 : $0 * 20) }
        let lines = LoadChange.lines(from: [], to: loads)
        // Without the two smallest, and still in order.
        #expect(LoadChange.largest(of: lines).map(\.after.tokens) == [500, 80, 100, 120, 140, 160, 180, 200])
        #expect(LoadChange.largest(of: Array(lines.prefix(8))) == Array(lines.prefix(8)))
    }

    @Test func savesAnEffectWithTheRecordOfAChange() throws {
        let effect = ContextEffect(changes: [
            ContextLoad(tool: .claude, scope: .always, tokens: -34, isEstimate: true),
            ContextLoad(tool: .codex, scope: .project("shop"), tokens: 120, isEstimate: true),
            ContextLoad(tool: .gemini, scope: .whenUsed, tokens: 7)
        ], gain: "Codex starts reading AGENTS.md in shop.")
        let saved = try JSONEncoder().encode(effect)
        #expect(try JSONDecoder().decode(ContextEffect.self, from: saved) == effect)
        #expect(String(decoding: saved, as: UTF8.self).contains(#""scope":"project""#))
        // A record from before effects were noted.
        let old = #"{"id":"6F9619FF-8B86-D011-B42D-00C04FC964FF","date":0,"title":"Fixed","findingID":"repeat","steps":[],"isUndone":false}"#
        let change = try JSONDecoder().decode(SavedChange.self, from: Data(old.utf8))
        #expect(change.effect == nil && change.planned == nil && !change.isUndone)
    }

    @Test func joinsTheFixesMadeTogether() throws {
        let effects = [
            ContextEffect(changes: [ContextLoad(tool: .claude, scope: .always, tokens: 7), ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 41)], gain: "One."),
            ContextEffect(changes: [ContextLoad(tool: .claude, scope: .always, tokens: -7), ContextLoad(tool: .claude, scope: .whenUsed, tokens: 386)], gain: "Two.", note: "A note.")
        ]
        let joined = try #require(ContextEffect.joining(effects))
        #expect(joined.changes.map(\.tokens) == [0, 41, 386])
        #expect(joined.gain == "One. Two.")
        #expect(joined.note == "A note.")
        // What is read only when used isn't part of every request, and nothing is said about no change.
        #expect(joined.everyRequest.map(\.tokens) == [41])
        #expect(ContextEffect.joining([]) == nil)
    }
}
