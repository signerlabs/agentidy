using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Turns the values Codex uses in its settings into plain ones and back.</summary>
public static partial class TomlValue
{
    // MARK: Reading

    /// <summary>False for a date or anything else that isn't used for MCP servers.</summary>
    public static bool TryRead(string text, out object? value)
    {
        var at = 0;
        value = Value(text, ref at);
        return value is not null && text[at..].IsBlank();
    }

    [GeneratedRegex("""\G"((?:[^"\\]|\\.)*)"|\G'([^']*)'""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\G(?:true|false|[+\-]?\d[\d_]*(?:\.\d+)?(?![\d:\-T]))")]
    private static partial Regex Word();

    [GeneratedRegex("""\G(?:"((?:[^"\\]|\\.)*)"|'([^']*)'|([\w\-]+))\s*=""")]
    private static partial Regex Key();

    [GeneratedRegex(@"\\(?:u([0-9A-Fa-f]{4})|U([0-9A-Fa-f]{8})|(.))", RegexOptions.Singleline)]
    private static partial Regex Escape();

    [GeneratedRegex(@"\A[A-Za-z0-9_\-]+\z")]
    private static partial Regex Bare();

    private static object? Value(string text, ref int at)
    {
        SkipBlank(text, ref at);
        foreach (var quotes in new[] { "\"\"\"", "'''" })
        {
            if (string.CompareOrdinal(text, at, quotes, 0, 3) != 0) continue;
            var start = at + 3;
            var end = text.At(quotes, start);
            if (end < 0) return null;
            at = end + 3;
            if (start < end && text[start] == '\n') start++;
            return quotes[0] == '\'' ? text[start..end] : Unescape(text[start..end]);
        }
        if (Quoted().Match(text, at) is { Success: true } quoted)
        {
            at += quoted.Length;
            return quoted.Groups[1].Success ? Unescape(quoted.Groups[1].Value) : quoted.Groups[2].Value;
        }
        if (at < text.Length && text[at] == '[') return List(text, ref at);
        if (at < text.Length && text[at] == '{') return Table(text, ref at);
        if (Word().Match(text, at) is not { Success: true } word) return null;
        at += word.Length;
        if (word.Value is "true" or "false") return word.Value == "true";
        var number = word.Value.Replace("_", "");
        if (long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole)) return whole;
        return double.TryParse(number, CultureInfo.InvariantCulture, out var other) ? other : null;
    }

    private static JsonList? List(string text, ref int at)
    {
        at++;
        var list = new JsonList();
        while (true)
        {
            SkipBlank(text, ref at);
            if (at < text.Length && text[at] == ']')
            {
                at++;
                return list;
            }
            if (Value(text, ref at) is not { } item) return null;
            list.Add(item);
            SkipBlank(text, ref at);
            if (at < text.Length && text[at] == ',') at++; else if (at >= text.Length || text[at] != ']') return null;
        }
    }

    private static JsonTable? Table(string text, ref int at)
    {
        at++;
        var table = new JsonTable();
        while (true)
        {
            SkipBlank(text, ref at);
            if (at < text.Length && text[at] == '}')
            {
                at++;
                return table;
            }
            if (Key().Match(text, at) is not { Success: true } key) return null;
            at += key.Length;
            if (Value(text, ref at) is not { } item) return null;
            table[key.Groups[1].Success ? Unescape(key.Groups[1].Value) : key.Groups[2].Success ? key.Groups[2].Value : key.Groups[3].Value] = item;
            SkipBlank(text, ref at);
            if (at < text.Length && text[at] == ',') at++; else if (at >= text.Length || text[at] != '}') return null;
        }
    }

    private static void SkipBlank(string text, ref int at)
    {
        while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
    }

    internal static string Unescape(string text) => !text.Contains('\\') ? text : Escape().Replace(text, match =>
    {
        var code = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        if (code.Length > 0) return Rune.TryCreate(uint.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture), out var rune) ? rune.ToString() : "";
        return match.Groups[3].Value switch { "n" => "\n", "t" => "\t", "r" => "\r", "b" => "\b", "f" => "\f", var escaped => escaped };
    });

    // MARK: Writing

    /// <summary>A table with its own heading, and one more for each table inside it.</summary>
    public static string Write(JsonTable table, IReadOnlyList<string> name)
    {
        var lines = table.InOrder.Where(pair => pair.Value is not JsonTable).Select(pair => Key(pair.Key) + " = " + Write(pair.Value));
        var inner = table.InOrder.Where(pair => pair.Value is JsonTable).Select(pair => Write((JsonTable)pair.Value!, [.. name, pair.Key]));
        return string.Join("\n\n", inner.Prepend(string.Join('\n', lines.Prepend("[" + string.Join('.', name.Select(Key)) + "]"))));
    }

    private static string Write(object? value) => value switch
    {
        string text => Quote(text),
        JsonList list => "[" + string.Join(", ", list.Select(Write)) + "]",
        JsonTable table => "{ " + string.Join(", ", table.InOrder.Select(pair => Key(pair.Key) + " = " + Write(pair.Value))) + " }",
        _ => Json.Plain(value)
    };

    public static string Key(string name) => Bare().IsMatch(name) ? name : Quote(name);

    private static string Quote(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in text)
        {
            quoted.Append(character switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\t' => "\\t",
                '\r' => "\\r",
                < ' ' or '\x7F' => $"\\u{(int)character:X4}",
                _ => character.ToString()
            });
        }
        return quoted.Append('"').ToString();
    }
}
