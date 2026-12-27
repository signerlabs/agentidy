namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>Skills and MCP servers that a plugin brings along anyway, and servers that were added twice.</summary>
    private IEnumerable<Finding> PluginRepeats()
    {
        var plugins = scan.PluginFolders.ToDictionary(pair => pair.Key, pair =>
            (IReadOnlyList<PluginContents>)[.. pair.Value.OrderBy(plugin => plugin.Key, StringComparer.Ordinal).Select(plugin => new PluginContents(plugin.Key, plugin.Value, pair.Key, home))]);
        return [.. SkillsInPlugins(plugins), .. ServersInPlugins(plugins), .. ServersAddedTwice()];
    }

    private IEnumerable<Finding> SkillsInPlugins(Dictionary<AITool, IReadOnlyList<PluginContents>> plugins)
    {
        foreach (var skill in scan.Skills)
        {
            if (!skill.Places.Keys.All(IsPersonal) || skill.FrontMatter.Values.GetValueOrDefault("description") is not { Length: > 0 } description) continue;
            Dictionary<AITool, (PluginContents Plugin, string Folder)> found = [];
            foreach (var agent in skill.Agents)
            {
                foreach (var plugin in plugins.GetValueOrDefault(agent, []))
                {
                    if (found.ContainsKey(agent)) break;
                    var same = plugin.Skills.FirstOrDefault(other => (other.About.Values.GetValueOrDefault("name") ?? other.Name) == ShownName(skill) && other.About.Values.GetValueOrDefault("description") == description).Folder;
                    // A plugin can also link to the user's own folder.
                    if (same is not null && !Paths.Same(Links.Resolve(same), skill.Url)) found[agent] = (plugin, same);
                }
            }
            var agents = ToolSet.Of(found.Keys);
            if (agents.IsEmpty || Taking(skill, agents, agents) is not { } changes) continue;
            var first = agents.First();
            yield return new($"plugin-skill:{skill.Path}", FindingGroup.Tidy, AssetKind.Skill, [.. agents], $"The skill {skill.Name} is also in a plugin",
                [new(skill.Path, Summary(skill), skill.Agents.Only), .. agents.Select(agent => new Evidence(home.ShortPath(found[agent].Folder), $"Comes with the plugin {found[agent].Plugin.Name}", agent))],
                $"The plugin {found[first].Plugin.Name} brings the same skill and keeps it up to date.", [new("fix", "Use the plugin’s", changes)],
                $"{first.Name} docs", pluginDocs[first],
                // The own copy may have been changed.
                IsClearCut: found.Values.All(one => IsSame(skill.Url, one.Folder)));
        }
    }

    /// <summary>Claude Code notices this itself and connects once.</summary>
    private IEnumerable<Finding> ServersInPlugins(Dictionary<AITool, IReadOnlyList<PluginContents>> plugins)
    {
        var settings = new TomlText(string.Join('\n', LinesOf(home[".codex/config.toml"])));
        foreach (var server in scan.Servers.Where(server => server.IsOn && server.Agent != AITool.Claude && server.Project is null))
        {
            if (Connection(server.Table) is not { } connection) continue;
            var plugin = plugins.GetValueOrDefault(server.Agent, []).FirstOrDefault(plugin => plugin.Servers.InOrder.Any(pair =>
                pair.Value is JsonTable other && Connection(other) == connection && other.Flag("enabled") != false && other.Flag("disabled") != true
                // With the same name, Codex only starts the user's own.
                && (server.Agent != AITool.Codex || pair.Key != server.Name && settings.Find("enabled", "plugins", plugin.Id, "mcp_servers", pair.Key)?.Value != "false")));
            if (plugin is null || ServerSwitch.Option([server]) is not { } off) continue;
            yield return new($"plugin-server:{server.Path}:{server.Name}", FindingGroup.Tidy, AssetKind.Mcp, [server.Agent], $"{server.Name} runs twice in {server.Agent.Name}",
                [new(server.Path, server.Runs, server.Agent), new($"Plugin {plugin.Name}", server.Runs, server.Agent)],
                $"The plugin {plugin.Name} starts the same server, so {server.Agent.Name} gets all of its tools twice.", [off], $"{server.Agent.Name} docs", pluginDocs[server.Agent], IsClearCut: false);
        }
    }

    /// <summary>One server under two names, both added by the user.</summary>
    private IEnumerable<Finding> ServersAddedTwice()
    {
        var own = scan.Servers.Where(server => server.IsOn && (server.Path == ClaudeFile || server.Project is null && server.Path is @"~\.codex\config.toml" or @"~\.gemini\config\mcp_config.json") && Connection(server.Table) is not null);
        foreach (var group in own.GroupBy(server => (server.Agent, Project: server.Project?.ToLowerInvariant(), server.Settings)))
        {
            List<MCPServer> servers = [.. group];
            if (servers.Count < 2 || ServerSwitch.Option(servers[1..]) is not { } off) continue;
            var place = servers[0].Path + (servers[0].Project is { } project ? ":" + project : "");
            var agent = servers[0].Agent;
            yield return new($"same-server:{place}:{string.Join(':', servers.Select(server => server.Name))}", FindingGroup.Tidy, AssetKind.Mcp, [agent],
                servers.Count == 2 ? $"{servers[0].Name} and {servers[1].Name} are the same server" : $"{servers.Count} servers are the same one",
                [.. servers.Select(server => new Evidence(server.Path, $"{server.Name}: {server.Runs}", agent))],
                $"All of their settings match, so {agent.Name} gets the same tools under both names.", [off], $"{agent.Name} docs", serverDocs[agent], IsClearCut: false);
        }
    }

    /// <summary>Everything that decides what a server runs and with which keys. Null when that depends on where it stands.</summary>
    private static string? Connection(JsonTable settings)
    {
        string[] beside = ["type", "enabled", "disabled", "required", "description", "timeout", "timeoutSeconds", "startup_timeout_sec", "tool_timeout_sec"];
        var own = new JsonTable(settings.Where(pair => !beside.Contains(pair.Key) && pair.Value is not (JsonList { Count: 0 } or JsonTable { Count: 0 })));
        if (own.Remove("serverUrl", out var address)) own["url"] = address;
        if (own.Text("command") is null && own.Text("url") is null) return null;
        var text = Json.Write(own);
        return new[] { "\"./", "\"../", "\".\\\\", "\"..\\\\", "${" }.Any(text.Contains) ? null : text;
    }

    private static readonly IReadOnlyDictionary<AITool, Uri> pluginDocs = new Dictionary<AITool, Uri>
    {
        [AITool.Claude] = new("https://code.claude.com/docs/en/plugins"),
        [AITool.Codex] = new("https://learn.chatgpt.com/docs/plugins"),
        [AITool.Gemini] = new("https://antigravity.google/docs/plugins")
    };
}
