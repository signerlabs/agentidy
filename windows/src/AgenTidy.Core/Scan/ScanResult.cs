namespace AgenTidy.Core;

/// <summary>What a scan of this PC found.</summary>
public sealed class ScanResult
{
    public Dictionary<AITool, IReadOnlyList<ToolInstall>> Installs { get; init; } = [];
    public IReadOnlyList<RuleFile> RuleFiles { get; set; } = [];
    /// <summary>Where each agent comes across its rule files, in the order it looks. A file that two places lead to is listed once.</summary>
    public Dictionary<AITool, List<string>> RulePlaces { get; } = [];
    public IReadOnlyList<Skill> Skills { get; set; } = [];
    public IReadOnlyList<MCPServer> Servers { get; set; } = [];
    /// <summary>Plugins that are turned on, per agent.</summary>
    public Dictionary<AITool, IReadOnlySet<string>> Plugins { get; init; } = [];
    /// <summary>Where the files of those plugins are, for the ones that could be found.</summary>
    public Dictionary<AITool, IReadOnlyDictionary<string, string>> PluginFolders { get; init; } = [];
    /// <summary>When Claude Code last used each skill, by name. The other agents don't note it. Empty when it is unknown.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> SkillUse { get; set; } = new Dictionary<string, DateTimeOffset>();
    /// <summary>The folders the agents have been used in.</summary>
    public IReadOnlyList<string> Projects { get; set; } = [];
    /// <summary>The rules Codex joins together for each project, topmost first.</summary>
    public List<IReadOnlyList<string>> CodexReads { get; } = [];
    /// <summary>What is wrong with all this, as far as that can be told without a language model.</summary>
    public IReadOnlyList<Finding> Findings { get; set; } = [];
    /// <summary>Every place the scan looked in and found, in order.</summary>
    public IReadOnlyList<string> Visited { get; set; } = [];

    public ToolSet Tools => ToolSet.Of(Installs.Keys);
}
