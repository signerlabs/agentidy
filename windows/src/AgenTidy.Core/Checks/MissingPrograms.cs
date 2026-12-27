namespace AgenTidy.Core;

public sealed partial class SetupChecker
{
    /// <summary>MCP servers that can't start because their program isn't on this PC.</summary>
    private IEnumerable<Finding> MissingPrograms()
    {
        foreach (var server in scan.Servers)
        {
            if (!server.IsOn || ProgramFinder.Program(server) is not { } command || programs.IsMissing(command) != true) continue;
            var lines = LinesOf(server.Url);
            if (ServerSwitch.Start(server, lines) is not { } start) continue;
            // In double quotes a backslash is written twice. Single ones only exist in Codex's settings.
            string quoted = Json.Quote(command), plain = $"'{command}'";
            var index = lines.IndexOf(text => text.Contains(quoted) || text.Contains(plain), start);
            if (index < 0) continue;

            var line = lines[index];
            var place = programs.NewPlace(command);
            (string Title, LineEdit Edit)? fix = place is null ? ServerSwitch.TurnOff(server, lines)
                : ($"Use {home.ShortPath(place)}", LineEdit.In(lines, index + 1, [line], [line.Replace(quoted, Json.Quote(place)).Replace(plain, $"'{place}'")]));
            if (fix is not { } sound) continue;

            var program = command.Split('/', '\\')[^1];
            yield return new($"program:{server.Path}:{server.Name}", FindingGroup.Broken, AssetKind.Mcp, [server.Agent], $"{server.Name} can’t start in {server.Agent.Name}",
                [new(server.Path, SecretRemover.Mask(line.Bare()), server.Agent, index + 1)],
                place is null ? $"This PC doesn’t have {program}. If you still need this server, install {program} and scan again." : $"{program} isn’t in that folder anymore. This PC has it somewhere else.",
                [new("fix", sound.Title, [FileChange.Editing(server.Path, server.Url, [sound.Edit])])],
                $"{server.Agent.Name} docs", serverDocs[server.Agent], IsClearCut: place is not null);
        }
    }
}
