using System.Text;

namespace AgenTidy.Core;

/// <summary>
/// Compares a backup with this PC and works out how to bring over what isn't here yet.
/// Nothing that is already on this PC is replaced unless the user asks for that one thing.
/// </summary>
public sealed partial class RestorePlan
{
    public IReadOnlyList<RestoreEntry> Entries { get; }

    /// <param name="canLink">Whether Windows lets this user link to a file. Found out when it isn't given.</param>
    public RestorePlan(Backup backup, HomeFolder home, ScanResult scan, bool? canLink = null) =>
        Entries = [.. backup.Items.SelectMany(new Builder(backup, home, scan, canLink).Entries)];

    /// <param name="keys">What the user typed in for each server. A server without all of its keys stays out.</param>
    /// <exception cref="ChangeException"/>
    public IReadOnlyList<FileAction> Actions(IReadOnlySet<string> chosen, IReadOnlyDictionary<string, Dictionary<string, string>> keys, HomeFolder home)
    {
        List<RestoreEntry> picked = [.. Entries.Where(entry => chosen.Contains(entry.Id) && entry.CanRestore)];
        List<FileAction> actions = [.. picked.SelectMany(entry => entry.Actions)];
        SortedDictionary<string, List<ServerEntry>> servers = new(StringComparer.Ordinal);
        foreach (var entry in picked.Where(entry => entry.Item.Kind == AssetKind.Mcp && IsComplete(entry, keys.GetValueOrDefault(entry.Id))))
        {
            if (entry.Item.Agents is not [var agent, ..] || entry.Item.Settings is not { } text || home.Place(entry.Item.Path) is not { } url) continue;
            var filled = KeyStripper.Fill(Table(text), keys.GetValueOrDefault(entry.Id) ?? []);
            var settings = HomeText.InAll(filled, value => AtHome(value, home)) as JsonTable ?? [];
            if (!servers.TryGetValue(url, out var list)) servers[url] = list = [];
            list.Add(new(entry.Item.Name, agent, url, entry.Item.Project is { } project ? home.Place(project) : null, settings));
        }
        foreach (var (url, entries) in servers) actions.Add(ServerEntry.Putting(entries, url, home) ?? throw new ChangeException(new ChangeProblem.FileChanged(url)));
        return actions;
    }

    /// <summary>A path of its own gets backslashes. Inside a longer text these could mean something else.</summary>
    private static string AtHome(string text, HomeFolder home) => text.Starts(Backup.HomeMark) && !text.Contains("://")
        ? home.Url + text[Backup.HomeMark.Length..].Replace('/', '\\')
        : text.Replace(Backup.HomeMark, home.Url.Replace('\\', '/'));

    internal static bool IsComplete(RestoreEntry entry, IReadOnlyDictionary<string, string>? keys) => entry.Keys.All(name => keys is not null && keys.GetValueOrDefault(name) is { Length: > 0 });

    internal static JsonTable Table(string? json) => Json.Table(json) ?? [];

    private sealed class Builder(Backup backup, HomeFolder home, ScanResult scan, bool? canLink)
    {
        /// <summary>Made the same way as the backup, so the two can be compared.</summary>
        private readonly List<BackupItem> servers = [.. new BackupMaker(home, scan).Backup().Items.Where(item => item.Kind == AssetKind.Mcp)];
        private readonly HomeText there = new(backup.Home.Length > 1 ? backup.Home : "/no/home");
        private readonly HomeText here = new(home.Url);

        public IEnumerable<RestoreEntry> Entries(BackupItem item)
        {
            var hasAgent = item.Agents.Any(scan.Installs.ContainsKey);
            switch (item.Kind)
            {
                case AssetKind.Rules or AssetKind.Skill:
                    // Whatever the backup says, only ever writes where rules and skills belong.
                    var isSkill = item.Kind == AssetKind.Skill;
                    if (!item.Links.Prepend(item.Path).All(isSkill ? BackupPlace.IsSkill : BackupPlace.IsRules) || item.Files.Count == 0) return [];
                    if (isSkill ? !item.Files.All(file => BackupPlace.IsInside(file.Path)) : item.Files is not [{ Path: "" }]) return [];
                    return ForFiles(item).Select(entry => entry with { HasAgent = hasAgent });
                case AssetKind.Mcp:
                    if (item.Path is not ("~/.claude.json" or "~/.codex/config.toml" or "~/.gemini/config/mcp_config.json") || item.Project is { } path && !IsSafe(path)) return [];
                    var own = servers.Find(server => server.Id.Equals(item.Id, StringComparison.OrdinalIgnoreCase));
                    var state = own is null ? RestoreEntry.Standing.New
                        : Json.Write(Table(own.Settings)) == Json.Write(Table(item.Settings)) ? RestoreEntry.Standing.Same : RestoreEntry.Standing.Different;
                    var hasProject = item.Project is not { } project || home.Place(project) is { } folder && home.IsFolder(folder);
                    return [new RestoreEntry(item, Shown(item.Project ?? item.Path), state) { HasAgent = hasAgent, HasProject = hasProject }];
                default:
                    if (item.Install is { } install && !BackupPlace.IsInstall(install)) return [];
                    var isHere = item.Agents.Any(agent => scan.Plugins.GetValueOrDefault(agent)?.Contains(item.Name) == true);
                    return [new RestoreEntry(item, item.Path, isHere ? RestoreEntry.Standing.Same : RestoreEntry.Standing.New) { HasAgent = hasAgent }];
            }
        }

        private static bool IsSafe(string path) => path.Starts("~/") && !path.Contains('\\') && !path.Split('/').Contains("..");

        private static string Shown(string path) => path.Replace('/', '\\');

        /// <summary>One for the file or folder itself, and one more for each place that should lead to it and holds something else.</summary>
        private List<RestoreEntry> ForFiles(BackupItem item)
        {
            var place = home.Place(item.Path)!;
            List<BackupItem.File> content = [.. item.Files.Select(file => file with { Data = Adapted(file.Data) })];
            var state = StateOf(place, content);
            List<FileAction> actions = state == RestoreEntry.Standing.Same ? [] : Putting(content, place, state == RestoreEntry.Standing.Different);
            List<string> copies = [];
            List<RestoreEntry> others = [];
            foreach (var link in item.Links)
            {
                var url = home.Place(link)!;
                var (leading, isCopy) = LeadingTo(place, url, item, content);
                var now = IsReference(url, place) ? RestoreEntry.Standing.Same : StateOf(url, content);
                if (now == RestoreEntry.Standing.New)
                {
                    actions.Add(leading is FileAction.CreateFile file && home.Exists(url) ? new FileAction.ReplaceFile(url, file.Data) : leading);
                    if (isCopy) copies.Add(Shown(link));
                    if (state == RestoreEntry.Standing.Same) state = RestoreEntry.Standing.New;
                }
                else if (now == RestoreEntry.Standing.Different)
                {
                    others.Add(new RestoreEntry(item, Shown(link), now) { Actions = [new FileAction.SetAside(url), leading], Copies = isCopy ? [Shown(link)] : [] });
                }
            }
            return [new RestoreEntry(item, Shown(item.Path), state) { Actions = actions, Copies = copies }, .. others];
        }

        /// <summary>
        /// A folder gets a link, which always works. For a file, Claude Code has a reference of its own, and
        /// the others get a link where Windows allows it, or else a copy.
        /// </summary>
        private (FileAction Action, bool IsCopy) LeadingTo(string place, string url, BackupItem item, IReadOnlyList<BackupItem.File> content)
        {
            if (item.Kind == AssetKind.Skill) return (new FileAction.AddLink(url, place), false);
            if (IsForClaude(url)) return (new FileAction.CreateFile(url, Encoding.UTF8.GetBytes(Reference(place) + "\n")), false);
            return canLink ?? Links.CanLinkToFiles ? (new FileAction.AddLink(url, place), false) : (new FileAction.CreateFile(url, content[0].Data), true);
        }

        private bool IsForClaude(string url) => Paths.IsIn(url, home[".claude"]) || Paths.Name(url).Equals("CLAUDE.md", StringComparison.OrdinalIgnoreCase);

        private string Reference(string place) => "@" + home.SharedPath(place);

        private bool IsReference(string url, string place) => IsForClaude(url) && home.Text(url)?.Trim().Equals(Reference(place), StringComparison.OrdinalIgnoreCase) == true;

        private RestoreEntry.Standing StateOf(string place, IReadOnlyList<BackupItem.File> files)
        {
            if (!home.Exists(place)) return Links.IsTaken(place) ? RestoreEntry.Standing.Different : RestoreEntry.Standing.New;
            if (files[0].Path == "" && TextFile.Read(place)?.Text.IsBlank() == true) return RestoreEntry.Standing.New;
            return files.All(file => Files.Read(Paths.Join(place, file.Path)) is { } data && (data.AsSpan().SequenceEqual(file.Data) || Plain(data) is { } text && text == Plain(file.Data)))
                ? RestoreEntry.Standing.Same : RestoreEntry.Standing.Different;
        }

        /// <summary>What two files are compared by. A key that was taken out, the end of a line and the way a path is written make no difference.</summary>
        private string? Plain(byte[] data) => TextFile.From(data)?.Text is { } text ? here.Shared(SecretRemover.RemovingCertainKeys(text), Backup.HomeMark).ReplaceLineEndings("\n") : null;

        private List<FileAction> Putting(IReadOnlyList<BackupItem.File> files, string place, bool isReplacing)
        {
            if (files[0].Path == "")
            {
                // An empty file is still a file.
                if (home.Exists(place)) return [new FileAction.ReplaceFile(place, files[0].Data)];
                var create = new FileAction.CreateFile(place, files[0].Data);
                return Links.IsTaken(place) ? [new FileAction.SetAside(place), create] : [create];
            }
            return [.. isReplacing ? (FileAction[])[new FileAction.SetAside(place)] : [], .. files.Select(file => new FileAction.CreateFile(Paths.Join(place, file.Path), file.Data))];
        }

        /// <summary>Rules and scripts may name files in the old home folder.</summary>
        private byte[] Adapted(byte[] data)
        {
            if (TextFile.From(data) is not { } file) return data;
            var text = there.Moved(file.Text, home.Url);
            return text == file.Text ? data : file.With(text);
        }
    }
}
