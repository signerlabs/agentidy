namespace AgenTidy.Core;

/// <summary>One rule file, skill, MCP server or plugin in a backup.</summary>
/// <param name="Path">Where it goes, starting with "~/". For an MCP server the settings file it stands in.</param>
public sealed record BackupItem(AssetKind Kind, string Name, IReadOnlyList<AITool> Agents, string Path)
{
    /// <param name="Path">Counted from the folder of the skill. Empty for a rule file.</param>
    /// <param name="IsExecutable">Only means something on a Mac, but has to survive the way over a PC.</param>
    public sealed record File(string Path, byte[] Data, bool IsExecutable = false);

    /// <summary>Other places that lead to the same file or folder.</summary>
    public IReadOnlyList<string> Links { get; init; } = [];
    public IReadOnlyList<File> Files { get; init; } = [];
    /// <summary>The folder an MCP server is limited to, starting with "~/".</summary>
    public string? Project { get; init; }
    /// <summary>The settings of an MCP server as JSON, without keys.</summary>
    public string? Settings { get; init; }
    /// <summary>What had to stay on the other computer: names of keys for a server, files for a skill.</summary>
    public IReadOnlyList<string> Missing { get; init; } = [];
    /// <summary>The commands that put a plugin on another computer, one per line.</summary>
    public string? Install { get; init; }

    public string Id => string.Join('|', Kind.RawValue, Path, Project ?? "", Name);

    // MARK: As JSON. The Mac app reads the same, so every name counts.

    internal JsonTable Table
    {
        get
        {
            static JsonList Texts(IEnumerable<string> texts) => new(texts);
            var table = new JsonTable
            {
                ["kind"] = Kind.RawValue,
                ["name"] = Name,
                ["agents"] = Texts(Agents.Select(agent => agent.RawValue)),
                ["path"] = Path,
                ["links"] = Texts(Links),
                ["files"] = new JsonList(Files.Select(file => new JsonTable { ["path"] = file.Path, ["data"] = Convert.ToBase64String(file.Data), ["isExecutable"] = file.IsExecutable })),
                ["missing"] = Texts(Missing)
            };
            if (Project is not null) table["project"] = Project;
            if (Settings is not null) table["settings"] = Settings;
            if (Install is not null) table["install"] = Install;
            return table;
        }
    }

    internal static BackupItem Read(JsonTable table) => new(
        AssetKind.FromRawValue(table.Need<string>("kind")) ?? throw new FormatException("kind"), table.Need<string>("name"),
        [.. table.NeedList<string>("agents").Select(name => AITool.FromRawValue(name) ?? throw new FormatException("agents"))], table.Need<string>("path"))
    {
        Links = table.NeedList<string>("links"),
        Files = [.. table.NeedList<JsonTable>("files").Select(file => new File(file.Need<string>("path"), Convert.FromBase64String(file.Need<string>("data")), file.Need<bool>("isExecutable")))],
        Missing = table.NeedList<string>("missing"),
        Project = table.May<string>("project"),
        Settings = table.May<string>("settings"),
        Install = table.May<string>("install")
    };
}
