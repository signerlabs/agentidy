using System.Text.RegularExpressions;

namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Keys in a project's `.mcp.json`, which is made to be shared.</summary>
    private IEnumerable<Finding> KeysInProjects()
    {
        if (!Has(AITool.Claude)) return [];
        var known = new VariableFinder(home, variables, machine).Names;
        return Folders.Select(folder => KeysIn(folder, known)).OfType<Finding>();
    }

    private Finding? KeysIn(string folder, IReadOnlySet<string> known)
    {
        var file = Paths.Join(folder, ".mcp.json");
        if (!IsShared(file, folder)) return null;
        var path = home.ShortPath(file);
        var lines = LinesOf(file);
        List<LineEdit> edits = [];
        List<Evidence> evidence = [];
        List<FileAction.SetVariable> keys = [];
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (Variable().Match(line) is not { Success: true } match || SecretRemover.Clean(line) == line) continue;
            var name = match.Groups[2].Value;
            // Somewhere else the same name may stand for another key.
            if (known.Contains(name) || keys.Exists(key => key.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return null;
            edits.Add(LineEdit.In(lines, index + 1, [line], [$"{match.Groups[1].Value}${{{name}}}{match.Groups[4].Value}"]));
            evidence.Add(new(path, SecretRemover.Mask(line.Bare()), AITool.Claude, index + 1));
            keys.Add(new(name, match.Groups[3].Value));
        }
        if (edits.Count == 0) return null;
        return new($"key:{path}", FindingGroup.Tidy, AssetKind.Mcp, [AITool.Claude], edits.Count == 1 ? "A key in a shared file" : $"{edits.Count} keys in a shared file", evidence,
            $"Anyone with a copy of {Paths.Name(folder)} gets it. If it was ever pushed, get a new one too. The fix works in new Terminal windows.",
            [new("fix", "Move it to your own settings",
            [
                FileChange.Editing(path, Links.Resolve(file), edits),
                .. keys.Select(key => FileChange.Single(FileChange.Variables, DiffLineKind.Added, $"{key.Name}=••••••••", key))
            ])],
            "Claude Code docs", new("https://code.claude.com/docs/en/mcp#environment-variable-expansion-in-mcp-json"), IsClearCut: false);
    }

    [GeneratedRegex("""\A(\s*"([A-Z][A-Z0-9_]*)"\s*:\s*")([^"\\$'%]+)(",?\s*)\z""")]
    private static partial Regex Variable();

    /// <summary>Keys in rules, which go to the model with everything else.</summary>
    private IEnumerable<Finding> KeysInRules()
    {
        foreach (var file in scan.RuleFiles)
        {
            var lines = TextLines.Of(file.Content);
            List<LineEdit> edits = [];
            for (var index = 0; index < lines.Count; index++)
            {
                var cleaned = SecretRemover.ReplacingKnownKeys(lines[index], "[ask me for this key]");
                if (cleaned != lines[index]) edits.Add(LineEdit.In(lines, index + 1, [lines[index]], [cleaned]));
            }
            if (edits.Count == 0) continue;
            yield return new($"key:{file.Path}", FindingGroup.Tidy, AssetKind.Rules, [.. file.Agents], edits.Count == 1 ? "A key in your rules" : $"{edits.Count} keys in your rules",
                [.. edits.Select(edit => new Evidence(file.Path, SecretRemover.Mask(edit.Removed[0].Bare()), file.Agents.Only, edit.Line))],
                "Your agent sends it to the model in every conversation, and anyone with a copy of this file has it.",
                [new("fix", "Take it out", [FileChange.Editing(file.Path, file.Url, edits)])], IsClearCut: false);
        }
    }

    /// <summary>In a repository, and not kept out of it.</summary>
    private bool IsShared(string file, string folder)
    {
        if (!home.Exists(file)) return false;
        List<string> parents = [.. home.Folders(folder)];
        var top = parents.FindLastIndex(parent => home.Exists(Paths.Join(parent, ".git")));
        return top >= 0 && !IsIgnored(parents.Skip(top), ".mcp.json");
    }
}
