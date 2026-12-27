using System.Text;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>
/// Collects the setup of a PC: rules about the user, skills, MCP servers and the names of plugins.
/// What belongs to a project stays with the project, and keys stay on this PC.
///
/// A Mac has to understand it too, so paths and texts have forward slashes in it.
/// </summary>
public sealed partial class BackupMaker(HomeFolder home, ScanResult scan)
{
    /// <summary>Things that come back by themselves, and are often large.</summary>
    private static readonly HashSet<string> skippedNames = new(StringComparer.OrdinalIgnoreCase) { ".git", "node_modules", ".venv", "venv", "__pycache__", ".DS_Store", "desktop.ini", "Thumbs.db" };
    private const int LargestFile = 1_000_000;
    private const int LargestSkill = 3_000_000;
    private const int LargestTotal = 7_000_000;

    private readonly HomeText here = new(home.Url);
    private readonly string sharedHome = home.Url.Replace('\\', '/');

    public Backup Backup()
    {
        var left = LargestTotal;
        var rules = Rules();
        left -= rules.Sum(rule => rule.Files.Sum(file => file.Data.Length));
        // Two items may never go to the same place.
        return new(sharedHome, [.. rules.Concat(Skills(left)).Concat(Servers()).Concat(Plugins()).DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase)]);
    }

    // MARK: Rules

    private List<BackupItem> Rules()
    {
        List<(string Url, AITool Agent)> places =
        [
            .. home.MarkdownFiles(home[".claude/rules"]).Prepend(home[".claude/CLAUDE.md"]).Select(url => (url, AITool.Claude)),
            (home[".codex/AGENTS.override.md"], AITool.Codex), (home[".codex/AGENTS.md"], AITool.Codex),
            .. new[] { "GEMINI.md", "AGENTS.md", "config/AGENTS.md", "config/GEMINI.md" }.Select(name => home[".gemini/" + name]).Concat(home.MarkdownFiles(home[".gemini/config/rules"])).Select(url => (url, AITool.Gemini))
        ];
        places.RemoveAll(place => !scan.Installs.ContainsKey(place.Agent) || !IsRules(place.Url));

        // Files that rules pull in with "@path". These may pull in others.
        for (var index = 0; index < places.Count; index++)
        {
            var (url, agent) = places[index];
            if (agent != AITool.Claude || home.Text(url) is not { } text) continue;
            foreach (var file in RuleImports.FilesIn(text, url, home)) if (IsRules(file) && !places.Any(place => Paths.Same(place.Url, file))) places.Add((file, AITool.Claude));
        }

        List<BackupItem> items = [];
        foreach (var (real, urls, agents) in Grouped(places))
        {
            if (home.Text(real) is not { } text) continue;
            var clean = SecretRemover.RemovingCertainKeys(text);
            items.Add(new(AssetKind.Rules, Paths.Name(urls[0]), [.. agents], home.SharedPath(urls[0]))
            {
                Links = [.. urls.Skip(1).Select(home.SharedPath)],
                Files = [new("", Encoding.UTF8.GetBytes(here.Shared(clean, sharedHome)))],
                Missing = clean == text ? [] : [$"A key in {Paths.Name(urls[0])}"]
            });
        }
        return items;
    }

    private bool IsRules(string file) => BackupPlace.IsRules(home.SharedPath(file)) && home.Text(file) is not null;

    /// <summary>Several places may lead to one file. The first one in a folder of the agents becomes the real one on the next PC.</summary>
    private static List<(string Real, IReadOnlyList<string> Urls, ToolSet Agents)> Grouped(IEnumerable<(string Url, AITool Agent)> places) =>
    [
        .. places.GroupBy(place => Links.Resolve(place.Url), Paths.Comparer).Select(group =>
        {
            List<string> urls = [.. group.Select(place => place.Url).Distinct(Paths.Comparer)];
            // Where it really is, when that is one of the places.
            var first = urls.Find(url => Paths.Same(url, group.Key)) ?? urls[0];
            return (group.Key, (IReadOnlyList<string>)[first, .. urls.Where(url => url != first)], ToolSet.Of(group.Select(place => place.Agent)));
        })
    ];

    // MARK: Skills

    private List<BackupItem> Skills(int left)
    {
        List<(string Url, AITool Agent)> places = [];
        foreach (var (folder, agents) in new (string, ToolSet)[] { (".claude/skills", [AITool.Claude]), (".codex/skills", [AITool.Codex]), (".gemini/config/skills", [AITool.Gemini]), (".agents/skills", [AITool.Codex, AITool.Gemini]) })
        {
            foreach (var child in home.Children(home[folder]))
            {
                if (BackupPlace.IsSkill(home.SharedPath(child)) && home.Exists(Paths.Join(child, "SKILL.md"))) places.AddRange(agents.Where(scan.Installs.ContainsKey).Select(agent => (child, agent)));
            }
        }
        List<BackupItem> items = [];
        foreach (var (real, urls, agents) in Grouped(places))
        {
            List<BackupItem.File> files = [];
            List<string> missing = [];
            var size = 0;
            foreach (var path in PathsIn(real, "", missing))
            {
                var url = Paths.Join(real, path);
                var length = Files.Length(url);
                if (IsPrivate(Paths.Name(url)) || length is null or > LargestFile || size + length > LargestSkill || !BackupPlace.IsInside(path))
                {
                    missing.Add(path);
                    continue;
                }
                if (Files.Read(url) is not { } data) continue;
                var file = Cleaned(path, data, missing);
                size += file.Data.Length;
                files.Add(file);
            }
            // Half a skill is worse than none.
            if (!files.Any(file => file.Path == "SKILL.md") || size > left) continue;
            left -= size;
            items.Add(new(AssetKind.Skill, Paths.Name(urls[0]), [.. agents], home.SharedPath(urls[0])) { Links = [.. urls.Skip(1).Select(home.SharedPath)], Files = files, Missing = missing });
        }
        return items;
    }

    private BackupItem.File Cleaned(string path, byte[] data, List<string> missing)
    {
        if (TextFile.From(data) is not { } file) return new(path, data);
        var clean = SecretRemover.RemovingCertainKeys(file.Text);
        if (clean != file.Text) missing.Add($"A key in {path}");
        // These only run on Windows, and not all of their commands take a forward slash.
        if (!WindowsScript().IsMatch(path)) clean = here.Shared(clean, sharedHome);
        return new(path, clean == file.Text ? data : file.With(clean), file.Text.Starts("#!"));
    }

    private IEnumerable<string> PathsIn(string folder, string below, List<string> missing)
    {
        foreach (var child in home.Children(folder))
        {
            var name = Paths.Name(child);
            if (skippedNames.Contains(name)) continue;
            // Every agent looks for exactly this name, and only Windows takes "skill.md" for the same.
            var path = below + (below.Length == 0 && name.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase) ? "SKILL.md" : name);
            if (!home.IsFolder(child))
            {
                if (home.Exists(child)) yield return path;
            }
            // A link to a folder may lead back here, or to something much larger.
            else if (Links.IsLink(child)) missing.Add(path);
            else foreach (var inner in PathsIn(child, path + "/", missing)) yield return inner;
        }
    }

    private static bool IsPrivate(string name) => PrivateName().IsMatch(name) && !Example().IsMatch(name);

    [GeneratedRegex(@"\A\.env|\.(?:pem|p8|p12|pfx|key|keychain|jks)\z|\A(?:id_rsa|id_ed25519|[._]npmrc|[._]netrc)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PrivateName();

    [GeneratedRegex(@"\A\.env.*(?:example|sample|template)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Example();

    [GeneratedRegex(@"\.(?:cmd|bat|ps1|psm1|vbs|reg)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WindowsScript();

    // MARK: MCP servers

    private IEnumerable<BackupItem> Servers()
    {
        foreach (var entry in ServerEntry.All(home, scan.Tools))
        {
            if (entry.Settings.Count == 0) continue;
            var stripper = new KeyStripper(entry.Name);
            var settings = HomeText.InAll(Plainly(stripper.Strip(entry.Settings)), text => here.SharedAlone(text, Core.Backup.HomeMark));
            // A server for a folder outside of the home folder means nothing on another PC.
            var project = entry.Project is { } folder ? home.SharedPath(Paths.Full(folder) ?? folder) : null;
            if (project?.Starts("~/") == false) continue;
            yield return new(AssetKind.Mcp, entry.Name, [entry.Agent], home.SharedPath(entry.Url)) { Project = project, Settings = JsonText.Write(settings), Missing = stripper.Names };
        }
    }

    /// <summary>`cmd /c npx` and `npx` start the same thing, and only one of them works on a Mac.</summary>
    internal static JsonTable Plainly(JsonTable settings)
    {
        if (settings.Text("command")?.ToLowerInvariant() is not ("cmd" or "cmd.exe") || settings.List("args") is not [string option, string program, ..] args || !option.Equals("/c", StringComparison.OrdinalIgnoreCase)) return settings;
        // Only cmd understands these: its own commands, a whole line in one piece, and what joins two commands.
        if (ProgramFinder.IsBuiltIn(program) || program.Any(char.IsWhiteSpace) || args.OfType<string>().Any(arg => arg.IndexOfAny(['&', '|', '<', '>']) >= 0 && !arg.Contains("://"))) return settings;
        return new(settings) { ["command"] = program, ["args"] = new JsonList(args.Skip(2)) };
    }

    // MARK: Plugins

    private IEnumerable<BackupItem> Plugins()
    {
        var codex = home.Text(home[".codex/config.toml"]) is { } text ? new TomlText(text) : null;
        var known = home.Json(home[".claude/plugins/known_marketplaces.json"]) ?? [];

        // Only a place on GitHub means the same on another PC.
        static IEnumerable<string> Add(string marketplace, string command, string? address)
        {
            // This one is there from the start.
            if (marketplace == "claude-plugins-official" && command.Starts("claude")) return [];
            return address is not null && Repository().Match(address) is { Success: true } match ? [$"{command} {match.Groups[1].Value}"] : [];
        }

        foreach (var tool in AITool.AllCases)
        {
            foreach (var name in (scan.Plugins.GetValueOrDefault(tool) ?? new HashSet<string>()).Order(StringComparer.Ordinal))
            {
                // These end up in a terminal. A name with anything else in it is not one of a plugin.
                if (!PluginName().IsMatch(name)) continue;
                var marketplace = name.Split('@').ElementAtOrDefault(1) ?? "";
                IEnumerable<string> commands;
                switch (tool)
                {
                    case AITool.Claude:
                        var source = known.Table(marketplace)?.Table("source");
                        commands = Add(marketplace, "claude plugin marketplace add", source?.Text("repo") ?? source?.Text("url")).Append($"claude plugin install {name}");
                        break;
                    case AITool.Codex:
                        // Comes with Codex itself.
                        if (codex?.Find("source_type", "marketplaces", marketplace)?.Text == "local") continue;
                        commands = Add(marketplace, "codex plugin marketplace add", codex?.Find("source", "marketplaces", marketplace)?.Text).Append($"codex plugin add {name}");
                        break;
                    default: commands = [$"agy plugin install {name}"]; break;
                }
                yield return new(AssetKind.Plugin, name, [tool], tool.RawValue) { Install = string.Join('\n', commands) };
            }
        }
    }

    [GeneratedRegex(@"(?:^|github\.com[/:])([\w.\-]+/[\w.\-]+?)(?:\.git)?/?$")]
    private static partial Regex Repository();

    [GeneratedRegex(@"\A[\w.\-]+(?:@[\w.\-]+)?\z")]
    private static partial Regex PluginName();
}
