using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Sets values in a JSON file and leaves everything else exactly as it is written.</summary>
public sealed partial class JsonText
{
    public string Text { get; private set; }

    private JsonText(string text) => Text = text;

    /// <summary>Null unless the file holds an object, the way every settings file does.</summary>
    public static JsonText? Of(string text) => Json.Table(text) is null ? null : new(text);

    /// <summary>False when something that isn't an object is in the way.</summary>
    public bool Set(IReadOnlyList<string> path, object? value)
    {
        var text = Text;
        var open = text.IndexOf('{');
        if (open < 0) return false;
        for (var depth = 0; depth < path.Count; depth++)
        {
            var members = Members(open, text);
            List<string> rest = [.. path.Skip(depth + 1)];
            if (members.Find(one => one.Key == path[depth]) is not { } member)
            {
                Insert(path[depth], Enumerable.Reverse(rest).Aggregate(value, (inner, key) => new JsonTable { [key] = inner }), open, members.LastOrDefault(), text);
                return true;
            }
            if (rest.Count == 0)
            {
                Text = text.Replacing(member.ValueStart, member.ValueEnd, Write(value, Indent(member.Start, text), Unit));
                return true;
            }
            if (text[member.ValueStart] != '{') return false;
            open = member.ValueStart;
        }
        return false;
    }

    // MARK: Writing

    private string Unit => Text.Contains("\n\t") ? "\t" : Four().IsMatch(Text) && !Two().IsMatch(Text) ? "    " : "  ";

    [GeneratedRegex("\n {4}\"")]
    private static partial Regex Four();

    [GeneratedRegex("\n {2}\"")]
    private static partial Regex Two();

    private void Insert(string key, object? value, int open, Member? last, string text)
    {
        var outer = Indent(open, text);
        var isOneLine = last is not null && !text[open..last.Start].Contains('\n');
        var indent = last is null || isOneLine ? outer + Unit : Indent(last.Start, text);
        var member = Json.Quote(key) + ": " + Write(value, indent, Unit);
        Text = last is not null
            ? text.Replacing(last.ValueEnd, last.ValueEnd, isOneLine ? ", " + member : ",\n" + indent + member)
            : text.Replacing(open, SkipBlank(open + 1, text) + 1, "{\n" + indent + member + "\n" + outer + "}");
    }

    /// <summary>Two spaces per level and keys in order, the way the agents write their own settings.</summary>
    public static string Write(object? value, string indent = "", string unit = "  ")
    {
        var inner = indent + unit;
        return value switch
        {
            JsonTable { Count: 0 } => "{}",
            JsonTable table => "{\n" + string.Join(",\n", table.InOrder.Select(pair => inner + Json.Quote(pair.Key) + ": " + Write(pair.Value, inner, unit))) + "\n" + indent + "}",
            JsonList { Count: 0 } => "[]",
            JsonList list => "[\n" + string.Join(",\n", list.Select(item => inner + Write(item, inner, unit))) + "\n" + indent + "]",
            _ => Json.Plain(value)
        };
    }

    // MARK: Reading. The text is known to be sound JSON.

    private sealed record Member(string Key, int Start, int ValueStart, int ValueEnd);

    private static List<Member> Members(int open, string text)
    {
        List<Member> members = [];
        var index = SkipBlank(open + 1, text);
        while (index < text.Length && text[index] == '"')
        {
            int start = index, keyEnd = End(index, text);
            var key = Json.TryRead(text[start..keyEnd], out var name) ? name as string ?? "" : "";
            int value = SkipBlank(SkipBlank(keyEnd, text) + 1, text), valueEnd = End(value, text);
            members.Add(new(key, start, value, valueEnd));
            index = SkipBlank(valueEnd, text);
            if (index >= text.Length || text[index] != ',') break;
            index = SkipBlank(index + 1, text);
        }
        return members;
    }

    /// <summary>Just behind the value that starts here.</summary>
    private static int End(int start, string text)
    {
        int index = start, depth = 0;
        var isText = false;
        while (index < text.Length)
        {
            var character = text[index++];
            if (isText)
            {
                if (character == '\\') index++;
                else if (character == '"')
                {
                    isText = false;
                    if (depth == 0) return index;
                }
                continue;
            }
            switch (character)
            {
                case '"': isText = true; break;
                case '{' or '[': depth++; break;
                case '}' or ']':
                    if (depth == 0) return index - 1;
                    if (--depth == 0) return index;
                    break;
                case ',' or ' ' or '\n' or '\r' or '\t':
                    if (depth == 0) return index - 1;
                    break;
            }
        }
        return index;
    }

    private static int SkipBlank(int start, string text)
    {
        while (start < text.Length && text[start] is ' ' or '\n' or '\r' or '\t') start++;
        return start;
    }

    /// <summary>The blanks at the start of the line this is on.</summary>
    private static string Indent(int index, string text)
    {
        var start = index == 0 ? 0 : text.LastIndexOf('\n', index - 1) + 1;
        var end = start;
        while (end < text.Length && text[end] is ' ' or '\t') end++;
        return text[start..end];
    }
}
