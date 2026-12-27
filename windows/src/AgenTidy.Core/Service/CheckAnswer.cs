namespace AgenTidy.Core;

/// <summary>The answer to a check, once every quote and every change in it was found in what was sent.</summary>
public static class CheckAnswer
{
    /// <param name="Asset">What it is mostly about.</param>
    public sealed record Problem(
        string Id, string Kind, AssetKind? Asset, string Title, string Why, ToolSet Agents, Source? Source, IReadOnlyList<Quote> Evidence, IReadOnlyList<Option> Options);

    public sealed record Source(string Title, Uri Url);

    /// <param name="Line">Null for an MCP server.</param>
    public sealed record Quote(string Path, int? Line, string Text);

    /// <param name="SetAside">Skills to take out of use, by the path of their SKILL.md.</param>
    public sealed record Option(string Id, string Title, IReadOnlyList<Change> Changes)
    {
        public IReadOnlyList<string> SetAside { get; init; } = [];
        public IReadOnlyList<ServerName> TurnOff { get; init; } = [];
    }

    /// <summary>The lines from `Line` on that go, and the ones that take their place.</summary>
    public sealed record Change(string Path, int Line, IReadOnlyList<string> Removed, IReadOnlyList<string> Added)
    {
        internal bool Overlaps(Change other) => Path == other.Path && Line < other.Line + other.Removed.Count && other.Line < Line + Removed.Count;
    }

    public sealed record ServerName(string Name, AITool Agent, string Path);

    // MARK: For the user

    /// <summary>Null when its fixes don't fit the files they are for.</summary>
    public static Finding? Finding(Problem problem, CheckInput input, HomeFolder home)
    {
        List<FixOption> options = [.. problem.Options.Select(option => Fix(option, input, home)).OfType<FixOption>()];
        if (options.Count == 0) return null;
        ToolSet Readers(string path) => input.Files.FirstOrDefault(file => file.Path == path)?.Agents ?? input.Skills.FirstOrDefault(skill => CheckInput.PathOf(skill) == path)?.Agents ?? [];
        return new(
            // Numbered from one, and the next check starts over.
            Guid.NewGuid().ToString(), problem.Kind is "conflict" or "overlap" ? FindingGroup.Conflict : FindingGroup.Tidy, problem.Asset ?? AssetKind.Rules, [.. problem.Agents], problem.Title,
            [.. problem.Evidence.Select(quote => new Evidence(quote.Path, quote.Text, Readers(quote.Path).Only, quote.Line))], problem.Why, options,
            problem.Source?.Title, problem.Source?.Url, NeedsAI: true, IsClearCut: false);
    }

    /// <summary>Null unless every line to be replaced stands in the file, exactly where the answer says. Half a fix is worse than none.</summary>
    private static FixOption? Fix(Option option, CheckInput input, HomeFolder home)
    {
        List<FileChange> changes = [];
        // One box per file, its changes from top to bottom.
        foreach (var group in option.Changes.GroupBy(change => change.Path))
        {
            string url, text;
            if (input.Files.FirstOrDefault(file => file.Path == group.Key) is { } rules) (url, text) = (rules.Url, rules.Content);
            else if (input.Skills.FirstOrDefault(skill => CheckInput.PathOf(skill) == group.Key) is { } skill)
            {
                url = Paths.Join(skill.Url, "SKILL.md");
                if (TextFile.Read(url) is not { } file) return null;
                text = file.Text;
            }
            else return null;
            var lines = TextLines.Of(text);
            List<LineEdit> edits = [];
            foreach (var change in group.OrderBy(change => change.Line))
            {
                var start = change.Line - 1;
                if (start < 0 || change.Removed.Count == 0 || !lines.Skip(start).Take(change.Removed.Count).SequenceEqual(change.Removed)) return null;
                edits.Add(LineEdit.In(lines, change.Line, change.Removed, change.Added));
            }
            changes.Add(FileChange.Editing(group.Key, url, edits));
        }
        foreach (var path in option.SetAside)
        {
            if (input.Skills.FirstOrDefault(skill => CheckInput.PathOf(skill) == path) is not { } skill) return null;
            changes.AddRange(SkillShelf.SettingAside(skill, home));
        }
        foreach (var name in option.TurnOff)
        {
            List<MCPServer> named = [.. input.Servers.Where(server => server.Name == name.Name && server.Agent == name.Agent && server.Path == name.Path)];
            // Two changes to one file at a time would get in each other's way.
            if (named.Count != 1 || ServerSwitch.TurningOff(named[0]) is not { } off || changes.Any(change => change.Path == off.Change.Path)) return null;
            changes.Add(off.Change);
        }
        return changes.Count == 0 ? null : new(option.Id, option.Title, changes);
    }
}
