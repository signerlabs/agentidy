using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Turns an MCP server off in the settings file it stands in.</summary>
public static partial class ServerSwitch
{
    /// <summary>What to show and do for it. Null when its place in the file isn't certain.</summary>
    public static (string Title, FileChange Change)? TurningOff(MCPServer server)
    {
        if (TextFile.Read(server.Url) is not { } file || TurnOff(server, TextLines.Of(file.Text)) is not { } off) return null;
        return (off.Title, FileChange.Editing(server.Path, server.Url, [off.Edit]));
    }

    /// <summary>Turns servers of one agent off, with one change per file. Null when that isn't possible for each of them.</summary>
    public static FixOption? Option(IReadOnlyList<MCPServer> servers)
    {
        if (servers.Count < 2) return servers is [var one] && TurningOff(one) is { } single ? new("off", single.Title, [single.Change]) : null;
        List<FileChange> changes = [];
        foreach (var group in servers.GroupBy(server => server.Url, Paths.Comparer).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            if (TextFile.Read(group.Key) is not { } file) return null;
            var text = new TextLines(file.Text);
            foreach (var server in group) if (TurnOff(server, text.Lines) is not { } off || text.Apply([off.Edit]) is null) return null;
            changes.Add(FileChange.Editing(group.First().Path, group.Key, LineEdit.Edits(TextLines.Of(file.Text), text.Lines)));
        }
        return new("off", servers[0].Agent == AITool.Claude ? $"Remove the {servers.Count} servers" : $"Turn the {servers.Count} servers off", changes);
    }

    /// <summary>The line that opens the server's settings, counted from 0. Null when several look the same.</summary>
    public static int? Start(MCPServer server, IReadOnlyList<string> lines)
    {
        if (server.Agent == AITool.Codex)
        {
            List<TomlText.Table> tables = [.. new TomlText(string.Join('\n', lines)).Tables.Where(table => table.Name is ["mcp_servers", var name] && name == server.Name)];
            return tables.Count == 1 ? tables[0].Line - 1 : null;
        }
        var opening = Json.Quote(server.Name) + ":{";
        List<int> found = [.. Enumerable.Range(0, lines.Count).Where(index => Colon().Replace(lines[index].Bare(), ":") == opening)];
        return found.Count == 1 ? found[0] : null;
    }

    public static (string Title, LineEdit Edit)? TurnOff(MCPServer server, IReadOnlyList<string> lines)
    {
        if (Start(server, lines) is not { } start) return null;
        var indent = Indent(lines[start]);
        switch (server.Agent)
        {
            case AITool.Codex:
                var isSet = lines.Skip(start + 1).TakeWhile(line => !line.Starts("[")).Any(line => Enabled().IsMatch(line));
                return isSet ? null : ($"Turn {server.Name} off", LineEdit.In(lines, start + 2, [], [indent + "enabled = false"]));
            case AITool.Gemini:
                if (End(start, indent, lines) is not { } end || lines.Skip(start).Take(end - start + 1).Any(line => line.Contains("\"disabled\""))) return null;
                return ($"Turn {server.Name} off", LineEdit.In(lines, start + 2, [], [Indent(lines[start + 1]) + "\"disabled\": true,"]));
            default:
                // Claude Code has no switch for this in the file itself.
                if (End(start, indent, lines) is not { } last) return null;
                List<string> removed = [.. lines.Skip(start).Take(last - start + 1)], added = [];
                if (!lines[last].Ends(",") && start > 0 && lines[start - 1].Ends(","))
                {
                    // The last of several: the one before it is the last now.
                    start--;
                    removed.Insert(0, lines[start]);
                    added.Add(lines[start][..^1]);
                }
                return ($"Remove {server.Name}", LineEdit.In(lines, start + 1, removed, added));
        }
    }

    /// <summary>The line that closes the block, in a file with one thing per line.</summary>
    private static int? End(int start, string indent, IReadOnlyList<string> lines)
    {
        var end = lines.IndexOf(line => line == indent + "}" || line == indent + "},", start + 1);
        return end < 0 ? null : end;
    }

    private static string Indent(string line) => line[..(line.Length - line.TrimStart(' ', '\t').Length)];

    [GeneratedRegex(@"\s*:\s*")]
    private static partial Regex Colon();

    [GeneratedRegex(@"^\s*enabled\s*=")]
    private static partial Regex Enabled();
}
