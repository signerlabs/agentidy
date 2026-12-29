namespace AgenTidy.Core.Tests;

public sealed class TokenEstimateTests
{
    /// <summary>The weights were fitted by a script that takes a text apart the same way. These are its answers.</summary>
    [Fact]
    public void TakesATextApartLikeTheScriptThatFittedTheWeights()
    {
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0, 0], TokenEstimate.Parts(""));
        Assert.Equal([7, 29, 0, 5, 2, 3, 0, 0, 0], TokenEstimate.Parts("Reply in Chinese.\nUse pnpm, never npm.\r\n"));
        Assert.Equal([14, 44, 3, 13, 1, 10, 0, 0, 0], TokenEstimate.Parts("- Run `swift test` before you say it's done (v6.4, 2x).\n\tKeep it short."));
        Assert.Equal([6, 30, 1, 3, 0, 1, 0, 0, 0], TokenEstimate.Parts("snake_case camelCase HTTPServer2 x\u000By"));
        // A rule in Chinese with its own punctuation, and two words in Latin letters.
        var chinese = "\u56DE\u7B54\u7528\u4E2D\u6587\u3002\u53D1\u5E03\u524D\u5148\u95EE\u6211\uFF0C\u300C\u53D1\u7248\u300D\uFF1Dcommit + push\u3002";
        Assert.Equal([2, 10, 0, 2, 0, 1, 19, 0, 0], TokenEstimate.Parts(chinese));
        // Accented letters, a dash, curly quotes, an emoji, Hangul, kana, and a rare Chinese character.
        var mixed = "caf\u00E9 na\u00EFve \u2014 \u201Cquotes\u201D \U0001F600 \uD55C\uAD6D\uC5B4 \u3072\u3089\u304C\u306A \u30AB\u30BF\u30AB\u30CA \U00020000";
        Assert.Equal([4, 13, 0, 8, 0, 0, 12, 4, 2], TokenEstimate.Parts(mixed));
    }

    [Fact]
    public void TellsLettersOfOtherScriptsFromOtherCharacters()
    {
        // Two words in Russian, then two in English.
        Assert.Equal([2, 7, 0, 3, 0, 2, 0, 0, 10], TokenEstimate.Parts("\u041F\u0438\u0448\u0438 \u043A\u0440\u0430\u0442\u043A\u043E. Use pnpm."));
        // Thai, Hindi and Arabic: the marks that go on a letter count like letters.
        var marked = "\u0E2A\u0E27\u0E31\u0E2A\u0E14\u0E35 \u0928\u092E\u0938\u094D\u0924\u0947 \u0645\u0631\u062D\u0628\u0627";
        Assert.Equal([0, 0, 0, 2, 0, 0, 0, 0, 17], TokenEstimate.Parts(marked));
        // An accent written apart from its letter, a keycap, a sign with a variation selector, two
        // emoji joined into one, a Hangul letter outside the syllables, and a control character.
        var odd = "e\u0301 1\uFE0F\u20E3 \u26A0\uFE0F \U0001F468\u200D\U0001F469 \u1100 \u007F";
        Assert.Equal([1, 1, 1, 5, 0, 0, 0, 7, 3], TokenEstimate.Parts(odd));
    }

    /// <summary>
    /// What the makers' counters said on 2026-12-29 about fifteen of the texts the weights were fitted
    /// to or checked with, next to what each text is made of. The last three were counted for Codex only.
    /// </summary>
    [Fact]
    public void ComesCloseToWhatTheMakersCount()
    {
        (int[] Parts, int Codex, int? Gemini)[] samples =
        [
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
            ([0, 0, 0, 15, 9, 6, 0, 0, 511], 213, null), // Thai.
            ([0, 0, 0, 114, 10, 9, 0, 12, 456], 192, null), // Hindi.
            ([0, 0, 0, 103, 10, 16, 0, 5, 480], 200, null) // Arabic.
        ];
        foreach (var tool in new[] { AITool.Codex, AITool.Gemini })
        {
            List<double> off = [];
            foreach (var sample in samples)
            {
                if ((tool == AITool.Codex ? sample.Codex : sample.Gemini) is { } count) off.Add(Math.Abs(TokenEstimate.Tokens(sample.Parts, tool) - count) * 100.0 / count);
            }
            Assert.All(off, percent => Assert.True(percent < 15, $"{tool} {percent}"));
            Assert.True(off.Average() < 7, $"{tool}");
            // The app says an estimate is usually this close.
            Assert.True(off.Count(percent => percent <= TokenEstimate.Margin) * 5 >= off.Count * 4, $"{tool}");
        }
        // Not counted by its maker yet: Claude's models are known to count more than GPT's.
        Assert.False(TokenEstimate.IsChecked(AITool.Claude));
        Assert.All(samples, sample => Assert.InRange((double)TokenEstimate.Tokens(sample.Parts, AITool.Claude) / TokenEstimate.Tokens(sample.Parts, AITool.Codex), 1.3, 1.7));
    }

    [Fact]
    public void CountsNothingAsNothing()
    {
        foreach (var tool in AITool.AllCases)
        {
            Assert.Equal(0, TokenEstimate.Tokens("", tool));
            Assert.True(TokenEstimate.Tokens("Reply in Chinese.", tool) > 0);
        }
    }
}
