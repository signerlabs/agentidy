using System.Text.RegularExpressions;

namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    private VariableFinder Shell => field ??= new(home, variables, machine);

    /// <summary>MCP servers that are on and wait for a key nobody has filled in.</summary>
    private IEnumerable<Finding> MissingKeys()
    {
        List<MCPServer> servers = [.. scan.Servers.Where(server =>
        {
            if (!server.IsOn || server.Agent == AITool.Claude && !Claude.Uses(server) || server.Agent == AITool.Codex && !IsTrusted(server)) return false;
            // Can't start anyway, or gets its keys from another program.
            return ProgramFinder.Program(server) is not { } command
                || programs.IsMissing(command) != true && ProgramName(command) is not ("op" or "doppler" or "dotenv" or "infisical" or "aws-vault" or "direnv" or "mise" or "varlock");
        })];
        return [.. servers.SelectMany(Examples), .. UnsetVariables(servers)];
    }

    /// <summary>Codex leaves a project's own settings alone until the user trusts the project.</summary>
    private bool IsTrusted(MCPServer server) => server.Project is not { } project || new TomlText(string.Join('\n', LinesOf(home[".codex/config.toml"]))).Entries.Any(entry =>
        entry.Key == "trust_level" && entry.Text == "trusted" && entry.Table is ["projects", var key] && HomeFolder.FromKey(key) is { } folder && Paths.IsIn(folder, project));

    private static string ProgramName(string command) => Path.GetFileNameWithoutExtension(command.Split('/', '\\')[^1]).ToLowerInvariant();

    // MARK: Examples from the docs

    /// <summary>Places for a key that are still empty, or still hold what the docs put there.</summary>
    private IEnumerable<Finding> Examples(MCPServer server)
    {
        foreach (var table in server.Agent == AITool.Codex ? new[] { "env", "http_headers" } : ["env", "headers"])
        {
            foreach (var (name, setting) in server.Table.Table(table)?.InOrder ?? [])
            {
                if (setting is not string value || !IsKey(name) || StartOfExample(value) is not { } start) continue;
                // Left empty on purpose, so that a server uses the user's plan and not their key.
                if (value.Length == 0 && IsReserved(name)) continue;

                var isShared = IsInRepository(server);
                IReadOnlyList<FileChange>? changes = isShared ? Moving(name, table, server, start) : Filling(name, table, server, start + FixInput.Mark, value) is { } change ? [change] : null;
                List<FixOption> options = [.. new[] { changes is null ? null : new FixOption("add", "Add the key", changes, new FixInput(name)), ServerSwitch.Option([server]) }.OfType<FixOption>()];
                if (options.Count == 0) continue;
                var project = server.Path == ClaudeFile && server.Project is { } folder ? folder + ":" : "";
                yield return new($"missing-key:{server.Path}:{project}{server.Name}:{name}", FindingGroup.Broken, AssetKind.Mcp, [server.Agent], $"{server.Name} is missing its key",
                    [new(server.Path, server.Agent == AITool.Codex ? $"{name} = \"{value}\"" : $"\"{name}\": \"{value}\"", server.Agent, LineOf(server, name, value))],
                    (value.Length == start.Length ? "The place for the key is still empty." : "There’s still an example where the key belongs.")
                        + (isShared && changes is not null ? " Yours goes into your own settings, as others may get a copy of this file." : ""),
                    options, $"{server.Agent.Name} docs", serverDocs[server.Agent], IsClearCut: false);
            }
        }
    }

    /// <summary>What stands before the example, such as "Bearer ". Null for anything that may be a real key.</summary>
    private static string? StartOfExample(string value)
    {
        var start = Scheme().Match(value).Value;
        return Example().IsMatch(value[start.Length..].Bare()) ? start : null;
    }

    private static bool IsKey(string name) => KeyName().IsMatch(name);

    /// <summary>Puts the key where the example is.</summary>
    private FileChange? Filling(string name, string table, MCPServer server, string with, string instead)
    {
        var lines = LinesOf(server.Url);
        IReadOnlyList<LineEdit>? edits;
        if (server.Agent == AITool.Codex)
        {
            string[] own = ["mcp_servers", server.Name];
            List<(int Line, Group Value)> places = [];
            foreach (var entry in new TomlText(string.Join('\n', lines)).Entries)
            {
                if (!(entry.Key == name && entry.Table.SequenceEqual([.. own, table])) && !(entry.Key == table && entry.Table.SequenceEqual(own))) continue;
                List<Match> values = [.. TomlSetting().Matches(lines[entry.Line - 1]).Where(match => Unquoted(match.Groups[1].Value) == name && Unquoted(match.Groups[2].Value) == instead)];
                if (values.Count == 1) places.Add((entry.Line, values[0].Groups[2]));
            }
            if (places is not [var place]) return null;
            var line = lines[place.Line - 1];
            edits = [LineEdit.In(lines, place.Line, [line], [line.Replacing(place.Value.Index, place.Value.Index + place.Value.Length, $"\"{with}\"")])];
        }
        else
        {
            string[] place = server.Path == ClaudeFile && server.ProjectKey is { } project ? ["projects", project] : [];
            edits = Setting([.. place, "mcpServers", server.Name, table, name], with, server.Url);
        }
        return edits is null ? null : Changing(server.Path, server.Url, edits, instead);
    }

    /// <summary>A shared file only gets the name of a variable. The key goes into the user's own settings.</summary>
    private IReadOnlyList<FileChange>? Moving(string name, string table, MCPServer server, string start)
    {
        if (server.Agent != AITool.Claude) return null;
        var variable = table == "env" ? name : NoName().Replace(server.Name.ToUpperInvariant(), "_") + "_TOKEN";
        if (!VariableName().IsMatch(variable) || IsReserved(variable)) return null;
        // The same name may stand for something else.
        if (!Shell.SeesAll || Shell.Names.Contains(variable) || Claude.Variables.Contains(variable)) return null;
        if (server.Table.Table(table)?.Text(name) is not { } old || Filling(name, table, server, $"{start}${{{variable}}}", old) is not { } file || SettingForClaude(variable, true) is not { } settings) return null;
        return [file, settings];
    }

    /// <summary>In a repository, and not kept out of it.</summary>
    private bool IsInRepository(MCPServer server)
    {
        if (server.Project is not { } project || server.Path == ClaudeFile) return false;
        var parents = home.Folders(project);
        var top = Top(parents);
        return top >= 0 && !IsIgnored(parents.Skip(top), server.Agent switch { AITool.Claude => ".mcp.json", AITool.Codex => ".codex", _ => ".agents" });
    }

    // MARK: Variables

    /// <summary>One place that names a variable.</summary>
    private sealed record Reference(string Name, string Quote, MCPServer Server);

    /// <summary>Variables that nothing on this PC sets, with every server that asks for them.</summary>
    private IEnumerable<Finding> UnsetVariables(List<MCPServer> servers)
    {
        List<Reference> references = [.. servers.SelectMany(References)];
        if (references.Count == 0 || !Shell.SeesAll) return [];
        // Codex leaves names of its own out of this file.
        var file = VariableFinder.NamesIn(string.Join('\n', LinesOf(home[".codex/.env"]))).Where(name => !name.Starts("CODEX_"));
        var known = new Dictionary<AITool, HashSet<string>>
        {
            [AITool.Claude] = new(Shell.Names.Concat(Claude.Variables), StringComparer.OrdinalIgnoreCase), [AITool.Codex] = new(Shell.Names.Concat(file), StringComparer.OrdinalIgnoreCase)
        };
        List<Finding> findings = [];
        foreach (var agent in new[] { AITool.Claude, AITool.Codex })
        {
            foreach (var group in references.Where(one => one.Server.Agent == agent && !known[agent].Contains(one.Name)).GroupBy(one => one.Name).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var name = group.Key;
                List<MCPServer> waiting = [.. group.Select(one => one.Server).Distinct()];
                var isKey = IsKey(name);
                var add = agent == AITool.Claude ? SettingForClaude(name, isKey) : SettingForCodex(name, isKey);
                List<FixOption> options = [.. new[] { add is null ? null : new FixOption("add", isKey ? "Add the key" : "Add the value", [add], new FixInput(name)), ServerSwitch.Option(waiting) }.OfType<FixOption>()];
                if (options.Count == 0) continue;
                findings.Add(new($"missing-key:{agent.RawValue}:{name}", FindingGroup.Broken, AssetKind.Mcp, [agent],
                    waiting.Count == 1 ? $"{waiting[0].Name} is missing {(isKey ? "its key" : "a setting")}" : $"{waiting.Count} servers are missing a {(isKey ? "key" : "setting")}",
                    [.. group.Select(one => new Evidence(one.Server.Path, one.Quote, agent, LineOf(one.Server, name))).Distinct()],
                    $"{(waiting.Count == 1 ? "It asks" : "They ask")} for {name}, and nothing on this PC sets that.", options, $"{agent.Name} docs", serverDocs[agent], IsClearCut: false));
            }
        }
        return findings;
    }

    private static IEnumerable<Reference> References(MCPServer server)
    {
        var table = server.Table;
        var own = table.Table("env") ?? [];
        List<Reference> found = [];
        switch (server.Agent)
        {
            case AITool.Codex:
                if (table.Text("bearer_token_env_var") is { } bearer) found.Add(new(bearer, $"bearer_token_env_var = \"{bearer}\"", server));
                foreach (var (header, value) in table.Table("env_http_headers")?.InOrder ?? []) if (value is string name) found.Add(new(name, $"{header} = \"{name}\"", server));
                foreach (var item in table.List("env_vars") ?? [])
                {
                    var details = item as JsonTable;
                    if ((item as string ?? details?.Text("name")) is not { } name || details?.Text("source") == "remote") continue;
                    // A server may do well without the others it could be given.
                    if (IsKey(name) && !own.ContainsKey(name)) found.Add(new(name, $"env_vars: {name}", server));
                }
                return found.Where(one => one.Name.Length > 0);
            case AITool.Claude:
                foreach (var text in new[] { table.Text("command"), table.Text("url") }.OfType<string>()) found.AddRange(ReferencesIn(text, server));
                // A shell fills in variables of its own.
                if (ProgramName(ProgramFinder.Program(server) ?? "") is not ("sh" or "bash" or "zsh" or "powershell" or "pwsh")) foreach (var text in (table.List("args") ?? []).OfType<string>()) found.AddRange(ReferencesIn(text, server));
                // The server gets these with the rest of its settings, and can fill them in itself.
                found.RemoveAll(one => own.ContainsKey(one.Name));
                foreach (var (key, value) in own.InOrder.Concat((table.Table("headers") ?? []).InOrder)) found.AddRange(ReferencesIn(value as string ?? "", server, key));
                return found;
            default: return [];
        }
    }

    /// <summary>`${NAME}` without a value to fall back on.</summary>
    private static IEnumerable<Reference> ReferencesIn(string text, MCPServer server, string? key = null) =>
        VariableReference().Matches(text).Select(match => match.Groups[1].Value).Where(name => !name.Starts("CLAUDE_") && !usual.Contains(name)).Select(name =>
        {
            // Anything else in there may be private.
            var isPlain = OnlyScheme().IsMatch(text.Replace($"${{{name}}}", ""));
            return new Reference(name, key is not null && isPlain ? $"\"{key}\": \"{text}\"" : $"${{{name}}}", server);
        });

    /// <summary>Set on every PC, or by the shell an agent starts servers with.</summary>
    private static readonly HashSet<string> usual = new(StringComparer.OrdinalIgnoreCase)
    {
        "HOME", "USER", "LOGNAME", "SHELL", "PATH", "PWD", "OLDPWD", "TMPDIR", "LANG", "TERM", "HOSTNAME", "USERPROFILE", "USERNAME", "USERDOMAIN", "HOMEDRIVE", "HOMEPATH", "APPDATA", "LOCALAPPDATA",
        "PROGRAMDATA", "ALLUSERSPROFILE", "PROGRAMFILES", "COMMONPROGRAMFILES", "PUBLIC", "TEMP", "TMP", "COMPUTERNAME", "COMSPEC", "SYSTEMROOT", "SYSTEMDRIVE", "WINDIR", "PATHEXT", "OS", "NUMBER_OF_PROCESSORS", "PROCESSOR_ARCHITECTURE"
    };

    /// <summary>Names that mean something to Claude Code itself. It doesn't send them to servers, and setting them would change more than one server.</summary>
    private static bool IsReserved(string name) => ReservedName().IsMatch(name) || usual.Contains(name);

    // MARK: Changes

    /// <summary>Claude Code hands these to everything it starts.</summary>
    private FileChange? SettingForClaude(string name, bool isKey)
    {
        if (IsReserved(name)) return null;
        string place = home[".claude/settings.json"], file = Links.Resolve(place), path = home.ShortPath(place);
        if (home.DeadTarget(place) is not null) return null;
        if (home.Exists(file)) return Setting(["env", name], FixInput.Mark, file) is { } edits ? Changing(path, file, edits, isKey: isKey) : null;
        var text = JsonText.Of("{}\n")!;
        return text.Set(["env", name], FixInput.Mark) ? Creating(path, file, text.Text, isKey) : null;
    }

    private FileChange? SettingForCodex(string name, bool isKey)
    {
        if (name.Starts("CODEX_") || !AnyVariableName().IsMatch(name)) return null;
        string place = home[".codex/.env"], file = Links.Resolve(place), path = home.ShortPath(place), line = $"{name}='{FixInput.Mark}'";
        if (home.DeadTarget(place) is not null) return null;
        if (!home.Exists(file)) return Creating(path, file, line + "\n", isKey);
        if (TextFile.Read(file) is not { } text) return null;
        // Before the empty text after the last line break, or after a last line without one.
        var lines = TextLines.Of(text.Text);
        return Changing(path, file, [LineEdit.In(lines, lines[^1].Length == 0 ? lines.Count : lines.Count + 1, [], [line])], isKey: isKey);
    }

    private static IReadOnlyList<LineEdit>? Setting(IReadOnlyList<string> place, string value, string file) =>
        TextFile.Read(file)?.Text is { } old && JsonText.Of(old) is { } text && text.Set(place, value) ? LineEdit.Edits(TextLines.Of(old), TextLines.Of(text.Text)) : null;

    private static FileChange Creating(string path, string file, string text, bool isKey) =>
        new(path, [.. TextLines.Of(text).SkipLast(1).Select((line, index) => new DiffLine(index, DiffLineKind.Added, ShownLine(line, "", isKey)))], new FileAction.Create(file, text));

    private static FileChange Changing(string path, string file, IReadOnlyList<LineEdit> edits, string example = "", bool isKey = true) => FileChange.Editing(path, file, edits, line => ShownLine(line, example, isKey));

    /// <summary>How a line looks on screen: with words where the key will be, and with the example, but without any real key.</summary>
    private static string ShownLine(string line, string example, bool isKey)
    {
        line = line.Replace(FixInput.Mark, isKey ? "your key" : "your value");
        if (example.Length > 0)
        {
            foreach (var quoted in new[] { $"\"{example}\"", $"'{example}'" })
            {
                var start = line.At(quoted);
                if (start >= 0) return SecretRemover.Mask(line[..start]) + quoted + SecretRemover.Mask(line[(start + quoted.Length)..]);
            }
        }
        return SecretRemover.Mask(line);
    }

    private static string Unquoted(string text) => text[0] is '"' or '\'' ? text[1..^1] : text;

    /// <summary>Where these words stand in the server's settings.</summary>
    private static int? LineOf(MCPServer server, params string[] words)
    {
        var lines = LinesOf(server.Url);
        if (ServerSwitch.Start(server, lines) is not { } start) return null;
        var index = lines.IndexOf(line => words.All(word => line.Contains(word, StringComparison.Ordinal)), start);
        return index < 0 ? null : index + 1;
    }

    private const RegexOptions AnyCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\A(?:(?:bearer|basic|token)\s+)?", AnyCase)]
    private static partial Regex Scheme();

    [GeneratedRegex(@"\A(?:bearer|basic|token)?\s*\z", AnyCase)]
    private static partial Regex OnlyScheme();

    // Empty. <token>, [your key]. YOUR_API_KEY, paste-token-here. xxx, sk-xxxx, ghp_..., ***. change-me, placeholder.
    [GeneratedRegex(@"\A(?:|<[^<>]+>|\[(?:your|insert|enter|paste|add|api|token|key)[^\[\]]*\]"
        + @"|your[\-_ ].*|your(?:api)?(?:key|token|secret)(?:here)?|(?:insert|enter|paste|replace|put|add)[\-_ ].*(?:key|token|secret|here|with|your).*|.*[\-_ ]here"
        + @"|(?:[a-z0-9]{1,8}[\-_])*(?:x{3,}|\.{3,}|\u2026|\*{3,})|(?:change|replace)[\-_ ]?(?:me|this)|place[\-_ ]?holder|todo|tbd)\z", AnyCase)]
    private static partial Regex Example();

    [GeneratedRegex(@"(?:key|token|secret|password|passwd)\z|[_\-]pat\z|\A(?:proxy-)?authorization\z", AnyCase)]
    private static partial Regex KeyName();

    [GeneratedRegex("""([\w\-]+|"[^"]*"|'[^']*')\s*=\s*("[^"]*"|'[^']*')""")]
    private static partial Regex TomlSetting();

    [GeneratedRegex("[^A-Z0-9]+")]
    private static partial Regex NoName();

    [GeneratedRegex(@"\A[A-Z][A-Z0-9_]*\z")]
    private static partial Regex VariableName();

    [GeneratedRegex(@"\A[A-Za-z_]\w*\z")]
    private static partial Regex AnyVariableName();

    [GeneratedRegex(@"\$\{([A-Z][A-Z0-9_]*)\}")]
    private static partial Regex VariableReference();

    [GeneratedRegex(@"\A(?:ANTHROPIC|CLAUDE|AWS|AZURE|CLOUDSDK|VERTEX|CLOUD_ML|OTEL|DISABLE|BASH)_|_PROXY\z|\A(?:NPM_TOKEN|NODE_OPTIONS|NODE_EXTRA_CA_CERTS|GOOGLE_APPLICATION_CREDENTIALS)\z")]
    private static partial Regex ReservedName();
}
