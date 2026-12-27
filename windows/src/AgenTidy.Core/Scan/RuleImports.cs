using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Finds the `@path` references with which a rule file pulls in others.
/// https://code.claude.com/docs/en/memory#import-additional-files
/// </summary>
public static partial class RuleImports
{
    /// <summary>Leaves out code and comments, which Claude Code does too.</summary>
    public static IEnumerable<(int Index, string Path)> All(IReadOnlyList<string> lines)
    {
        string? fence = null;
        var isComment = false;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var start = line.Bare().Prefix(3);
            if (fence is not null)
            {
                if (start == fence) fence = null;
                continue;
            }
            if (start is "```" or "~~~")
            {
                fence = start;
                continue;
            }
            if (line.Contains("<!--")) isComment = true;
            if (!isComment) foreach (Match match in Reference().Matches(Code().Replace(line, "`"))) yield return (index, match.Groups[1].Value.Replace("\\ ", " "));
            if (line.Contains("-->")) isComment = false;
        }
    }

    /// <summary>Without what ends a sentence.</summary>
    public static string Bare(string path) => path.Trim(".,;:!?)]\"'*_\u3002\uFF0C\uFF1B\uFF1A\uFF09".ToCharArray());

    /// <summary>
    /// Where a reference leads that doesn't count from the folder of its file. Null for one that does.
    /// Claude Code only takes forward slashes: "If you separate folders with backslashes, the file isn't loaded".
    /// </summary>
    public static string? Place(string path, HomeFolder home) => !path.Contains('\\') && Absolute().IsMatch(path) ? home.Place(path) : null;

    /// <summary>The files that are there.</summary>
    public static IEnumerable<string> FilesIn(string text, string url, HomeFolder home)
    {
        string[] bases = [Paths.Parent(Links.Resolve(url)), Paths.Parent(url)];
        foreach (var (_, path) in All(TextLines.Of(text)))
        {
            var file = new[] { path, Bare(path) }.Where(name => name.Length > 0 && !name.Contains('\\'))
                .SelectMany(name => Place(name, home) is { } place ? [place] : bases.Select(folder => Paths.Full(Paths.Join(folder, name))))
                .FirstOrDefault(place => place is not null && !HomeFolder.IsAway(place) && home.Exists(place) && !home.IsFolder(place));
            if (file is not null) yield return file;
        }
    }

    [GeneratedRegex("`[^`]*`")]
    private static partial Regex Code();

    [GeneratedRegex(@"(?:^|\s)@((?:\\ |[^\s`])+)")]
    private static partial Regex Reference();

    [GeneratedRegex(@"\A(?:~/|[A-Za-z]:/|\$HOME/|\$\{HOME\}/)")]
    private static partial Regex Absolute();
}
