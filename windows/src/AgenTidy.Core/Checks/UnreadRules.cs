namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Claude Code skips AGENTS.md in a folder that also has a CLAUDE.md.</summary>
    private IEnumerable<Finding> UnreadRules()
    {
        if (!Has(AITool.Claude) || home.Text(home[".claude/settings.json"])?.Contains("\"claude-md-and-agents-md\"") == true) yield break;
        foreach (var folder in Folders)
        {
            var agentsFile = Paths.Join(folder, "AGENTS.md");
            string[] claudeFiles = [Paths.Join(folder, "CLAUDE.md"), Paths.Join(folder, ".claude/CLAUDE.md"), Paths.Join(folder, "CLAUDE.local.md")];
            string?[] texts = [.. claudeFiles.Select(home.Text)];
            var index = Array.FindIndex(texts, text => text is not null);
            if (index < 0 || home.Text(agentsFile) is not { } rules) continue;
            // One is a link or a copy of the other, or says to read it.
            if (texts.OfType<string>().Any(text => text.Contains("AGENTS.md") || text.ReplaceLineEndings("\n") == rules.ReplaceLineEndings("\n"))) continue;

            var file = Links.Resolve(claudeFiles[index]);
            // A link would need a different path, or lead to rules that serve other folders too.
            if (!Paths.Same(file, claudeFiles[index]) && !Paths.Same(Paths.Parent(file), folder)) continue;
            var lines = TextLines.Of(texts[index]!);
            var reference = index == 1 ? "@../AGENTS.md" : "@AGENTS.md";
            var edit = LineEdit.In(lines, 1, [], lines[0].Length == 0 ? [reference] : [reference, ""]);
            var path = home.ShortPath(claudeFiles[index]);
            yield return new($"unread:{home.ShortPath(folder)}", FindingGroup.Broken, AssetKind.Rules, [AITool.Claude], $"Claude Code skips AGENTS.md in {Paths.Name(folder)}",
                [new(home.ShortPath(agentsFile), FirstLine(rules)), new(path, FirstLine(texts[index]!), AITool.Claude)],
                "When a folder has both files, it only reads CLAUDE.md.",
                [new("fix", "Let CLAUDE.md include AGENTS.md", [FileChange.Editing(path, file, [edit])])],
                "Claude Code docs", new("https://code.claude.com/docs/en/memory#agents-md"), IsClearCut: false);
        }
    }

    /// <summary>The first line that says something.</summary>
    private static string FirstLine(string text)
    {
        List<string> lines = [.. TextLines.Of(text).Select(line => line.Bare()).Where(line => line.Length > 0)];
        return Opening(lines.Find(line => !line.Starts("#") && !line.Starts("<!--") && !line.Starts("---")) ?? lines.FirstOrDefault() ?? "");
    }
}
