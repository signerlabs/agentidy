using System.Globalization;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Takes keys and passwords out of a text before it leaves this PC. Lines stay where they are, so
/// line numbers still match the file. When in doubt it removes too much rather than too little.
/// </summary>
public static partial class SecretRemover
{
    public const string Placeholder = "[removed]";

    public static string Clean(string text) => ByLine(text, CleanLine);

    /// <summary>For a copy that has to keep working: a script or a long number that only looks like a key stays as it is.</summary>
    public static string RemovingCertainKeys(string text) => ByLine(text, line =>
    {
        line = CertainToken().Replace(ReplacingKnownKeys(line, Placeholder), Placeholder);
        line = CertainLogin().Replace(line, match => $"{match.Groups[1].Value}{Placeholder}@");
        // token = "a long value with letters and numbers"
        return CertainValue().Replace(line, match =>
        {
            var value = match.Groups[2].Value;
            return value.Count(IsNumber) >= 3 && value.Any(char.IsLetter) && !value.Contains('/') ? match.Groups[1].Value + Placeholder : match.Value;
        });
    });

    /// <summary>Only takes out keys whose makers gave them a recognizable start, so there is no doubt.</summary>
    public static string ReplacingKnownKeys(string line, string with) => KnownKey().Replace(SecretKey().Replace(line, _ => with), _ => with);

    /// <summary>For showing a line on screen.</summary>
    public static string Mask(string line) => Clean(line).Replace(Placeholder, "••••••••");

    private static string ByLine(string text, Func<string, string> clean)
    {
        var isInsideKey = false;
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (KeyStart().IsMatch(line)) isInsideKey = true;
            lines[index] = !isInsideKey ? clean(line) : line.EndsWith('\r') ? Placeholder + "\r" : Placeholder;
            if (KeyEnd().IsMatch(line)) isInsideKey = false;
        }
        return string.Join('\n', lines);
    }

    private static string CleanLine(string line)
    {
        line = ReplacingKnownKeys(line, Placeholder);
        line = PublicKey().Replace(line, Placeholder);
        line = Token().Replace(line, Placeholder);
        // https://name:password@host
        line = Login().Replace(line, match => $"{match.Groups[1].Value}{Placeholder}@");
        line = Bearer().Replace(line, match => match.Groups[1].Value + Placeholder);
        // password: value, API_KEY=value, "token": "value"
        var original = line;
        line = NamedValue().Replace(line, match =>
            IsSecret(match.Groups[2].Value, original.AsSpan(match.Index + match.Length)) ? match.Groups[1].Value + Placeholder : match.Value);
        return LongWord().Replace(line, match => LooksRandom(match.Value) ? Placeholder : match.Value);
    }

    /// <summary>Tells `password: hunter2` from `Password: ask me first` and `API key: ~/.secrets/key.env`.</summary>
    private static bool IsSecret(string value, ReadOnlySpan<char> rest)
    {
        if (value.Starts(Placeholder) || HarmlessStart().IsMatch(value)) return false;
        if (value.Any(IsNumber)) return true;
        // An ordinary word in the middle of a sentence.
        foreach (var character in rest) if (char.IsLetter(character)) return false;
        return true;
    }

    private static bool LooksRandom(string text)
    {
        if (text.Count(IsNumber) < 4 || !text.Any(char.IsLetter)) return false;
        return text.All(character => char.IsAsciiHexDigit(character) || character == '-') || text.Any(char.IsUpper) && text.Any(char.IsLower);
    }

    /// <summary>Also true for the numbers that Chinese and Japanese write as words.</summary>
    internal static bool IsNumber(char character) => char.IsNumber(character)
        || character is '\u3007' or '\u4E00' or '\u4E8C' or '\u4E09' or '\u56DB' or '\u4E94' or '\u516D' or '\u4E03' or '\u516B' or '\u4E5D' or '\u5341' or '\u767E' or '\u5343' or '\u4E07' or '\u4EBF' or '\u96F6'
        || CharUnicodeInfo.GetNumericValue(character) >= 0;

    // MARK: Patterns. A key may stand right behind a Chinese character, which \b would take for the same word.

    private const RegexOptions AnyCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Start = "(?<![A-Za-z0-9_])";

    [GeneratedRegex("-----BEGIN [A-Z ]*PRIVATE KEY")]
    private static partial Regex KeyStart();

    [GeneratedRegex("-----END [A-Z ]*PRIVATE KEY")]
    private static partial Regex KeyEnd();

    [GeneratedRegex(Start + @"eyJ[A-Za-z0-9_\-]{8,}\.eyJ[A-Za-z0-9_\-]+(?:\.[A-Za-z0-9_\-]+)?")]
    private static partial Regex CertainToken();

    [GeneratedRegex(@"(://[^\s/:@${}<>]+:)[^\s/@${}<>]+@")]
    private static partial Regex CertainLogin();

    [GeneratedRegex("""((?:password|passwd|secret|token|api[_\- ]?key|access[_\- ]?key)["'`]?\s*[=:]\s*["'`]?)([A-Za-z0-9_\-+/=]{16,})""", AnyCase)]
    private static partial Regex CertainValue();

    [GeneratedRegex(Start + @"(?:sk|rk)[-_][A-Za-z0-9_\-]{16,}")]
    private static partial Regex SecretKey();

    [GeneratedRegex(Start + @"(?:gh[oprsu]_|github_pat_|glpat-|xox[a-z]-|ntn_|npm_|hf_|shp[a-z]*_|AIza|AKIA|ASIA)[A-Za-z0-9_\-]{12,}")]
    private static partial Regex KnownKey();

    [GeneratedRegex(Start + @"pk[-_][A-Za-z0-9_\-]{16,}")]
    private static partial Regex PublicKey();

    [GeneratedRegex(Start + @"eyJ[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]+(?:\.[A-Za-z0-9_\-]+)?")]
    private static partial Regex Token();

    [GeneratedRegex(@"(://[^\s/:@]*:)[^\s/@]+@")]
    private static partial Regex Login();

    [GeneratedRegex("(" + Start + @"bearer\s+)[A-Za-z0-9._\-+/=]{8,}", AnyCase)]
    private static partial Regex Bearer();

    // The escapes are the Chinese for password, passcode, key and token.
    [GeneratedRegex("""((?:pass(?:word|wd|code|phrase)?|secret|token|api[_\- ]?key|access[_\- ]?key|private[_\- ]?key|credentials?|\u5BC6\u7801|\u53E3\u4EE4|\u5BC6\u94A5|\u4EE4\u724C)[\w\-]*["'`*]*\s*(?:=|:|\uFF1A)\s*["'`*]*)([^\s"'`,;*]{4,})""", AnyCase)]
    private static partial Regex NamedValue();

    [GeneratedRegex(@"[A-Za-z0-9_\-+=]{32,}")]
    private static partial Regex LongWord();

    [GeneratedRegex(@"\A(?:~?[/\\]|[$<{]|[A-Za-z]:[/\\]|%\w+%)")]
    private static partial Regex HarmlessStart();
}
