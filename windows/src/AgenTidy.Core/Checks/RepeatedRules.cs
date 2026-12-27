using System.Text.RegularExpressions;

namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>The same line twice in one file, word for word.</summary>
    private IEnumerable<Finding> RepeatedRules()
    {
        foreach (var file in scan.RuleFiles)
        {
            var lines = TextLines.Of(file.Content);
            Dictionary<string, (int Index, string Heading)> first = [];
            var heading = "";
            string? fence = null;
            List<LineEdit> edits = [];
            List<Evidence> evidence = [];
            var isClearCut = true;
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                var start = line.Bare().Prefix(3);
                if (start is "```" or "~~~")
                {
                    if (fence is null) fence = start; else if (fence == start) fence = null;
                    continue;
                }
                if (fence is not null) continue;
                if (line.Starts("#")) heading = line;
                if (!StandsAlone(index, lines)) continue;
                var rule = line.Bare();
                if (first.TryAdd(rule, (index, heading))) continue;
                var earlier = first[rule];
                edits.Add(LineEdit.In(lines, index + 1, [line], []));
                foreach (var at in new[] { earlier.Index, index })
                {
                    var quote = new Evidence(file.Path, SecretRemover.Mask(rule), file.Agents.Only, at + 1);
                    if (!evidence.Contains(quote)) evidence.Add(quote);
                }
                // Under another heading it may be about something else.
                if (earlier.Heading != heading) isClearCut = false;
            }
            if (edits.Count == 0) continue;
            yield return new($"repeat:{file.Path}:{edits.Count}", FindingGroup.Tidy, AssetKind.Rules, [.. file.Agents], edits.Count == 1 ? "The same rule twice" : $"{edits.Count} rules stand there twice",
                evidence, "Once is enough. When you change one of them later, the two contradict each other.",
                [new("fix", "Keep the first one", [FileChange.Editing(file.Path, file.Url, edits)])], IsClearCut: isClearCut);
        }
    }

    /// <summary>A whole rule on one line, that nothing before or after belongs to.</summary>
    private static bool StandsAlone(int index, IReadOnlyList<string> lines)
    {
        var line = lines[index];
        if (new System.Globalization.StringInfo(line).LengthInTextElements < 24 || " \t#|<>".Contains(line[0]) || line.Ends(":") || line.Ends("\uFF1A") || Ruler().IsMatch(line)) return false;
        static bool IsMarked(string line) => ListItem().IsMatch(line);
        static bool IsEdge(string? line) => line is null || line.IsBlank() || line.Starts("#") || IsMarked(line);
        if (!IsEdge(lines.ElementAtOrDefault(index + 1)) || !IsMarked(line) && !IsEdge(index > 0 ? lines[index - 1] : null)) return false;
        // An indented block after an empty line still belongs to a list item.
        return lines.Skip(index + 1).FirstOrDefault(next => !next.IsBlank()) is not { } next || !char.IsWhiteSpace(next[0]);
    }

    [GeneratedRegex(@"\A[-*_=\s]+\z")]
    private static partial Regex Ruler();

    [GeneratedRegex(@"\A(?:[-*+]|\d+[.)])\s")]
    private static partial Regex ListItem();
}
