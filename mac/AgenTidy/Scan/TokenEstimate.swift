import Foundation

/// Estimates how many tokens a text is to an agent's models. Nothing leaves this Mac for it.
///
/// A count follows closely from what a text is made of: so many words, letters, digits, spaces, line
/// breaks, punctuation marks, CJK characters, other characters, and letters of other scripts. How much
/// each of these weighs was fitted on 2026-12-29 to what the makers' own counters say about 124 sample
/// texts: rules, skill descriptions, code and settings files, in English and Chinese. Nine in ten of
/// them are estimated to within 10% of the count, and the average is 4.5% off. Several files added up
/// come closer, and a small difference between two counts comes less close.
///
/// Where it is further off: text in other scripts, like Cyrillic, Greek, Arabic or Thai, is within
/// about 20%. Vietnamese comes out a third too high and Polish a quarter too low. Tables of numbers and
/// JSON on one line come out up to 40% too high, Japanese and Korean up to 25% too high for Gemini.
nonisolated enum TokenEstimate {
    /// In the order of `parts(of:)`.
    private static let weights: [AITool: [Double]] = [
        // Not measured yet. These follow from the counts for Codex and from how much more Claude's
        // models since Opus 4.7 were found to count than GPT's: 1.4 times for English and Chinese, up to
        // 1.7 times for code (playcode.io/blog/real-price-of-frontier-models, as of 2026-09-02).
        .claude: [0.7496, 0.1101, 1.3790, 0.2288, 0.5607, 1.1742, 1.0834, 1.3814, 0.4623],
        // Counted by gpt-6.2-sol. The models from GPT-5.1 to GPT-6.3 all count alike.
        .codex: [0.6712, 0.0719, 0.9641, 0.1024, 0.3603, 0.6514, 0.7652, 1.0762, 0.3462],
        // Counted by Gemini 4 and by Gemini 3.x, which are a few percent apart. One set serves both.
        // The last weight rests on little: four texts, and only one of them not in Latin letters.
        .gemini: [0.5547, 0.0847, 1.4384, 0.1437, 0.8996, 0.7226, 0.6619, 0.8066, 0.2847]
    ]

    /// How far off an estimate usually is at most, in percent of what the maker of the model counts.
    static let margin = 10

    /// False for an agent whose weights are derived from another maker's counts, not fitted to its own.
    static func isChecked(for tool: AITool) -> Bool { tool != .claude }

    static func tokens(in text: String, for tool: AITool) -> Int { tokens(from: parts(of: text), for: tool) }

    /// The same from what a text is made of, as `parts(of:)` gives it.
    static func tokens(from parts: [Int], for tool: AITool) -> Int {
        Int(zip(parts, weights[tool] ?? []).reduce(0) { $0 + Double($1.0) * $1.1 }.rounded())
    }

    /// How many words, letters, digits, spaces, line breaks, punctuation marks, CJK characters, other
    /// characters, and letters of other scripts there are. A word is a run of the letters A to Z.
    static func parts(of text: String) -> [Int] {
        var words = 0, letters = 0, digits = 0, spaces = 0, breaks = 0, marks = 0, cjk = 0, others = 0, otherLetters = 0, isInWord = false
        for scalar in text.unicodeScalars {
            var isLetter = false
            switch scalar.value {
            case 65...90, 97...122:
                isLetter = true
                letters += 1
                if !isInWord { words += 1 }
            case 48...57: digits += 1
            case 32, 9: spaces += 1
            case 10: breaks += 1
            // Part of a line break that is counted already.
            case 13: break
            case 33...126: marks += 1
            // Kana, Chinese characters, Hangul, and the punctuation and wide forms used with them.
            case 0x3040...0x30FF, 0x3400...0x4DBF, 0x4E00...0x9FFF, 0xAC00...0xD7AF, 0xF900...0xFAFF, 0x3000...0x303F, 0xFF00...0xFFEF, 0x20000...0x2FA1F: cjk += 1
            // These only say how the character before them is drawn.
            case 0xFE00...0xFE0F, 0xE0100...0xE01EF: others += 1
            case 127...:
                switch scalar.properties.generalCategory {
                // A letter of another script, or a mark that goes on one.
                case .uppercaseLetter, .lowercaseLetter, .titlecaseLetter, .modifierLetter, .otherLetter, .nonspacingMark, .spacingMark, .enclosingMark: otherLetters += 1
                default: others += 1
                }
            default: break
            }
            isInWord = isLetter
        }
        return [words, letters, digits, spaces, breaks, marks, cjk, others, otherLetters]
    }
}
