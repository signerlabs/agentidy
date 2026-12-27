using System.Text.RegularExpressions;

namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>A rule file Antigravity doesn't load, and what would change that.</summary>
    private sealed record SkippedRule(string Name, FileChange Change, Evidence Evidence, bool IsClearCut, string Fix, string Why);

    /// <summary>Antigravity skips a file in a rules folder that doesn't say when it applies, without a word.</summary>
    private IEnumerable<Finding> SkippedGeminiRules()
    {
        // Gemini CLI doesn't know these folders.
        if (!scan.Installs.TryGetValue(AITool.Gemini, out var installs) || !installs.Any(install => install.Place == InstallPlace.Desktop) && programs.Find("agy") is null) return [];
        HashSet<string> seen = new(Paths.Comparer);
        List<SkippedRule> skipped = [];
        foreach (var top in scan.Projects.SelectMany(Repository).Select(folder => Paths.Join(folder, ".agents")).Prepend(home[".gemini/config"]))
        {
            // A list next to the folder can leave files out on purpose.
            var list = home.Text(Paths.Join(top, "rules.json")) ?? "";
            foreach (var file in home.Children(Paths.Join(top, "rules")))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (Paths.Extension(file) != "md" || name.ToUpperInvariant() is "AGENTS" or "GEMINI" or "README" || list.Contains(name)) continue;
                if (seen.Add(Links.Resolve(file)) && SkippedRuleAt(file) is { } rule) skipped.Add(rule);
            }
        }
        if (skipped.Count > 3) return [Skipping(skipped, "skipped-rules", $"Gemini skips {skipped.Count} rule files", $"Fix all {skipped.Count}")];
        return skipped.Select(rule => Skipping([rule], $"skipped-rule:{rule.Change.Path}", $"Gemini skips the rules in {rule.Name}", rule.Fix));
    }

    /// <summary>The folders Codex and Antigravity look in: up to the top of the repository, or only this one when there is none.</summary>
    private IEnumerable<string> Repository(string project)
    {
        var parents = home.Folders(project);
        var top = Top(parents);
        return parents.Skip(top < 0 ? parents.Count - 1 : top);
    }

    private static Finding Skipping(IReadOnlyList<SkippedRule> rules, string id, string title, string fix) => new(
        id, FindingGroup.Broken, AssetKind.Rules, [AITool.Gemini], title, [.. rules.Select(rule => rule.Evidence)],
        rules.Count == 1 ? rules[0].Why : "Files in a rules folder have to say when they apply. These don’t, so Gemini never sees them.",
        [new("fix", fix, [.. rules.Select(rule => rule.Change)])],
        "Antigravity docs", new("https://antigravity.google/docs/rules#yaml-frontmatter-and-activation-modes"), IsClearCut: rules.All(rule => rule.IsClearCut));

    /// <summary>Null when the file is fine, or when that isn't certain.</summary>
    private SkippedRule? SkippedRuleAt(string file)
    {
        if (home.Text(file) is not { } text) return null;
        var lines = TextLines.Of(text);
        var block = new FrontMatter(text);
        string path = home.ShortPath(file), real = Links.Resolve(file);
        // Another agent may read the same file through a link.
        var isShared = !Paths.Same(real, file);
        SkippedRule Rule(LineEdit edit, int quote, bool isClearCut, string fix, string why) => new(
            Paths.Name(file), FileChange.Editing(path, real, [edit]), new(path, SecretRemover.Mask(lines[quote].Bare().Prefix(160)), AITool.Gemini, quote + 1), isClearCut && !isShared, fix, why);

        if (block.Text.Length == 0)
        {
            var first = Math.Max(lines.IndexOf(line => !line.IsBlank()), 0);
            // Only the blank lines above may be wrong with this one.
            if (lines[first].Starts("---") && first > 0) return null;
            string[] added = ["---", "trigger: always_on", "---", .. lines[0].Length == 0 ? (string[])[] : [""]];
            return Rule(LineEdit.In(lines, 1, [], added), first, true, "Let it always apply", "Files in this folder have to say when they apply. This one doesn’t, so Gemini never sees it.");
        }

        var end = TextLines.Of(block.Text).Count - 1;
        var index = lines.IndexOf(line => TriggerLine().IsMatch(line), 1);
        if (index < 0 || index >= end)
        {
            var missing = TriggerFor(block, null);
            return Rule(LineEdit.In(lines, 2, [], [$"trigger: {missing.Value}"]), end > 1 ? 1 : 0, missing.IsCertain,
                missing.Value == "always_on" ? "Let it always apply" : "Add the missing line", "Its settings don’t say when it applies, so Gemini never sees it.");
        }
        // Goes on over the next line, or is written in a way that may be fine.
        if (!lines[index].Starts("trigger:") || lines[index + 1].Length > 0 && char.IsWhiteSpace(lines[index + 1][0])) return null;
        var value = YamlComment().Replace(lines[index]["trigger:".Length..], "").Trim(' ', '\t', '"', '\'');
        var trigger = TriggerFor(block, value);
        if (trigger.Value == value) return null;
        return Rule(LineEdit.In(lines, index + 1, [lines[index]], [$"trigger: {trigger.Value}"]), index, trigger.IsCertain,
            trigger.Value == "always_on" ? "Let it always apply" : $"Correct it to {trigger.Value}",
            triggers.Contains(value) ? $"{value} also needs {(value == "glob" ? "globs" : "a description")}. Without it, Gemini skips the file." : $"Gemini doesn’t know {(value.Length == 0 ? "an empty trigger" : value)}, so it skips the file.");
    }

    private static readonly string[] triggers = ["always_on", "model_decision", "glob", "manual"];

    /// <summary>What the file most likely means. Not certain when it asked for something it lacks the rest for.</summary>
    private static (string Value, bool IsCertain) TriggerFor(FrontMatter block, string? name)
    {
        bool Has(params string[] keys) => keys.Any(key => block.Text.Contains("\n" + key) && block.Values.GetValueOrDefault(key) != "");
        var always = block.Values.GetValueOrDefault("alwaysApply");
        if (name is null)
        {
            // Rules from Cursor, taken over the way Antigravity does it: https://antigravity.google/docs/migration/cursor
            if (always != "true" && block.Values.GetValueOrDefault("globs") is { Length: > 0 } globs) return globs[0] is '[' or '-' ? ("always_on", false) : ("glob", true);
            if (always == "false") return (Has("description") ? "model_decision" : "manual", true);
            return ("always_on", !Has("paths"));
        }
        static string Letters(string text) => string.Concat(text.ToLowerInvariant().Where(char.IsLetter));
        var bare = Letters(name);
        var known = triggers.FirstOrDefault(trigger => Letters(trigger) == bare) ?? bare switch { "always" => "always_on", "globs" => "glob", _ => null };
        if (known is null || known == "glob" && !Has("globs", "glob") || known == "model_decision" && !Has("description")) return ("always_on", false);
        return (known, true);
    }

    [GeneratedRegex("""\A["']?trigger["']?\s*:""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TriggerLine();

    [GeneratedRegex(@"\s#.*")]
    private static partial Regex YamlComment();
}
