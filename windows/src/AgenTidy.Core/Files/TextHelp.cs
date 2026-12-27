namespace AgenTidy.Core;

/// <summary>Small helpers for texts. Everything compares byte for byte, whatever the language of Windows.</summary>
internal static class TextHelp
{
    public static bool Starts(this string text, string start) => text.StartsWith(start, StringComparison.Ordinal);
    public static bool Ends(this string text, string end) => text.EndsWith(end, StringComparison.Ordinal);
    public static int At(this string text, string part, int from = 0) => text.IndexOf(part, from, StringComparison.Ordinal);
    public static bool IsBlank(this string text) => string.IsNullOrWhiteSpace(text);

    /// <summary>Without the blanks on either side. Line breaks stay.</summary>
    public static string Bare(this string text)
    {
        static bool IsBlank(char character) => char.IsWhiteSpace(character) && character is not ('\r' or '\n');
        int start = 0, end = text.Length;
        while (start < end && IsBlank(text[start])) start++;
        while (end > start && IsBlank(text[end - 1])) end--;
        return text[start..end];
    }

    /// <summary>Such as "rules, skills, and plugins".</summary>
    public static string Listed(this IEnumerable<string> words)
    {
        List<string> list = [.. words];
        return list.Count switch
        {
            0 => "",
            1 => list[0],
            2 => $"{list[0]} and {list[1]}",
            _ => string.Join(", ", list.Take(list.Count - 1)) + ", and " + list[^1]
        };
    }

    public static string Prefix(this string text, int length) => text.Length <= length ? text : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];

    public static int Occurrences(this string text, string part)
    {
        int count = 0, at = 0;
        while ((at = text.At(part, at)) >= 0)
        {
            count++;
            at += part.Length;
        }
        return count;
    }

    /// <summary>The part from <paramref name="start"/> to <paramref name="end"/> with something else in its place.</summary>
    public static string Replacing(this string text, int start, int end, string with) => string.Concat(text.AsSpan(0, start), with, text.AsSpan(end));

    public static int IndexOf<T>(this IReadOnlyList<T> list, Func<T, bool> holds, int from = 0)
    {
        for (var index = from; index < list.Count; index++) if (holds(list[index])) return index;
        return -1;
    }

    public static List<T> Once<T>(this IEnumerable<T> items) => [.. items.Distinct()];
}
