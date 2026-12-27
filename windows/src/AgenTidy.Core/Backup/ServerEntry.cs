using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>One MCP server with all its settings, as an agent keeps it outside of any project's own files.</summary>
/// <param name="Url">The settings file.</param>
/// <param name="Project">The only folder Claude Code uses it in, if it is limited to one. Spelled the way the settings do.</param>
public sealed partial record ServerEntry(string Name, AITool Agent, string Url, string? Project, JsonTable Settings)
{
    // MARK: Reading

    public static IReadOnlyList<ServerEntry> All(HomeFolder home, ToolSet tools)
    {
        List<ServerEntry> entries = [];
        void Add(JsonTable? servers, AITool agent, string url, string? project = null)
        {
            foreach (var (name, settings) in servers?.InOrder ?? []) if (settings is JsonTable table) entries.Add(new(name, agent, url, project, table));
        }
        if (tools.Contains(AITool.Claude))
        {
            var url = File(AITool.Claude, home);
            var settings = home.Json(url);
            Add(settings?.Table("mcpServers"), AITool.Claude, url);
            foreach (var (project, own) in settings?.Table("projects")?.InOrder ?? []) Add((own as JsonTable)?.Table("mcpServers"), AITool.Claude, url, project);
        }
        if (tools.Contains(AITool.Codex))
        {
            var url = File(AITool.Codex, home);
            Add(TextFile.Read(url) is { } file ? CodexServers(new TomlText(file.Text)) : null, AITool.Codex, url);
        }
        if (tools.Contains(AITool.Gemini))
        {
            var url = File(AITool.Gemini, home);
            Add(home.Json(url)?.Table("mcpServers"), AITool.Gemini, url);
        }
        return entries;
    }

    public static string File(AITool agent, HomeFolder home) => agent switch
    {
        AITool.Claude => home[".claude.json"],
        AITool.Codex => home[".codex/config.toml"],
        _ => home[".gemini/config/mcp_config.json"]
    };

    public static JsonTable CodexServers(TomlText text)
    {
        var servers = new JsonTable();
        JsonTable Server(string name)
        {
            if (servers.Table(name) is { } known) return known;
            var server = new JsonTable();
            servers[name] = server;
            return server;
        }
        foreach (var table in text.Tables) if (table.Name is ["mcp_servers", var name, ..]) Server(name);
        foreach (var entry in text.Entries)
        {
            if (entry.Table is not ["mcp_servers", var name, ..] || !TomlValue.TryRead(entry.Value, out var value)) continue;
            var table = Server(name);
            foreach (var key in entry.Table.Skip(2))
            {
                if (table.Table(key) is not { } inner) table[key] = inner = [];
                table = inner;
            }
            table[entry.Key] = value;
        }
        return servers;
    }

    // MARK: Writing

    /// <summary>Puts servers into a settings file and leaves the rest of it alone. Null when the file can't be understood.</summary>
    public static FileAction? Putting(IReadOnlyList<ServerEntry> entries, string url, HomeFolder home)
    {
        var old = TextFile.Read(url)?.Text;
        if (old is null && home.Exists(url)) return null;
        if ((Paths.Extension(url) == "toml" ? Toml(old ?? "", entries) : InJson(old ?? "", entries)) is not { } text) return null;
        return old is null ? new FileAction.Create(url, text) : new FileAction.Edit(url, LineEdit.Edits(TextLines.Of(old), TextLines.Of(text)));
    }

    private static string? InJson(string old, IReadOnlyList<ServerEntry> entries)
    {
        if (JsonText.Of(old.IsBlank() ? "{}\n" : old) is not { } text) return null;
        IReadOnlyList<string> projects = [.. Core.Json.Table(text.Text)?.Table("projects")?.Keys.ToArray() ?? []];
        foreach (var entry in entries)
        {
            // Claude Code writes these with forward slashes. One that is there already may differ in upper and lower case.
            IReadOnlyList<string> place = entry.Project is { } project
                ? ["projects", projects.FirstOrDefault(key => Paths.Full(key) is { } known && Paths.Full(project) is { } wanted && Paths.Same(known, wanted)) ?? project.Replace('\\', '/')]
                : [];
            if (!text.Set([.. place, "mcpServers", entry.Name], entry.Settings)) return null;
        }
        return text.Text;
    }

    private static string? Toml(string old, IReadOnlyList<ServerEntry> entries)
    {
        List<string> lines = [.. TextLines.Of(old)];
        foreach (var entry in entries)
        {
            string[] name = ["mcp_servers", entry.Name];
            var tables = new TomlText(string.Join('\n', lines)).Tables;
            // Backwards, so the numbers of the lines above still hold.
            for (var index = tables.Count - 1; index >= 0; index--)
            {
                var table = tables[index];
                if (!table.Name.Take(2).SequenceEqual(name)) continue;
                var end = index + 1 < tables.Count ? tables[index + 1].Line - 1 : lines.Count;
                // Blank lines and comments above the next table belong to that one.
                while (end > table.Line && (lines[end - 1].IsBlank() || lines[end - 1].Starts("#"))) end--;
                var start = table.Line - 1;
                lines.RemoveRange(start, end - start);
                // Without a gap where it was.
                if (start > 0 && start < lines.Count && lines[start - 1].IsBlank() && lines[start].IsBlank()) lines.RemoveAt(start);
            }
            // Written in one line at the top of the file, where a table can't take over.
            if (new TomlText(string.Join('\n', lines)).Entries.Any(one => one.Table.Append(one.Key).Take(2).SequenceEqual(name))) return null;
            while (lines.Count > 0 && lines[^1].IsBlank()) lines.RemoveAt(lines.Count - 1);
            if (lines.Count > 0) lines.Add("");
            lines.AddRange([.. TomlValue.Write(entry.Settings, name).Split('\n'), ""]);
        }
        return string.Join('\n', lines);
    }

    // MARK: Showing

    /// <summary>The whole command it runs, or its address.</summary>
    public static string Runs(JsonTable settings)
    {
        if (settings.Text("command") is { } command)
        {
            return string.Join(' ', (settings.List("args") ?? []).Select(item => item as string ?? Core.Json.Write(item)).Prepend(command).Select(part => NeedsQuotes().IsMatch(part) ? $"'{part}'" : part));
        }
        return settings.Text("url") ?? settings.Text("serverUrl") ?? settings.Text("httpUrl") ?? "";
    }

    [GeneratedRegex("""[\s"']""")]
    private static partial Regex NeedsQuotes();
}
