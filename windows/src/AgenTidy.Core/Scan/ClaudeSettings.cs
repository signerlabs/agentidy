namespace AgenTidy.Core;

/// <summary>
/// What Claude Code's settings say about variables, servers and skills, for the user and for single folders.
/// https://code.claude.com/docs/en/settings-reference
/// </summary>
public sealed class ClaudeSettings
{
    /// <summary>Settings that count everywhere.</summary>
    private readonly List<JsonTable> general;
    /// <summary>Settings of the folders it was used in, and the folders above.</summary>
    private readonly List<(string Path, JsonTable Settings)> folders;
    /// <summary>What it notes about each of these folders itself. One folder can be there twice, as "c:/" and "C:/".</summary>
    private readonly List<(string Path, JsonTable Settings)> notes;

    public ClaudeSettings(HomeFolder home, IMachine machine, IReadOnlyList<string> folders)
    {
        // What stands in the registry counts instead of the file.
        // https://code.claude.com/docs/en/managed-settings#where-each-mechanism-stores-the-policy
        var managed = Json.Table(machine.ClaudePolicy) ?? (machine.ProgramFiles is { } programs ? home.Json(Paths.Join(programs, "ClaudeCode/managed-settings.json")) : null);
        general = [.. new[] { home.Json(home[".claude/settings.json"]), managed }.OfType<JsonTable>()];
        this.folders = [.. folders.SelectMany(folder => new[] { ".claude/settings.json", ".claude/settings.local.json" }
            .Select(name => home.Json(Paths.Join(folder, name))).OfType<JsonTable>().Select(settings => (folder, settings)))];
        notes = [.. (home.Json(home[".claude.json"])?.Table("projects") ?? []).Where(pair => pair.Value is JsonTable).Select(pair => (HomeFolder.FromKey(pair.Key) ?? pair.Key, (JsonTable)pair.Value!))];
    }

    private IEnumerable<JsonTable> All => general.Concat(folders.Select(folder => folder.Settings));

    /// <summary>The variables it sets for itself and for everything it starts.</summary>
    public IReadOnlySet<string> Variables => All.SelectMany(settings => settings.Table("env")?.Keys ?? Enumerable.Empty<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Skills that are turned off, or that it only sees by name.</summary>
    public IReadOnlySet<string> QuietSkills => All.SelectMany(settings => settings.Table("skillOverrides") ?? []).Where(pair => pair.Value as string != "on").Select(pair => pair.Key).ToHashSet();

    /// <summary>How each skill is listed where the settings say so: "name-only", "user-invocable-only" or "off".</summary>
    public IReadOnlyDictionary<string, string> SkillListing
    {
        get
        {
            Dictionary<string, string> listing = [];
            foreach (var (name, value) in All.SelectMany(settings => settings.Table("skillOverrides") ?? []))
            {
                if (value is string text && text != "on") listing.TryAdd(name, text);
            }
            return listing;
        }
    }

    /// <summary>
    /// Whether it reads CLAUDE.md, AGENTS.md or both, where the user chose. It ignores this in a project's settings.
    /// https://code.claude.com/docs/en/memory#choose-which-instruction-files-load
    /// </summary>
    // What an organization set comes last here, and wins.
    public string? InstructionFiles => general.AsEnumerable().Reverse()
        .SelectMany(settings => new[] { "cc-plugin-agents-md@builtin", "agents-md@builtin" }.Select(name => settings.Table("pluginConfigs")?.Table(name)?.Table("options")?.Text("instructionFiles")))
        .FirstOrDefault(value => value is not null);

    /// <summary>False for a server that was turned off or never approved.</summary>
    public bool Uses(MCPServer server)
    {
        bool Lists(JsonTable settings, string key) => settings.Texts(key).Contains(server.Name);
        if (general.SelectMany(settings => settings.List("deniedMcpServers") ?? []).OfType<JsonTable>().Any(one => one.Text("serverName") == server.Name)) return false;
        // Only off for good when it's off in every folder.
        if (server.Project is not { } project) return notes.Count == 0 || !notes.All(note => Lists(note.Settings, "disabledMcpServers"));
        List<JsonTable> own = [.. notes.Where(note => Paths.Same(note.Path, project)).Select(note => note.Settings)];
        if (!Paths.Name(server.Path).Equals(".mcp.json", StringComparison.OrdinalIgnoreCase)) return !own.Any(settings => Lists(settings, "disabledMcpServers"));
        // A server that came with a project waits for the user's approval.
        List<JsonTable> near = [.. general, .. folders.Where(folder => Paths.IsIn(folder.Path, project)).Select(folder => folder.Settings), .. own];
        return !near.Any(settings => Lists(settings, "disabledMcpjsonServers"))
            && near.Any(settings => settings.Flag("enableAllProjectMcpServers") == true || Lists(settings, "enabledMcpjsonServers"));
    }
}
