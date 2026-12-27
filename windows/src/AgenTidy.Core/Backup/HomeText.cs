using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Finds a home folder in settings, rules and scripts and puts another one in its place. On Windows it can
/// be written with either slash, with two backslashes as in JSON, or as Git Bash does.
/// </summary>
/// <param name="home">With either slash. From a PC or from a Mac.</param>
public sealed partial class HomeText(string home)
{
    private readonly Regex pattern = Pattern(home);

    private static Regex Pattern(string home)
    {
        var parts = home.TrimEnd('/', '\\').Split('/', '\\');
        var isWindows = parts[0] is [_, ':'];
        var start = isWindows ? $@"(?<![A-Za-z0-9])(?:{Regex.Escape(parts[0])}|/{parts[0][0]}(?=/))" : Regex.Escape(parts[0]);
        // The same slash all the way, so that "\n" at the end of a text in a script isn't taken for a folder.
        var slash = isWindows ? @"(?<slash>\\\\|\\|/)" : "(?<slash>/)";
        var folders = slash + string.Join(@"\k<slash>", parts.Skip(1).Select(Regex.Escape));
        // Only whole folder names: "/Users/ada" is not a part of "/Users/adam".
        const string End = @"(?![\p{L}\p{N}_-]|\.[\p{L}\p{N}])";
        // What follows, up to a blank or anything that ends a path in a text.
        const string Rest = @"(?<rest>(?:\k<slash>[^\s\\/""'`<>|*?:;,()\[\]{}]*)*)";
        return new Regex(start + folders + End + Rest, RegexOptions.CultureInvariant | (isWindows ? RegexOptions.IgnoreCase : 0));
    }

    /// <summary>With forward slashes, which every computer understands.</summary>
    public string Shared(string text, string mark) => pattern.Replace(text, match => mark + Forward(match.Groups["rest"].Value));

    /// <summary>The same for one path that stands alone, which may have blanks in it.</summary>
    public string SharedAlone(string text, string mark)
    {
        var shared = Shared(text, mark);
        return shared.Starts(mark) && !shared.Contains("://") ? Forward(shared) : shared;
    }

    /// <summary>With another home folder, and the slashes as they were.</summary>
    public string Moved(string text, string to) => pattern.Replace(text, match =>
    {
        var slash = match.Groups["slash"].Value;
        return to.Replace("\\", "/").Replace("/", slash) + match.Groups["rest"].Value;
    });

    private static string Forward(string path) => DoubleSlash().Replace(path, "/").Replace('\\', '/');

    [GeneratedRegex(@"\\\\")]
    private static partial Regex DoubleSlash();

    /// <summary>Does something with every text in a value.</summary>
    public static object? InAll(object? value, Func<string, string> change) => value switch
    {
        string text => change(text),
        JsonList list => new JsonList(list.Select(item => InAll(item, change))),
        JsonTable table => new JsonTable(table.Select(pair => KeyValuePair.Create(pair.Key, InAll(pair.Value, change)))),
        _ => value
    };
}
