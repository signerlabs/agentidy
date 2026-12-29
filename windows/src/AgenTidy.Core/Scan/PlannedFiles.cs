using System.Text;

namespace AgenTidy.Core;

/// <summary>
/// Changes to files that haven't been made, so the files can be looked at as they would be afterwards.
/// Every path in here is spelled without links: the folders are the ones the links lead to.
/// </summary>
public sealed class PlannedFiles
{
    /// <summary>What new and changed files hold, as it would be on disk, by the path of the file.</summary>
    private readonly Dictionary<string, byte[]> contents = new(Paths.Comparer);
    /// <summary>New links, and where each one says it leads.</summary>
    private readonly Dictionary<string, string> targets = new(Paths.Comparer);
    /// <summary>What is no longer there, with everything below it.</summary>
    private readonly HashSet<string> gone = new(Paths.Comparer);
    /// <summary>Names that are new in a folder, by the path of the folder.</summary>
    private readonly Dictionary<string, HashSet<string>> added = new(Paths.Comparer);

    public bool IsEmpty => contents.Count == 0 && targets.Count == 0 && gone.Count == 0;

    /// <summary>True for a file, link or folder that is only planned.</summary>
    public bool Holds(string path) => contents.ContainsKey(path) || targets.ContainsKey(path) || added.ContainsKey(path);

    public bool IsGone(string path) => gone.Contains(path);

    /// <summary>True for a folder with something planned in it.</summary>
    public bool HasFolder(string path) => added.ContainsKey(path);

    public byte[]? Content(string path) => contents.GetValueOrDefault(path);

    public string? Target(string path) => targets.GetValueOrDefault(path);

    public IEnumerable<string> NamesIn(string folder) => added.TryGetValue(folder, out var names) ? names : [];

    internal PlannedFiles Copy()
    {
        var copy = new PlannedFiles();
        foreach (var (path, data) in contents) copy.contents[path] = data;
        foreach (var (path, target) in targets) copy.targets[path] = target;
        copy.gone.UnionWith(gone);
        foreach (var (folder, names) in added) copy.added[folder] = new(names, Paths.Comparer);
        return copy;
    }

    internal void Write(byte[] data, string path)
    {
        targets.Remove(path);
        contents[path] = data;
        Add(path);
    }

    internal void Link(string path, string target)
    {
        contents.Remove(path);
        targets[path] = target;
        Add(path);
    }

    internal void Remove(string path)
    {
        foreach (var other in contents.Keys.Where(other => Paths.IsIn(other, path)).ToList()) contents.Remove(other);
        foreach (var other in targets.Keys.Where(other => Paths.IsIn(other, path)).ToList()) targets.Remove(other);
        foreach (var other in added.Keys.Where(other => Paths.IsIn(other, path)).ToList()) added.Remove(other);
        added.GetValueOrDefault(Paths.Parent(path))?.Remove(Paths.Name(path));
        gone.Add(path);
    }

    /// <summary>Notes the name in its folder, and that folder in the one above it, all the way up.</summary>
    private void Add(string path)
    {
        for (var folder = Paths.Parent(path); !Paths.Same(folder, path); (path, folder) = (folder, Paths.Parent(folder)))
        {
            gone.Remove(path);
            if (!added.TryGetValue(folder, out var names)) added[folder] = names = new(Paths.Comparer);
            names.Add(Paths.Name(path));
        }
    }
}

public sealed partial class HomeFolder
{
    /// <summary>The same folder as it would be once these changes are made. Null when one of them no longer fits the files.</summary>
    public HomeFolder? After(IReadOnlyList<FileAction> actions)
    {
        var planned = Planned.Copy();
        var home = new HomeFolder(Url, isBuiltIn) { Planned = planned, Seen = Seen };
        foreach (var action in actions)
        {
            switch (action)
            {
                case FileAction.Edit(var url, var edits):
                {
                    if (home.PathOf(url) is not { } path || (planned.Content(path) is { } data ? TextFile.From(data) : TextFile.Read(path)) is not { } file) return null;
                    var lines = new TextLines(file.Text);
                    if (lines.Apply(edits) is null) return null;
                    planned.Write(file.With(lines.Text), path);
                    break;
                }
                case FileAction.Create(var url, var text):
                {
                    if (home.Spot(url) is not { } path || home.IsTaken(path)) return null;
                    planned.Write(Encoding.UTF8.GetBytes(text), path);
                    break;
                }
                case FileAction.CreateFile(var url, var data):
                {
                    if (home.Spot(url) is not { } path || home.IsTaken(path)) return null;
                    planned.Write(data, path);
                    break;
                }
                case FileAction.ReplaceFile(var url, var data):
                {
                    if (home.PathOf(url) is not { } path || !home.IsTaken(path)) return null;
                    planned.Write(data, path);
                    break;
                }
                case FileAction.AddLink(var url, var target):
                {
                    if (home.Spot(url) is not { } path || home.IsTaken(path)) return null;
                    planned.Link(path, target);
                    break;
                }
                case FileAction.RemoveLink or FileAction.SetAside:
                {
                    // Only the place itself goes. What a link stood for stays where it is.
                    if (action.Place is not { } url || home.Spot(url) is not { } path || !home.IsTaken(path)) return null;
                    planned.Remove(path);
                    break;
                }
                // A variable is nothing an agent reads.
                case FileAction.SetVariable: break;
            }
        }
        return home;
    }

    /// <summary>The same folder once files have changed at these places: what was seen there is forgotten.</summary>
    public HomeFolder Forgetting(IEnumerable<string> urls)
    {
        if (Seen is not { } seen) return this;
        // Where each place is, and where it leads or led.
        return Seeing(seen.Forgetting([.. urls.SelectMany(url => new[] { Paths.Full(url) ?? url, Spot(url), PathOf(url) }.OfType<string>())]));
    }

    /// <summary>
    /// Where a path leads once the planned changes are made, with every link on the way followed.
    /// Null when something on the way is gone.
    /// </summary>
    public string? PathOf(string url) => Planned.IsEmpty && Seen is { } seen ? seen.End(url, () => End(url)) : End(url);

    private string? End(string url)
    {
        var done = "";
        List<string> rest = [];
        void Start(string path)
        {
            done = Path.GetPathRoot(path) ?? "";
            rest.InsertRange(0, path[done.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries));
        }
        Start(Paths.Full(url) ?? url);
        var hops = 0;
        while (rest.Count > 0)
        {
            var next = Paths.Join(done, rest[0]);
            rest.RemoveAt(0);
            if (Planned.IsGone(next)) return null;
            if ((Planned.Target(next) ?? (Planned.Content(next) is null ? LinkAt(next) : null)) is not { } target)
            {
                done = next;
                continue;
            }
            // As many as Windows follows itself.
            if (++hops > 63 || Paths.Full(Path.IsPathRooted(target) ? target : Paths.Join(done, target)) is not { } whole) return null;
            Start(whole);
        }
        return done;
    }

    /// <summary>The place itself, whatever the folders above it are called. If it is a link, that isn't followed.</summary>
    private string? Spot(string url) => Paths.Full(url) is { } full && PathOf(Paths.Parent(full)) is { } folder ? Paths.Join(folder, Paths.Name(full)) : null;

    /// <summary>True for a file, a folder or a link, also one that leads nowhere.</summary>
    private bool IsTaken(string path) => !Planned.IsGone(path) && (Planned.Holds(path) || Links.IsTaken(path));

    /// <summary>Where a link says it leads. Null for anything else.</summary>
    private string? LinkAt(string path) => Seen is { } seen ? seen.Link(path, () => Links.Target(path)) : Links.Target(path);
}
