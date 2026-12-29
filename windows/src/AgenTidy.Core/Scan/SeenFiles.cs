namespace AgenTidy.Core;

/// <summary>
/// What has been seen of the files, so that nothing is looked up twice. Telling what the agents read
/// takes thousands of looks at the same few folders, and it is told again for every fix there could be.
///
/// Shared between threads. It is never told of a change: <see cref="Forgetting"/> makes a new one instead,
/// so that whoever still works with the old one goes on seeing the files as they were. What comes out
/// of here is only read, never changed.
/// </summary>
public sealed class SeenFiles
{
    public enum Kind { Nothing, File, Folder }

    private readonly Lock gate = new();
    /// <summary>Where each link says it leads. Null for what isn't a link.</summary>
    private Dictionary<string, string?> links = [];
    private Dictionary<string, Kind> kinds = [];
    private Dictionary<string, IReadOnlyList<string>> names = [];
    private Dictionary<string, string?> texts = [];
    private Dictionary<string, JsonTable?> objects = [];
    private Dictionary<string, TomlText?> settings = [];
    /// <summary>Where each path leads with every link followed.</summary>
    private readonly Dictionary<string, string?> ends = [];

    public string? Link(string path, Func<string?> look) => Value(links, path, look);
    public Kind KindOf(string path, Func<Kind> look) => Value(kinds, path, look);
    public IReadOnlyList<string> Names(string path, Func<IReadOnlyList<string>> look) => Value(names, path, look);
    public string? Text(string path, Func<string?> look) => Value(texts, path, look);
    public JsonTable? Object(string path, Func<JsonTable?> look) => Value(objects, path, look);
    public TomlText? Settings(string path, Func<TomlText?> look) => Value(settings, path, look);
    public string? End(string path, Func<string?> look) => Value(ends, path, look);

    /// <summary>Two threads may look at the same time. Both see the same, so it doesn't matter whose answer is kept.</summary>
    private T Value<T>(Dictionary<string, T> list, string path, Func<T> look)
    {
        lock (gate)
        {
            if (list.TryGetValue(path, out var known)) return known;
        }
        var value = look();
        lock (gate) list[path] = value;
        return value;
    }

    /// <summary>The same without what was seen at these paths, below them and above them.</summary>
    public SeenFiles Forgetting(IReadOnlyList<string> paths)
    {
        bool IsKept(string known) => !paths.Any(path => Paths.IsIn(known, path) || Paths.IsIn(path, known));
        Dictionary<string, T> Kept<T>(Dictionary<string, T> list) => list.Where(pair => IsKept(pair.Key)).ToDictionary();
        var rest = new SeenFiles();
        lock (gate)
        {
            rest.links = Kept(links);
            rest.kinds = Kept(kinds);
            rest.names = Kept(names);
            rest.texts = Kept(texts);
            rest.objects = Kept(objects);
            rest.settings = Kept(settings);
            // Where a path leads can depend on a link anywhere, so all of that is worked out again.
        }
        return rest;
    }
}
