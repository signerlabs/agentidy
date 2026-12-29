import Foundation
import Testing

struct TokenEstimateTests {
    /// The weights were fitted by a script that takes a text apart the same way. These are its answers.
    @Test func takesATextApartLikeTheScriptThatFittedTheWeights() {
        #expect(TokenEstimate.parts(of: "") == [0, 0, 0, 0, 0, 0, 0, 0, 0])
        #expect(TokenEstimate.parts(of: "Reply in Chinese.\nUse pnpm, never npm.\r\n") == [7, 29, 0, 5, 2, 3, 0, 0, 0])
        #expect(TokenEstimate.parts(of: "- Run `swift test` before you say it's done (v6.4, 2x).\n\tKeep it short.") == [14, 44, 3, 13, 1, 10, 0, 0, 0])
        #expect(TokenEstimate.parts(of: "snake_case camelCase HTTPServer2 x\u{0B}y") == [6, 30, 1, 3, 0, 1, 0, 0, 0])
        // A rule in Chinese with its own punctuation, and two words in Latin letters.
        let chinese = "\u{56DE}\u{7B54}\u{7528}\u{4E2D}\u{6587}\u{3002}\u{53D1}\u{5E03}\u{524D}\u{5148}\u{95EE}\u{6211}\u{FF0C}\u{300C}\u{53D1}\u{7248}\u{300D}\u{FF1D}commit + push\u{3002}"
        #expect(TokenEstimate.parts(of: chinese) == [2, 10, 0, 2, 0, 1, 19, 0, 0])
        // Accented letters, a dash, curly quotes, an emoji, Hangul, kana, and a rare Chinese character.
        let mixed = "caf\u{E9} na\u{EF}ve \u{2014} \u{201C}quotes\u{201D} \u{1F600} \u{D55C}\u{AD6D}\u{C5B4} \u{3072}\u{3089}\u{304C}\u{306A} \u{30AB}\u{30BF}\u{30AB}\u{30CA} \u{20000}"
        #expect(TokenEstimate.parts(of: mixed) == [4, 13, 0, 8, 0, 0, 12, 4, 2])
    }

    @Test func tellsLettersOfOtherScriptsFromOtherCharacters() {
        // Two words in Russian, then two in English.
        #expect(TokenEstimate.parts(of: "\u{41F}\u{438}\u{448}\u{438} \u{43A}\u{440}\u{430}\u{442}\u{43A}\u{43E}. Use pnpm.") == [2, 7, 0, 3, 0, 2, 0, 0, 10])
        // Thai, Hindi and Arabic: the marks that go on a letter count like letters.
        let marked = "\u{E2A}\u{E27}\u{E31}\u{E2A}\u{E14}\u{E35} \u{928}\u{92E}\u{938}\u{94D}\u{924}\u{947} \u{645}\u{631}\u{62D}\u{628}\u{627}"
        #expect(TokenEstimate.parts(of: marked) == [0, 0, 0, 2, 0, 0, 0, 0, 17])
        // An accent written apart from its letter, a keycap, a sign with a variation selector, two
        // emoji joined into one, a Hangul letter outside the syllables, and a control character.
        let odd = "e\u{301} 1\u{FE0F}\u{20E3} \u{26A0}\u{FE0F} \u{1F468}\u{200D}\u{1F469} \u{1100} \u{7F}"
        #expect(TokenEstimate.parts(of: odd) == [1, 1, 1, 5, 0, 0, 0, 7, 3])
    }

    /// What the makers' counters said on 2026-12-29 about fifteen of the texts the weights were fitted
    /// to or checked with, next to what each text is made of. The last three were counted for Codex only.
    @Test func comesCloseToWhatTheMakersCount() {
        let samples: [(parts: [Int], codex: Int, gemini: Int?)] = [
            ([37, 209, 2, 34, 0, 14, 0, 0, 0], 57, 58), // The description of a skill.
            ([199, 870, 2, 194, 9, 27, 0, 4, 0], 232, 238), // English prose.
            ([157, 712, 27, 186, 32, 104, 0, 3, 0], 280, 307), // Rules with code blocks.
            ([0, 0, 4, 9, 28, 13, 595, 4, 0], 473, 416), // Chinese.
            ([36, 172, 5, 90, 19, 42, 151, 0, 0], 222, 194), // Chinese and English mixed.
            ([144, 888, 15, 232, 46, 170, 0, 0, 0], 336, 406), // TypeScript.
            ([49, 295, 27, 65, 23, 120, 0, 0, 0], 184, 201), // TOML.
            ([41, 221, 0, 101, 14, 67, 0, 35, 0], 145, 145), // A table with emoji.
            ([134, 580, 26, 139, 7, 45, 0, 50, 11], 248, 259), // Dashes, quotes and accents.
            ([0, 0, 0, 108, 11, 31, 0, 1, 564], 209, 207), // Russian.
            ([132, 730, 0, 108, 11, 28, 0, 2, 26], 202, 205), // German.
            ([68, 317, 6, 67, 12, 45, 0, 0, 0], 116, 121), // Markdown with CRLF line breaks.
            ([0, 0, 0, 15, 9, 6, 0, 0, 511], 213, nil), // Thai.
            ([0, 0, 0, 114, 10, 9, 0, 12, 456], 192, nil), // Hindi.
            ([0, 0, 0, 103, 10, 16, 0, 5, 480], 200, nil) // Arabic.
        ]
        for tool in [AITool.codex, .gemini] {
            let off = samples.compactMap { sample -> Double? in
                guard let count = tool == .codex ? sample.codex : sample.gemini else { return nil }
                return abs(Double(TokenEstimate.tokens(from: sample.parts, for: tool) - count)) / Double(count) * 100
            }
            #expect(off.allSatisfy { $0 < 15 }, "\(tool)")
            #expect(off.reduce(0, +) / Double(off.count) < 7, "\(tool)")
            // The app says an estimate is usually this close.
            #expect(off.count { $0 <= Double(TokenEstimate.margin) } * 5 >= off.count * 4, "\(tool)")
        }
        // Not counted by its maker yet: Claude's models are known to count more than GPT's.
        #expect(!TokenEstimate.isChecked(for: .claude))
        for sample in samples {
            let more = Double(TokenEstimate.tokens(from: sample.parts, for: .claude)) / Double(TokenEstimate.tokens(from: sample.parts, for: .codex))
            #expect((1.3...1.7).contains(more))
        }
    }

    @Test func countsNothingAsNothing() {
        for tool in AITool.allCases {
            #expect(TokenEstimate.tokens(in: "", for: tool) == 0)
            #expect(TokenEstimate.tokens(in: "Reply in Chinese.", for: tool) > 0)
        }
    }
}
