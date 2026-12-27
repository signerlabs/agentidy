using System.Globalization;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Reads the plain parts of a TOML file: tables, and the texts, numbers and lists in them.
/// Enough for the settings of Codex, and it knows on which line each one stands.
/// </summary>
public sealed partial class TomlText
{
    /// <param name="Table">The table it is in, such as ["mcp_servers", "notion"].</param>
    /// <param name="Value">Everything after "=", without a comment.</param>
    public sealed record Entry(IReadOnlyList<string> Table, string Key, string Value, int Line)
    {
        public string? Text => Texts.FirstOrDefault();
        public IReadOnlyList<string> Texts => In(Value);
        public int? Number => int.TryParse(Value.Replace("_", ""), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    public sealed record Table(IReadOnlyList<string> Name, int Line);

    private readonly List<Entry> entries = [];
    private readonly List<Table> tables = [];

    public IReadOnlyList<Entry> Entries => entries;
    public IReadOnlyList<Table> Tables => tables;

    public TomlText(string text)
    {
        var lines = TextLines.Of(text);
        IReadOnlyList<string> table = [];
        for (var index = 0; index < lines.Count;)
        {
            int number = index + 1;
            var line = WithoutComment(lines[index++]).Bare();
            if (line.Starts("["))
            {
                table = Keys(line.Trim('[', ']', ' ', '\t'));
                tables.Add(new(table, number));
                continue;
            }
            if (Setting().Match(line) is not { Success: true } match) continue;
            var value = match.Groups[2].Value;
            // Texts and lists that go on over several lines.
            if (new[] { "\"\"\"", "'''" }.FirstOrDefault(value.Starts) is { } quotes)
            {
                while (value.Occurrences(quotes) < 2 && index < lines.Count) value += "\n" + lines[index++];
            }
            else if (value.Starts("["))
            {
                while (IsOpen(value) && index < lines.Count) value += "\n" + WithoutComment(lines[index++]);
            }
            var keys = Keys(match.Groups[1].Value);
            entries.Add(new([.. table, .. keys.SkipLast(1)], keys.LastOrDefault() ?? "", value, number));
        }
    }

    public Entry? Find(string key, params IReadOnlyList<string> table) => entries.Find(entry => entry.Key == key && entry.Table.SequenceEqual(table));

    // MARK: Pieces

    private static IReadOnlyList<string> Keys(string name) => [.. Key().Matches(name).Select(match =>
        match.Groups[1].Success ? TomlValue.Unescape(match.Groups[1].Value) : match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value)];

    private static IReadOnlyList<string> In(string value) => [.. Quoted().Matches(value).Select(match =>
        match.Groups[1].Success ? TomlValue.Unescape(match.Groups[1].Value) : match.Groups[2].Value)];

    private static string WithoutComment(string line) => line.Contains('#') ? BeforeComment().Match(line).Value : line;

    private static bool IsOpen(string value)
    {
        var bare = Quoted().Replace(value, "");
        return bare.Count(character => character == '[') > bare.Count(character => character == ']');
    }

    [GeneratedRegex("""\A((?:"(?:[^"\\]|\\.)*"|'[^']*'|[\w\-.])+)\s*=\s*(.*)\z""", RegexOptions.Singleline)]
    private static partial Regex Setting();

    [GeneratedRegex("""
        "((?:[^"\\]|\\.)*)"|'([^']*)'|([\w\-]+)
        """)]
    private static partial Regex Key();

    [GeneratedRegex("""
        "((?:[^"\\]|\\.)*)"|'([^']*)'
        """)]
    private static partial Regex Quoted();

    [GeneratedRegex("""\A(?:[^"'#]+|"(?:[^"\\]|\\.)*"|'[^']*')*""")]
    private static partial Regex BeforeComment();
}
