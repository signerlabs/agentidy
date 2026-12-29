using System.Globalization;
using System.Text;

namespace AgenTidy.Core;

/// <summary>
/// Estimates how many tokens a text is to an agent's models. Nothing leaves this PC for it.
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
/// </summary>
public static class TokenEstimate
{
    /// <summary>In the order of <see cref="Parts"/>.</summary>
    private static readonly Dictionary<AITool, double[]> weights = new()
    {
        // Not measured yet. These follow from the counts for Codex and from how much more Claude's
        // models since Opus 4.7 were found to count than GPT's: 1.4 times for English and Chinese, up to
        // 1.7 times for code (playcode.io/blog/real-price-of-frontier-models, as of 2026-09-02).
        [AITool.Claude] = [0.7496, 0.1101, 1.3790, 0.2288, 0.5607, 1.1742, 1.0834, 1.3814, 0.4623],
        // Counted by gpt-6.2-sol. The models from GPT-5.1 to GPT-6.3 all count alike.
        [AITool.Codex] = [0.6712, 0.0719, 0.9641, 0.1024, 0.3603, 0.6514, 0.7652, 1.0762, 0.3462],
        // Counted by Gemini 4 and by Gemini 3.x, which are a few percent apart. One set serves both.
        // The last weight rests on little: four texts, and only one of them not in Latin letters.
        [AITool.Gemini] = [0.5547, 0.0847, 1.4384, 0.1437, 0.8996, 0.7226, 0.6619, 0.8066, 0.2847]
    };

    /// <summary>How far off an estimate usually is at most, in percent of what the maker of the model counts.</summary>
    public const int Margin = 10;

    /// <summary>False for an agent whose weights are derived from another maker's counts, not fitted to its own.</summary>
    public static bool IsChecked(AITool tool) => tool != AITool.Claude;

    public static int Tokens(string text, AITool tool) => Tokens(Parts(text), tool);

    /// <summary>The same from what a text is made of, as <see cref="Parts"/> gives it.</summary>
    public static int Tokens(IReadOnlyList<int> parts, AITool tool)
    {
        var weight = weights[tool];
        var sum = 0.0;
        for (var index = 0; index < Math.Min(parts.Count, weight.Length); index++) sum += parts[index] * weight[index];
        return (int)Math.Round(sum, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// How many words, letters, digits, spaces, line breaks, punctuation marks, CJK characters, other
    /// characters, and letters of other scripts there are. A word is a run of the letters A to Z.
    /// </summary>
    public static int[] Parts(string text)
    {
        int words = 0, letters = 0, digits = 0, spaces = 0, breaks = 0, marks = 0, cjk = 0, others = 0, otherLetters = 0;
        var isInWord = false;
        foreach (var rune in text.EnumerateRunes())
        {
            var isLetter = false;
            switch (rune.Value)
            {
                case >= 65 and <= 90 or >= 97 and <= 122:
                    isLetter = true;
                    letters++;
                    if (!isInWord) words++;
                    break;
                case >= 48 and <= 57: digits++; break;
                case 32 or 9: spaces++; break;
                case 10: breaks++; break;
                // Part of a line break that is counted already.
                case 13: break;
                case >= 33 and <= 126: marks++; break;
                // Kana, Chinese characters, Hangul, and the punctuation and wide forms used with them.
                case >= 0x3040 and <= 0x30FF or >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or >= 0xAC00 and <= 0xD7AF or >= 0xF900 and <= 0xFAFF
                    or >= 0x3000 and <= 0x303F or >= 0xFF00 and <= 0xFFEF or >= 0x20000 and <= 0x2FA1F:
                    cjk++;
                    break;
                // These only say how the character before them is drawn.
                case >= 0xFE00 and <= 0xFE0F or >= 0xE0100 and <= 0xE01EF: others++; break;
                case >= 127:
                    // A letter of another script, or a mark that goes on one.
                    if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
                        or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
                        or UnicodeCategory.EnclosingMark) otherLetters++;
                    else others++;
                    break;
            }
            isInWord = isLetter;
        }
        return [words, letters, digits, spaces, breaks, marks, cjk, others, otherLetters];
    }
}
