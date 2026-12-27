using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AgenTidy.Core;

/// <summary>An object in a JSON text. Values are texts, booleans, whole numbers, other numbers, tables, lists or null.</summary>
public sealed class JsonTable : Dictionary<string, object?>
{
    public JsonTable() : base(StringComparer.Ordinal) { }

    public JsonTable(IEnumerable<KeyValuePair<string, object?>> values) : base(values, StringComparer.Ordinal) { }

    public object? Value(string key) => TryGetValue(key, out var value) ? value : null;
    public string? Text(string key) => Value(key) as string;
    public JsonTable? Table(string key) => Value(key) as JsonTable;
    public JsonList? List(string key) => Value(key) as JsonList;
    public bool? Flag(string key) => Value(key) as bool?;
    public double? Number(string key) => Value(key) switch { long whole => whole, double number => number, _ => null };

    /// <summary>The texts in a list. Empty when there is none.</summary>
    public IReadOnlyList<string> Texts(string key) => List(key) is { } list && list.All(item => item is string) ? [.. list.Cast<string>()] : [];

    public IEnumerable<KeyValuePair<string, object?>> InOrder => this.OrderBy(pair => pair.Key, StringComparer.Ordinal);

    // For answers in which nothing may be missing.

    /// <exception cref="FormatException">It isn't there, or something else.</exception>
    public T Need<T>(string key) => Value(key) is T value ? value : throw new FormatException(key);

    /// <inheritdoc cref="Need{T}"/>
    public double NeedNumber(string key) => Number(key) ?? throw new FormatException(key);

    /// <inheritdoc cref="Need{T}"/>
    public int NeedWhole(string key) => Number(key) is { } number && number == Math.Floor(number) && Math.Abs(number) < int.MaxValue ? (int)number : throw new FormatException(key);

    /// <inheritdoc cref="Need{T}"/>
    public IReadOnlyList<T> NeedList<T>(string key) => [.. Need<JsonList>(key).Select(item => item is T value ? value : throw new FormatException(key))];

    /// <inheritdoc cref="Need{T}"/>
    public IReadOnlyList<int> NeedWholes(string key) => [.. Need<JsonList>(key).Select(item => new JsonTable { [key] = item }.NeedWhole(key))];

    /// <summary>Null when it is missing or null, but never something else.</summary>
    public T? May<T>(string key) where T : class => Value(key) is { } value ? value as T ?? throw new FormatException(key) : null;
}

public sealed class JsonList : List<object?>
{
    public JsonList() { }

    public JsonList(IEnumerable<object?> items) : base(items) { }
}

/// <summary>Reads JSON into plain values and writes it back.</summary>
public static class Json
{
    private static readonly JsonDocumentOptions options = new() { AllowTrailingCommas = true, MaxDepth = 512 };

    // MARK: Reading

    /// <summary>False when the text isn't JSON. A comma before a closing bracket is put up with.</summary>
    public static bool TryRead(string text, out object? value)
    {
        value = null;
        try
        {
            using var document = JsonDocument.Parse(text, options);
            value = Plain(document.RootElement);
            return true;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    public static JsonTable? Table(string? text) => text is not null && TryRead(text, out var value) ? value as JsonTable : null;

    public static JsonTable? Table(byte[] data) => TextFile.From(data) is { } file ? Table(file.Text) : null;

    /// <summary>Whether everybody can read it, with no comma too many.</summary>
    public static bool IsSound(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text, options with { AllowTrailingCommas = false });
            return true;
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            return false;
        }
    }

    private static object? Plain(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var table = new JsonTable();
                foreach (var property in element.EnumerateObject()) table[property.Name] = Plain(property.Value);
                return table;
            case JsonValueKind.Array: return new JsonList(element.EnumerateArray().Select(Plain));
            case JsonValueKind.String: return element.GetString();
            case JsonValueKind.Number: return element.TryGetInt64(out var whole) ? whole : element.GetDouble();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return null;
        }
    }

    // MARK: Writing

    /// <summary>In one line, with the keys in order.</summary>
    public static string Write(object? value)
    {
        var text = new StringBuilder();
        Write(value, text);
        return text.ToString();
    }

    private static void Write(object? value, StringBuilder text)
    {
        switch (value)
        {
            case JsonTable table:
                text.Append('{');
                var isFirst = true;
                foreach (var (key, item) in table.InOrder)
                {
                    if (!isFirst) text.Append(',');
                    isFirst = false;
                    text.Append(Quote(key)).Append(':');
                    Write(item, text);
                }
                text.Append('}');
                break;
            case JsonList list:
                text.Append('[');
                for (var index = 0; index < list.Count; index++)
                {
                    if (index > 0) text.Append(',');
                    Write(list[index], text);
                }
                text.Append(']');
                break;
            default: text.Append(Plain(value)); break;
        }
    }

    /// <summary>A text, a number, a boolean or null.</summary>
    internal static string Plain(object? value) => value switch
    {
        string text => Quote(text),
        bool flag => flag ? "true" : "false",
        int or long => Convert.ToString(value, CultureInfo.InvariantCulture)!,
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        _ => "null"
    };

    /// <summary>The way the agents write it: nothing is escaped that doesn't have to be.</summary>
    public static string Quote(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in text)
        {
            quoted.Append(character switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\b' => "\\b",
                '\f' => "\\f",
                < ' ' => $"\\u{(int)character:x4}",
                _ => null
            });
            if (character is not ('"' or '\\') and >= ' ') quoted.Append(character);
        }
        return quoted.Append('"').ToString();
    }
}
