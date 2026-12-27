using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Takes the keys out of an MCP server's settings and leaves a mark with a name in each place,
/// so they can be filled in again on another PC.
/// </summary>
public sealed partial class KeyStripper(string server)
{
    private readonly List<string> names = [];

    public IReadOnlyList<string> Names => names;

    // MARK: Taking out

    public JsonTable Strip(JsonTable settings) => Strip(settings, isVariable: false);

    private JsonTable Strip(JsonTable table, bool isVariable) => new(table.InOrder.Select(pair => KeyValuePair.Create(pair.Key, Strip(pair.Value, pair.Key, isVariable))));

    private object? Strip(object? value, string name, bool isVariable)
    {
        switch (value)
        {
            case string text:
                // These hold the name of a variable, and no key.
                if (name.Contains("env_var") || name.Contains("env_http")) return text;
                return isVariable || SoundsSecret(name) ? StripVariable(text, name) : StripText(text, "");
            case JsonList list:
                List<object?> items = [];
                var before = "";
                foreach (var item in list)
                {
                    items.Add(item is not string text || name.Contains("env_var") ? item : StripText(text, before));
                    if (item is string last) before = last;
                }
                return new JsonList(items);
            case JsonTable table:
                return name.Contains("env_http") ? table : Strip(table, name is "env" or "headers" or "http_headers" or "environment");
            default: return value;
        }
    }

    /// <summary>The value of a variable or a header. Anything that isn't plainly harmless is taken for a key.</summary>
    private string StripVariable(string text, string name)
    {
        if (IsHarmless(text, name)) return text;
        if (Scheme().Match(text) is { Success: true } match) return IsReference(match.Groups[2].Value) ? text : match.Groups[1].Value + Leave(name);
        return Leave(name);
    }

    /// <summary>An argument or an address, which may have a key somewhere inside.</summary>
    private string StripText(string text, string before)
    {
        if (before.Starts("-") && !before.Contains('=') && SoundsSecret(before) && !text.Starts("-") && !IsReference(text)) return Leave(VariableName(before));
        // --api-key=value, API_KEY=value
        if (Assignment().Match(text) is { Success: true } assignment && SoundsSecret(assignment.Groups[1].Value) && !IsHarmless(assignment.Groups[2].Value, ""))
        {
            return assignment.Groups[1].Value + "=" + Leave(VariableName(assignment.Groups[1].Value));
        }
        // Authorization: Bearer value
        if (Header().Match(text) is { Success: true } header && SoundsSecret(header.Groups[1].Value) && !IsReference(header.Groups[3].Value))
        {
            return header.Groups[1].Value + header.Groups[2].Value + Leave(VariableName(header.Groups[1].Value));
        }
        if (text.Contains("://")) return StripAddress(text);
        var clean = SecretRemover.RemovingCertainKeys(text);
        return clean == text ? text : clean.Replace(SecretRemover.Placeholder, Leave($"{server} key"));
    }

    private string StripAddress(string address)
    {
        var name = $"{server} address key";
        foreach (var match in Query().Matches(address).Reverse().Where(match => !IsHarmless(match.Groups[3].Value, match.Groups[2].Value)))
        {
            address = address.Replacing(match.Index, match.Index + match.Length, $"{match.Groups[1].Value}{match.Groups[2].Value}=" + Leave(VariableName(match.Groups[2].Value)));
        }
        // https://name:password@host
        if (Login().Match(address) is { Success: true } login && !IsReference(login.Groups[1].Value))
        {
            address = address.Replacing(login.Index, login.Index + login.Length, "://" + Leave(name) + "@");
        }
        // Some services put the key into the path.
        foreach (var match in PathPart().Matches(address).Reverse().Where(match => LooksRandom(match.Groups[1].Value)))
        {
            address = address.Replacing(match.Index, match.Index + match.Length, "/" + Leave(name));
        }
        return address;
    }

    private string Leave(string name)
    {
        if (!names.Contains(name)) names.Add(name);
        return Mark(name);
    }

    public static string Mark(string name) => $"{{{{key:{name}}}}}";

    /// <summary>Every mark, with something else in its place.</summary>
    public static string ReplacingMarks(string text, Func<string, string> with) => AnyMark().Replace(text, match => with(match.Groups[1].Value));

    // MARK: Putting back

    public static object? Fill(object? value, IReadOnlyDictionary<string, string> keys) => value switch
    {
        string text => ReplacingMarks(text, name => keys.TryGetValue(name, out var key) ? key : Mark(name)),
        JsonList list => new JsonList(list.Select(item => Fill(item, keys))),
        JsonTable table => new JsonTable(table.Select(pair => KeyValuePair.Create(pair.Key, Fill(pair.Value, keys)))),
        _ => value
    };

    // MARK: Telling them apart

    public static bool SoundsSecret(string name) => Secret().IsMatch(name) && !NoSecret().IsMatch(name);

    private static bool IsReference(string text) => Reference().IsMatch(text);

    /// <summary>A switch, a number, a path, an ordinary word or a plain address.</summary>
    public static bool IsHarmless(string text, string name)
    {
        if (text.Length == 0 || IsReference(text)) return true;
        if (SoundsSecret(name)) return false;
        if (Word().IsMatch(text)) return true;
        if (SecretRemover.Clean(text) != text) return false;
        if (text.Contains("://")) return PlainAddress().IsMatch(text) && !text.Split('/').Any(LooksRandom);
        return PathStart().IsMatch(text);
    }

    private static bool LooksRandom(string text) =>
        text.Length >= 16 && text.Any(SecretRemover.IsNumber) && text.Any(char.IsLetter) && !text.Contains('.')
        && (text.All(character => char.IsAsciiHexDigit(character) || character == '-') || text.Count(SecretRemover.IsNumber) >= 3);

    private static string VariableName(string flag) => NoName().Replace(flag.Trim('-'), "_").ToUpperInvariant();

    private const RegexOptions AnyCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\A((?:bearer|basic|token)\s+)(.+)\z", AnyCase | RegexOptions.Singleline)]
    private static partial Regex Scheme();

    [GeneratedRegex(@"\A(-{0,2}[\w\-.]+)=(.+)\z", RegexOptions.Singleline)]
    private static partial Regex Assignment();

    [GeneratedRegex(@"\A([\w\-]+)(:\s*(?:(?:bearer|basic|token)\s+)?)(\S+)\z", AnyCase)]
    private static partial Regex Header();

    [GeneratedRegex("([?&])([^=&#]+)=([^&#]+)")]
    private static partial Regex Query();

    [GeneratedRegex(@"://([^/@\s]+)@")]
    private static partial Regex Login();

    [GeneratedRegex("/([^/?#{}]{16,})")]
    private static partial Regex PathPart();

    [GeneratedRegex(@"\{\{key:([^}]*)\}\}")]
    private static partial Regex AnyMark();

    [GeneratedRegex(@"key|token|secret|passw|pwd|auth|credential|cookie|session|signature|\bpat\b|_pat\b", AnyCase)]
    private static partial Regex Secret();

    [GeneratedRegex(@"_(?:env|file|path)\b|author\b|keyboard", AnyCase)]
    private static partial Regex NoSecret();

    [GeneratedRegex(@"\A(?:\$\{[^}]+\}|\$[A-Za-z_]\w*|\{env:[^}]+\}|%[A-Za-z_][\w()]*%)\z")]
    private static partial Regex Reference();

    [GeneratedRegex(@"\A(?:\d{1,6}|[a-z]+(?:[-_][a-z]+)*(?:-\d)?|(?i:true|false|yes|no|on|off))\z", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    [GeneratedRegex(@"\Ahttps?://[^/?#@\s]+(?:/[^?#\s]*)?\z")]
    private static partial Regex PlainAddress();

    [GeneratedRegex(@"\A(?:/|~[/\\]|[A-Za-z]:[/\\]|\\\\|%\w+%[/\\])")]
    private static partial Regex PathStart();

    [GeneratedRegex("[^A-Za-z0-9]+")]
    private static partial Regex NoName();
}
