using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>The block of settings at the top of a skill or rule file, between two lines of three dashes.</summary>
public sealed partial class FrontMatter
{
    /// <summary>Everything from the first line on, with both lines of dashes. Empty when there is none.</summary>
    public string Text { get; } = "";
    /// <summary>The plain values. Lists and tables are left out.</summary>
    public IReadOnlyDictionary<string, string> Values { get; } = new Dictionary<string, string>();

    public FrontMatter(string text)
    {
        if (!text.TrimStart().Starts("---")) return;
        var lines = TextLines.Of(text);
        if (lines[0].Bare() != "---") return;
        var end = lines.IndexOf(line => line.Bare() == "---", 1);
        if (end < 0) return;
        Text = string.Join('\n', lines.Take(end + 1));

        Dictionary<string, string> values = [];
        for (var index = 1; index < end;)
        {
            if (Setting().Match(lines[index++]) is not { Success: true } match) continue;
            List<string> parts = [match.Groups[2].Value.Bare()];
            // ">" and "|" only say how the lines below are joined.
            if (Joining().IsMatch(parts[0])) parts.Clear();
            while (index < end && (lines[index].Length == 0 || char.IsWhiteSpace(lines[index][0]))) parts.Add(lines[index++].Bare());
            values[match.Groups[1].Value] = Unquoted(string.Join(' ', parts.Where(part => part.Length > 0)));
        }
        Values = values;
    }

    private static string Unquoted(string value) => value switch
    {
        ['"', .. var inner, '"'] => inner.Replace("\\\"", "\""),
        ['\'', .. var inner, '\''] => inner.Replace("''", "'"),
        _ => value
    };

    [GeneratedRegex(@"\A([A-Za-z][\w\-]*):\s*(.*)\z")]
    private static partial Regex Setting();

    [GeneratedRegex(@"\A[>|][+\-]?\z")]
    private static partial Regex Joining();
}
