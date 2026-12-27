namespace AgenTidy.Core;

/// <summary>
/// The skills and MCP servers that a plugin brings along.
/// - Claude Code: https://code.claude.com/docs/en/plugins/manifest-reference
/// - Codex: https://developers.openai.com/plugins/build/plugins
/// - Antigravity: https://antigravity.google/docs/build-plugins
/// </summary>
public sealed class PluginContents
{
    private readonly List<(string Folder, string Name, FrontMatter About)> skills = [];
    private readonly HomeFolder home;

    /// <summary>Such as "office@company". The marketplace is missing for Antigravity.</summary>
    public string Id { get; }
    public string Name => Id.Split('@')[0];
    public IReadOnlyList<(string Folder, string Name, FrontMatter About)> Skills => skills;
    public JsonTable Servers { get; } = [];

    public PluginContents(string id, string folder, AITool agent, HomeFolder home)
    {
        Id = id;
        this.home = home;
        JsonTable? First(params string[] files) => files.Select(file => home.Json(Paths.Join(folder, file))).FirstOrDefault(found => found is not null);
        var own = agent switch
        {
            AITool.Claude => First(".claude-plugin/plugin.json"),
            AITool.Codex => First("plugin.json", ".codex-plugin/plugin.json", ".claude-plugin/plugin.json"),
            _ => First(".antigravity-plugin/plugin.json", "plugin.json")
        };
        if ((own ?? (agent == AITool.Claude ? MarketplaceEntry() : null)) is not { } manifest) return;
        var isPortable = manifest.Text("$schema")?.Contains("agent-plugins.org") == true;

        // Without a manifest of its own, a plugin may be one of several that share a folder. Then only its own skills count.
        IReadOnlyList<string> listed = isPortable ? [] : PathsIn(manifest.Value("skills"));
        foreach (var path in own is null && listed.Count > 0 ? listed : ["skills", .. listed]) AddSkills(Paths.Full(Paths.Join(folder, path)));
        if (agent == AITool.Claude && listed.Count == 0 && !home.Exists(Paths.Join(folder, "skills"))) AddSkill(folder, Name);

        var settings = agent switch
        {
            AITool.Claude => First(".mcp.json"),
            AITool.Codex => First("mcp.json", ".mcp.json"),
            _ => First(isPortable ? "mcp.json" : "mcp_config.json")
        };
        AddServers(settings);
        if (agent == AITool.Gemini) return;
        var declared = manifest.Value("mcpServers");
        foreach (var path in PathsIn(declared)) AddServers(First(path));
        foreach (var table in (declared as JsonList ?? [declared]).OfType<JsonTable>()) AddServers(table);
    }

    private void AddSkills(string? folder)
    {
        if (folder is null) return;
        AddSkill(folder, Paths.Name(folder));
        foreach (var child in home.Children(folder)) AddSkill(child, Paths.Name(child));
    }

    private void AddSkill(string folder, string name)
    {
        if (home.Text(Paths.Join(folder, "SKILL.md")) is { } text) skills.Add((folder, name, new(text)));
    }

    private void AddServers(JsonTable? settings)
    {
        foreach (var (name, server) in settings?.Table("mcpServers") ?? settings ?? []) if (server is JsonTable table) Servers[name] = table;
    }

    /// <summary>One path or a list of them. None may lead out of the plugin.</summary>
    private static IReadOnlyList<string> PathsIn(object? value) =>
        [.. (value as JsonList ?? [value]).OfType<string>().Where(path => path.Length > 0 && !path.Contains("..") && path[0] is not ('/' or '\\') && !path.Contains(':'))];

    private JsonTable? MarketplaceEntry() => Id.Split('@') is not [var name, var market] ? null
        : home.Json(home[$".claude/plugins/marketplaces/{market}/.claude-plugin/marketplace.json"])?.List("plugins")?.OfType<JsonTable>().FirstOrDefault(plugin => plugin.Text("name") == name);
}
