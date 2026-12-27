namespace AgenTidy.Core;

/// <summary>Something a restore can't do by itself.</summary>
/// <param name="Command">To copy and run in Terminal.</param>
public sealed record RestoreTodo(string Id, string Symbol, string Title, string Detail, string? Command = null, Uri? Link = null);

public sealed partial class RestorePlan
{
    /// <summary>What is left after bringing over the chosen things.</summary>
    /// <param name="isMissing">Tells whether a program is absent from this PC.</param>
    public IReadOnlyList<RestoreTodo> Todos(IReadOnlySet<string> chosen, IReadOnlyDictionary<string, Dictionary<string, string>> keys, Func<string, bool> isMissing)
    {
        List<RestoreEntry> restored = [.. Entries.Where(entry => chosen.Contains(entry.Id) && entry.CanRestore)], servers = [.. restored.Where(entry => entry.Item.Kind == AssetKind.Mcp)];
        List<RestoreTodo> todos = [];
        static string Names(IEnumerable<string> names) => names.Distinct().Order(StringComparer.Ordinal).Listed();

        foreach (var agent in AITool.AllCases.Where(agent => restored.Any(entry => !entry.HasAgent && entry.Item.Agents.FirstOrDefault() == agent)))
        {
            todos.Add(new($"agent.{agent.RawValue}", "arrow.down.app", $"Install {agent.Name}", "Its setup is waiting for it.", Link: agent.DownloadPage));
        }

        List<RestoreEntry> started = [.. servers.Where(entry => IsComplete(entry, keys.GetValueOrDefault(entry.Id)))];
        foreach (var entry in servers.Except(started))
        {
            todos.Add(new($"key.{entry.Id}", "key", $"Add the key for {entry.Item.Name}",
                $"It was left out because {entry.Keys.Listed()} stayed on your other computer. Restore again once you have {(entry.Keys.Count == 1 ? "it" : "them")}."));
        }

        var needs = started.Select(entry => (Command: Table(entry.Item.Settings).Text("command"), entry.Item.Name))
            .Where(need => need.Command is { } command && !command.Contains('/') && !command.Contains('\\') && isMissing(command)).GroupBy(need => need.Command!, need => need.Name);
        foreach (var need in needs.OrderBy(need => need.Key, StringComparer.Ordinal))
        {
            todos.Add(new($"program.{need.Key}", "shippingbox", $"Install {need.Key}", $"{Names(need)} can’t start without it."));
        }

        foreach (var entry in started.Where(entry => entry.Keys.Count == 0 && Table(entry.Item.Settings).Value("command") is null))
        {
            var agent = entry.Item.Agents is [var first, ..] ? first.Name : "your agent";
            todos.Add(new($"signIn.{entry.Id}", "person.badge.key", $"Sign in to {entry.Item.Name}", $"{agent} asks for it when it first uses this server."));
        }

        foreach (var project in Entries.Where(entry => !entry.HasProject).Select(entry => entry.Item.Project).OfType<string>().Distinct().Order(StringComparer.Ordinal))
        {
            todos.Add(new($"project.{project}", "folder.badge.questionmark", $"Copy {project.Split('/')[^1]} to this PC",
                $"{Names(Entries.Where(entry => entry.Item.Project == project).Select(entry => entry.Item.Name))} only works in {project.Replace('/', '\\')}. Restore again once it’s there."));
        }

        foreach (var entry in restored.Where(entry => entry.Item.Kind != AssetKind.Mcp && entry.Item.Missing.Count > 0 && entry.Place == entry.Item.Path.Replace('/', '\\')))
        {
            var list = entry.Item.Missing;
            todos.Add(new($"missing.{entry.Id}", "doc.badge.ellipsis", $"Complete {entry.Item.Name}",
                list.Count > 3 ? $"Not in the backup: {string.Join(", ", list.Take(3))} and {list.Count - 3} more." : $"Not in the backup: {list.Listed()}."));
        }

        foreach (var entry in restored.Where(entry => entry.Copies.Count > 0))
        {
            todos.Add(new($"copy.{entry.Id}", "doc.on.doc", $"Keep two copies of {entry.Item.Name} alike",
                $"{entry.Copies.Listed()} was a link. Windows only allows that in Developer Mode, so it’s a copy of {entry.Item.Path.Replace('/', '\\')} now."));
        }

        foreach (var entry in Entries.Where(entry => entry.Item.Kind == AssetKind.Plugin && entry.State == RestoreEntry.Standing.New))
        {
            if (entry.Item.Install is not { } command || entry.Item.Agents is not [var agent, ..]) continue;
            todos.Add(new($"plugin.{entry.Id}", "puzzlepiece.extension", $"Install {entry.Item.Name.Split('@')[0]}", $"A {agent.Name} plugin. Run this in Terminal:", command));
        }
        return todos;
    }
}
