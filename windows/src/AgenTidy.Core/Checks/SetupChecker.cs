namespace AgenTidy.Core;

/// <summary>
/// Finds what is wrong with a setup without a language model. Every finding comes with a fix, and
/// anything uncertain is left out: a false alarm costs more trust than a missed problem.
/// </summary>
public sealed partial class SetupChecker(HomeFolder home, ProgramFinder programs, ScanResult scan, IVariables variables, IMachine machine)
{
    public IReadOnlyList<Finding> Findings() =>
    [
        .. MissingPrograms(), .. MissingKeys(), .. CodexLimit(), .. UnreadRules(), .. SkippedGeminiRules(), .. MissingImports(), .. UnseenSkills(), .. DeadLinks(),
        .. RepeatedSkills(), .. KeysInProjects(), .. KeysInRules(), .. RepeatedRules(), .. PluginRepeats(), .. UnusedSkills(DateTimeOffset.Now)
    ];

    // MARK: Shared

    private const string ClaudeFile = @"~\.claude.json";

    /// <summary>Every folder the agents have been used in, and the folders above.</summary>
    private IReadOnlyList<string> Folders => field ??= [.. scan.Projects.SelectMany(home.Folders).Distinct(Paths.Comparer)];

    private ClaudeSettings Claude => field ??= new(home, machine, Folders);

    private bool Has(AITool agent) => scan.Installs.ContainsKey(agent);

    private static IReadOnlyList<string> LinesOf(string url) => TextFile.Read(url) is { } file ? TextLines.Of(file.Text) : [];

    private static string Opening(string text) => SecretRemover.Mask(text.Length > 160 ? text.Prefix(160) + "…" : text);

    private static readonly IReadOnlyDictionary<AITool, Uri> serverDocs = new Dictionary<AITool, Uri>
    {
        [AITool.Claude] = new("https://code.claude.com/docs/en/mcp"),
        [AITool.Codex] = new("https://learn.chatgpt.com/docs/extend/mcp"),
        [AITool.Gemini] = new("https://antigravity.google/docs/mcp")
    };

    /// <summary>The top of the repository a folder is in. Negative when there is none.</summary>
    private int Top(IReadOnlyList<string> parents) => parents.ToList().FindLastIndex(folder => home.Exists(Paths.Join(folder, ".git")));

    private bool IsIgnored(IEnumerable<string> folders, string name) => folders.Any(folder => home.Text(Paths.Join(folder, ".gitignore"))?.Contains(name) == true);
}
