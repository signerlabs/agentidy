namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Codex stops reading a project's rules after a number of bytes, without saying so.</summary>
    private IEnumerable<Finding> CodexLimit()
    {
        var file = Links.Resolve(home[".codex/config.toml"]);
        var lines = LinesOf(file);
        var entry = new TomlText(string.Join('\n', lines)).Find("project_doc_max_bytes");
        // Zero turns project rules off, on purpose.
        if ((entry is null ? 32 * 1024 : entry.Number) is not (> 0 and var limit)) return [];

        List<Evidence> evidence = [];
        long most = 0;
        foreach (var files in scan.CodexReads)
        {
            long total = 0;
            string? cut = null;
            foreach (var rules in files)
            {
                total += TextFile.Read(rules)?.Data.Length ?? 0;
                if (total > limit) cut ??= rules;
            }
            if (cut is null) continue;
            most = Math.Max(most, total);
            var quote = new Evidence(home.ShortPath(cut), $"{Kilobytes(total)} of rules, only {Kilobytes(limit)} are read", AITool.Codex);
            if (!evidence.Contains(quote)) evidence.Add(quote);
        }
        if (evidence.Count == 0) return [];

        long next = limit;
        while (next < most) next *= 2;
        var line = $"project_doc_max_bytes = {next}";
        // A new one has to stand above the first table.
        var edit = entry is null ? LineEdit.In(lines, 1, [], [line]) : LineEdit.In(lines, entry.Line, [lines[entry.Line - 1]], [line]);
        var path = home.ShortPath(home[".codex/config.toml"]);
        var change = lines.Count == 0 ? FileChange.Single(path, DiffLineKind.Added, line, new FileAction.Create(file, line + "\n")) : FileChange.Editing(path, file, [edit]);
        return [new("codex-limit", FindingGroup.Broken, AssetKind.Rules, [AITool.Codex], "Codex doesn’t read all your rules", [.. evidence.Take(5)],
            $"It stops after {Kilobytes(limit)}. Whatever comes later in these files is left out.",
            [new("fix", $"Raise the limit to {Kilobytes(next)}", [change])], "Codex docs", new("https://learn.chatgpt.com/docs/agent-configuration/agents-md"))];
    }

    private static string Kilobytes(long bytes) => $"{(bytes + 1023) / 1024} KB";
}
