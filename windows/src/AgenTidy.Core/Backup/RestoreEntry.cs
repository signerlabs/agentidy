using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>One thing from a backup and what bringing it to this PC would mean.</summary>
/// <param name="Place">Where it goes on this PC, starting with "~".</param>
/// <param name="State">How it compares with what is here.</param>
public sealed partial record RestoreEntry(BackupItem Item, string Place, RestoreEntry.Standing State)
{
    public enum Standing
    {
        New,
        /// <summary>Already here, word for word.</summary>
        Same,
        /// <summary>Something else is in its place. That stays, unless the user picks the one from the backup.</summary>
        Different
    }

    /// <summary>Empty for MCP servers, which go into a settings file together, and for plugins, which their agent has to install.</summary>
    public IReadOnlyList<FileAction> Actions { get; init; } = [];
    /// <summary>False when none of the agents that use it is on this PC.</summary>
    public bool HasAgent { get; init; } = true;
    /// <summary>False for an MCP server that is limited to a folder this PC doesn't have.</summary>
    public bool HasProject { get; init; } = true;
    /// <summary>Places that get a copy, because Windows doesn't let this user link to a file.</summary>
    public IReadOnlyList<string> Copies { get; init; } = [];

    public string Id => Item.Id + "|" + Place;

    /// <summary>
    /// The whole command or address of an MCP server, with everything that changes what it does.
    /// The user has to see it before it can run here.
    /// </summary>
    public string Runs
    {
        get
        {
            if (Json.Table(Item.Settings) is not { } settings) return "";
            var text = ServerEntry.Runs(settings);
            if (settings.Value("command") is not null && settings.Table("env") is { } variables)
            {
                // Those that are keys have a field of their own.
                text = string.Join(' ', variables.Select(pair => $"{pair.Key}={pair.Value as string ?? Json.Write(pair.Value)}").Where(one => !one.Contains("{{key:")).Order(StringComparer.Ordinal).Append(text));
            }
            // A program Claude Code asks for the headers.
            if (settings.Text("headersHelper") is { } helper) text += "\n" + helper;
            return KeyStripper.ReplacingMarks(text.Replace(Backup.HomeMark, "~"), name => $"<{name}>");
        }
    }

    /// <summary>Files in a skill that an agent may run, or that have commands in them which run on their own.</summary>
    public IReadOnlyList<string> Scripts => Item.Kind != AssetKind.Skill ? []
        : [.. Item.Files.Where(file => file.IsExecutable || Script().IsMatch(file.Path) || RunsCommands(file)).Select(file => file.Path)];

    /// <summary>The keys to fill in before this server can work.</summary>
    public IReadOnlyList<string> Keys => Item.Kind == AssetKind.Mcp ? Item.Missing : [];

    public bool CanRestore => State != Standing.Same && HasProject && Item.Kind != AssetKind.Plugin;

    /// <summary>
    /// Hooks at the top of a skill, and lines like "!`git status`".
    /// https://code.claude.com/docs/en/skills#inject-dynamic-context
    /// </summary>
    private static bool RunsCommands(BackupItem.File file) =>
        file.Path.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase) && TextFile.From(file.Data)?.Text is { } text
        && (Command().IsMatch(text) || Hooks().IsMatch(new FrontMatter(text).Text));

    [GeneratedRegex(@"\.(?:sh|py|js|mjs|cjs|ts|rb|pl|swift|ps1|psm1|cmd|bat|exe|com|vbs|wsf|msi|scr)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Script();

    [GeneratedRegex(@"!`[^`\n]+`|^```!", RegexOptions.Multiline)]
    private static partial Regex Command();

    [GeneratedRegex("^hooks:", RegexOptions.Multiline)]
    private static partial Regex Hooks();
}
