namespace AgenTidy.Core;

/// <summary>
/// Finds the installed agents and how they are set up. Only reads, and never starts another program.
///
/// Where each agent looks for its rules, skills and MCP servers:
/// - Claude Code: https://code.claude.com/docs/en/memory, /skills and /mcp
/// - Codex: https://learn.chatgpt.com/docs/agent-configuration/agents-md, /docs/build-skills and /docs/extend/mcp
/// - Antigravity: https://antigravity.google/docs/rules, /skills and /mcp
/// </summary>
public sealed class PCScanner(HomeFolder home, IVariables variables, IMachine? machine = null)
{
    private readonly IMachine machine = machine ?? new NoMachine();

    public ProgramFinder Programs => new(home, machine);

    public ScanResult Scan()
    {
        var result = new ScanResult();
        var programs = Programs;
        var tools = new ToolFinder(home, machine, programs);
        foreach (var tool in AITool.AllCases) if (tools.Installs(tool) is { Count: > 0 } installs) result.Installs[tool] = installs;
        var codex = TextFile.Read(home[".codex/config.toml"]) is { } file ? new TomlText(file.Text) : null;
        result.Projects = Projects(codex);
        AddRules(result, codex);
        AddSkills(result, codex);
        AddServers(result, codex);
        AddPlugins(result, codex);
        result.Findings = new SetupChecker(home, programs, result, variables, machine).Findings();
        result.Visited = [.. result.RuleFiles.Select(rules => rules.Path), .. result.Skills.Select(skill => skill.Path), .. result.Servers.Select(server => server.Path)];
        return result;
    }

    /// <summary>
    /// Only the rules and skills, for the agents and projects an earlier scan found. That is all it
    /// takes to tell what the agents read.
    /// </summary>
    public ScanResult RulesAndSkills(ScanResult like)
    {
        var result = new ScanResult { Installs = new(like.Installs), Projects = like.Projects };
        var codex = home.Toml(home[".codex/config.toml"]);
        AddRules(result, codex);
        AddSkills(result, codex);
        return result;
    }

    // MARK: Rules

    private void AddRules(ScanResult result, TomlText? settings)
    {
        var tools = result.Tools;
        List<RuleFile> files = [];
        // Where each real file is in `files`, so links to one file count once.
        Dictionary<string, int> positions = new(Paths.Comparer);

        void Add(string url, AITool tool)
        {
            if (!tools.Contains(tool)) return;
            var real = home.Real(url);
            if (positions.TryGetValue(real, out var position))
            {
                if (files[position].Agents.Contains(tool)) return;
                files[position] = files[position] with { Agents = files[position].Agents.With([tool]) };
            }
            else if (home.Text(real) is { } content)
            {
                positions[real] = files.Count;
                files.Add(new(home.ShortPath(url), real, [tool], content));
            }
            else return;
            if (!result.RulePlaces.TryGetValue(tool, out var places)) result.RulePlaces[tool] = places = [];
            places.Add(url);
        }

        Add(home[".claude/CLAUDE.md"], AITool.Claude);
        foreach (var rule in home.MarkdownFiles(home[".claude/rules"])) Add(rule, AITool.Claude);
        string[] codexNames = ["AGENTS.override.md", "AGENTS.md"];
        if (FirstWithText(codexNames, home[".codex"]) is { } personal) Add(personal, AITool.Codex);
        foreach (var name in new[] { "AGENTS.md", "GEMINI.md", "config/AGENTS.md", "config/GEMINI.md" }) Add(home[".gemini/" + name], AITool.Gemini);
        foreach (var rule in home.MarkdownFilesRightIn(home[".gemini/config/rules"])) Add(rule, AITool.Gemini);

        // Codex can be told to look for other names too, and to start at something else than a repository.
        string[] projectNames = [.. codexNames, .. settings?.Find("project_doc_fallback_filenames")?.Texts ?? []];
        var tops = settings?.Find("project_root_markers")?.Texts ?? [".git"];
        string[] claudeNames = ["CLAUDE.md", ".claude/CLAUDE.md", "CLAUDE.local.md"];
        var claudeReads = new ClaudeSettings(home, machine, []).InstructionFiles;
        foreach (var project in result.Projects)
        {
            var parents = home.Folders(project);
            // Claude Code only turns to AGENTS.md when there is no CLAUDE.md in the folder or above it, unless a setting says otherwise.
            var readsAgentsFile = claudeReads switch
            {
                "claude-md-and-agents-md" => true,
                "claude-md" or "managed-only" => false,
                _ => !parents.Any(folder => claudeNames.Any(name => home.Exists(Paths.Join(folder, name))))
            };
            string[] names = readsAgentsFile ? [.. claudeNames, "AGENTS.md", ".claude/AGENTS.md"] : claudeNames;
            foreach (var folder in parents)
            {
                foreach (var name in names) Add(Paths.Join(folder, name), AITool.Claude);
                foreach (var rule in home.MarkdownFiles(Paths.Join(folder, ".claude/rules"))) Add(rule, AITool.Claude);
            }

            // Codex leaves out the rules of a project the user said not to trust.
            var codexFolders = IsUntrusted(project, settings) ? [] : FoldersFrom(parents, tops);
            List<string> codexFiles = [.. codexFolders.Select(folder => FirstWithText(projectNames, folder)).OfType<string>()];
            foreach (var rules in codexFiles) Add(rules, AITool.Codex);
            if (tools.Contains(AITool.Codex) && codexFiles.Count > 0) result.CodexReads.Add(codexFiles);

            foreach (var folder in FoldersFrom(parents, [".git"]))
            {
                foreach (var name in new[] { "AGENTS.md", "GEMINI.md", ".agents/AGENTS.md", ".agents/GEMINI.md" }) Add(Paths.Join(folder, name), AITool.Gemini);
                foreach (var rule in home.MarkdownFilesRightIn(Paths.Join(folder, ".agents/rules"))) Add(rule, AITool.Gemini);
            }
        }
        result.RuleFiles = files;
    }

    /// <summary>Codex takes the first of these that has anything in it.</summary>
    private string? FirstWithText(IEnumerable<string> names, string folder) => names.Select(name => Paths.Join(folder, name)).FirstOrDefault(file => home.Text(file) is not null);

    /// <summary>What Codex noted about the project itself counts, or else about the repository it is in.</summary>
    private bool IsUntrusted(string project, TomlText? settings)
    {
        string? Level(string folder) => settings?.Entries.FirstOrDefault(entry =>
            entry.Key == "trust_level" && entry.Table is ["projects", var key] && HomeFolder.FromKey(key) is { } noted && Paths.Same(noted, folder))?.Text;
        return (Level(project) ?? Level(FoldersFrom(home.Folders(project), [".git"]).First())) == "untrusted";
    }

    /// <summary>
    /// The agents start at the top of the repository, or stay in the folder when there is none. In a
    /// repository inside another one, that is the inner one.
    /// </summary>
    private IEnumerable<string> FoldersFrom(IReadOnlyList<string> parents, IReadOnlyList<string> markers)
    {
        var top = parents.ToList().FindLastIndex(folder => markers.Any(marker => home.Exists(Paths.Join(folder, marker))));
        return parents.Skip(top < 0 ? parents.Count - 1 : top);
    }

    // MARK: Skills

    private void AddSkills(ScanResult result, TomlText? settings)
    {
        List<Skill> skills = [];
        Dictionary<string, int> positions = new(Paths.Comparer);
        var off = SkillsCodexLeavesOut(settings);

        void Add(string folder, ToolSet readers, string? project = null)
        {
            var tools = readers.Shared(result.Tools);
            if (tools.IsEmpty) return;
            foreach (var child in home.Children(folder))
            {
                var file = Paths.Join(child, "SKILL.md");
                if (!home.Exists(file)) continue;
                var real = home.Real(child);
                var agents = off.Contains(file) || off.Contains(Paths.Join(real, "SKILL.md")) ? tools.Without([AITool.Codex]) : tools;
                if (agents.IsEmpty) continue;
                if (positions.TryGetValue(real, out var position))
                {
                    var known = skills[position];
                    skills[position] = known with
                    {
                        Agents = known.Agents.With(agents), Places = new Dictionary<string, ToolSet>(known.Places, Paths.Comparer) { [child] = known.Places.GetValueOrDefault(child).With(agents) }
                    };
                }
                else
                {
                    positions[real] = skills.Count;
                    skills.Add(new(Paths.Name(child), home.ShortPath(child), real, agents)
                    {
                        Places = new Dictionary<string, ToolSet>(Paths.Comparer) { [child] = agents }, Project = project, FrontMatter = new(home.Text(file) ?? "")
                    });
                }
            }
        }

        Add(home[".claude/skills"], [AITool.Claude]);
        Add(home[".codex/skills"], [AITool.Codex]);
        Add(home[".gemini/config/skills"], [AITool.Gemini]);
        Add(home[".agents/skills"], [AITool.Codex, AITool.Gemini]);
        foreach (var project in result.Projects)
        {
            foreach (var folder in FoldersFrom(home.Folders(project), [".git"]))
            {
                Add(Paths.Join(folder, ".claude/skills"), [AITool.Claude], folder);
                Add(Paths.Join(folder, ".agents/skills"), [AITool.Codex, AITool.Gemini], folder);
            }
        }
        result.Skills = skills;
        Dictionary<string, DateTimeOffset> use = [];
        foreach (var (name, notes) in home.Json(home[".claude.json"])?.Table("skillUsage") ?? [])
        {
            // Any date a person will see, so that odd numbers don't get in the way.
            if ((notes as JsonTable)?.Number("lastUsedAt") is > 0 and < 32_503_680_000_000 and var time) use[name] = DateTimeOffset.FromUnixTimeMilliseconds((long)time);
        }
        result.SkillUse = use;
    }

    /// <summary>Codex can turn a skill off and leave its folder where it is. The last word on each one counts.</summary>
    private HashSet<string> SkillsCodexLeavesOut(TomlText? settings)
    {
        HashSet<string> off = new(Paths.Comparer);
        for (var index = 0; index < (settings?.Tables.Count ?? 0); index++)
        {
            var table = settings!.Tables[index];
            if (table.Name is not ["skills", "config"]) continue;
            var next = index + 1 < settings.Tables.Count ? settings.Tables[index + 1].Line : int.MaxValue;
            List<TomlText.Entry> block = [.. settings.Entries.Where(entry => entry.Table.SequenceEqual(table.Name) && entry.Line > table.Line && entry.Line < next)];
            if (block.Find(entry => entry.Key == "path")?.Text is not { } path) continue;
            var place = home.Place(path) ?? path;
            if (block.Find(entry => entry.Key == "enabled")?.Value == "false") off.Add(place); else off.Remove(place);
        }
        return off;
    }

    // MARK: MCP servers

    private void AddServers(ScanResult result, TomlText? settings)
    {
        List<MCPServer> servers = [];

        void AddTable(JsonTable? entries, AITool agent, string file, string? project = null, string? key = null)
        {
            foreach (var (name, value) in entries?.InOrder ?? [])
            {
                if (value is not JsonTable entry) continue;
                servers.Add(new(name, agent, home.ShortPath(file), Links.Resolve(file), entry.Text("command"), entry.Flag("disabled") != true, project, JsonText.Write(entry)) { ProjectKey = key });
            }
        }

        void AddToml(TomlText? text, string file, string? project = null)
        {
            if (text is null) return;
            var tables = ServerEntry.CodexServers(text);
            foreach (var name in text.Tables.Select(table => table.Name is ["mcp_servers", var server] ? server : null).OfType<string>().Distinct())
            {
                servers.Add(new(name, AITool.Codex, home.ShortPath(file), Links.Resolve(file), text.Find("command", "mcp_servers", name)?.Text,
                    text.Find("enabled", "mcp_servers", name)?.Value != "false", project, JsonText.Write(tables.Table(name) ?? [])));
            }
        }

        List<string> folders = [.. result.Projects.SelectMany(home.Folders).Distinct(Paths.Comparer)];
        if (result.Installs.ContainsKey(AITool.Claude))
        {
            var file = home[".claude.json"];
            var own = home.Json(file);
            AddTable(own?.Table("mcpServers"), AITool.Claude, file);
            foreach (var (key, project) in own?.Table("projects")?.InOrder ?? []) AddTable((project as JsonTable)?.Table("mcpServers"), AITool.Claude, file, HomeFolder.FromKey(key) ?? key, key);
            foreach (var folder in folders) AddTable(home.Json(Paths.Join(folder, ".mcp.json"))?.Table("mcpServers"), AITool.Claude, Paths.Join(folder, ".mcp.json"), folder);
        }
        if (result.Installs.ContainsKey(AITool.Codex))
        {
            AddToml(settings, home[".codex/config.toml"]);
            foreach (var folder in folders)
            {
                var file = Paths.Join(folder, ".codex/config.toml");
                AddToml(home.Text(file) is { } text ? new TomlText(text) : null, file, folder);
            }
        }
        if (result.Installs.ContainsKey(AITool.Gemini))
        {
            var file = home[".gemini/config/mcp_config.json"];
            AddTable(home.Json(file)?.Table("mcpServers"), AITool.Gemini, file);
            foreach (var folder in folders) AddTable(home.Json(Paths.Join(folder, ".agents/mcp_config.json"))?.Table("mcpServers"), AITool.Gemini, Paths.Join(folder, ".agents/mcp_config.json"), folder);
        }
        result.Servers = servers;
    }

    // MARK: Plugins

    private void AddPlugins(ScanResult result, TomlText? settings)
    {
        if (result.Installs.ContainsKey(AITool.Claude) && home.Json(home[".claude/settings.json"])?.Table("enabledPlugins") is { } plugins)
        {
            result.Plugins[AITool.Claude] = plugins.Where(pair => pair.Value is not false).Select(pair => pair.Key).ToHashSet();
        }
        if (result.Installs.ContainsKey(AITool.Codex) && settings is not null)
        {
            result.Plugins[AITool.Codex] = settings.Tables.Select(table => table.Name is ["plugins", var name] && settings.Find("enabled", "plugins", name)?.Value != "false" ? name : null).OfType<string>().ToHashSet();
        }
        if (result.Installs.ContainsKey(AITool.Gemini))
        {
            List<string> folders = [.. home.Children(home[".gemini/config/plugins"]).Where(home.IsFolder)];
            result.Plugins[AITool.Gemini] = folders.Select(Paths.Name).ToHashSet();
            result.PluginFolders[AITool.Gemini] = folders.ToDictionary(Paths.Name);
        }

        // Claude Code notes where each one is. Codex has a folder for every version, and which one counts is only clear when there is one.
        Dictionary<string, string> claude = [], codex = [];
        var installed = home.Json(home[".claude/plugins/installed_plugins.json"])?.Table("plugins");
        foreach (var name in result.Plugins.GetValueOrDefault(AITool.Claude) ?? new HashSet<string>())
        {
            var path = installed?.List(name)?.OfType<JsonTable>().Select(one => one.Text("installPath")).OfType<string>().FirstOrDefault();
            if (path is not null && HomeFolder.FromKey(path) is { } folder && !HomeFolder.IsAway(folder)) claude[name] = folder;
        }
        foreach (var name in result.Plugins.GetValueOrDefault(AITool.Codex) ?? new HashSet<string>())
        {
            if (name.Split('@') is not [var plugin, var market] || (plugin + market).IndexOfAny(['\\', '/', ':']) >= 0) continue;
            List<string> versions = [.. home.Children(home[$".codex/plugins/cache/{market}/{plugin}"]).Where(home.IsFolder)];
            if (versions.Count == 1) codex[name] = versions[0];
        }
        if (claude.Count > 0) result.PluginFolders[AITool.Claude] = claude;
        if (codex.Count > 0) result.PluginFolders[AITool.Codex] = codex;
    }

    // MARK: Projects

    /// <summary>The folders Claude Code and Codex have been used in, as they noted themselves.</summary>
    private List<string> Projects(TomlText? settings)
    {
        var keys = (home.Json(home[".claude.json"])?.Table("projects")?.InOrder ?? []).Select(pair => pair.Key)
            .Concat((settings?.Tables ?? []).Select(table => table.Name is ["projects", var path] ? path : null).OfType<string>());
        // Checked before anything touches the disk, as a folder on another computer could keep the scan waiting.
        return [.. keys.Select(HomeFolder.FromKey).OfType<string>().Where(folder => home.Reaches(folder) && !IsTemporaryCopy(folder)).Distinct(Paths.Comparer).Where(home.IsFolder).Select(HomeFolder.Spelled)];
    }

    /// <summary>Agents make extra copies of a project to work in. Their rules repeat the project's own.</summary>
    private static bool IsTemporaryCopy(string folder)
    {
        var parts = folder.ToLowerInvariant().Split('\\');
        return parts.Zip(parts.Skip(1)).Any(pair => pair.First is ".claude" or ".codex" && pair.Second == "worktrees");
    }
}
