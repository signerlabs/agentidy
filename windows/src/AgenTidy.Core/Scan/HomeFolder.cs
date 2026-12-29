using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Looks at files in and around someone's home folder. Only reads.</summary>
/// <param name="isBuiltIn">
/// Tells whether a drive is built in. Projects on such a drive count too, as many people keep them on `D:\`.
/// Without it only the home folder does.
/// </param>
public sealed partial class HomeFolder(string url, Func<string, bool>? isBuiltIn = null)
{
    /// <summary>Larger files are not something a person wrote by hand.</summary>
    private const int LargestFile = 300_000;

    public string Url { get; } = Paths.Full(url) ?? url;
    /// <summary>Changes that haven't been made. With them, everything below sees the files as they would be afterwards.</summary>
    public PlannedFiles Planned { get; private init; } = new();
    /// <summary>What was seen of the files before. With it, nothing is looked up a second time.</summary>
    public SeenFiles? Seen { get; private init; }

    /// <summary>The same folder, looked at through what was seen of its files before.</summary>
    public HomeFolder Seeing(SeenFiles? seen) => new(Url, isBuiltIn) { Planned = Planned, Seen = seen };

    /// <summary>Such as home[".claude/CLAUDE.md"].</summary>
    public string this[string path] => Paths.Join(Url, path);

    // MARK: Places

    /// <summary>False for the home folder itself.</summary>
    public bool Contains(string url) => !Paths.Same(url, Url) && Paths.IsIn(url, Url);

    /// <summary>
    /// Whether a project here counts: in the home folder, or on a drive that is built in. Not one that
    /// holds the home folder or Windows itself. Never looks at the disk.
    /// </summary>
    public bool Reaches(string url)
    {
        if (Contains(url)) return true;
        if (isBuiltIn is null || url.Starts(@"\\") || Path.GetPathRoot(url) is not { Length: 3 } root || url.Length <= 3 || Paths.IsIn(Url, url)) return false;
        return !Paths.IsIn(url, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) && isBuiltIn(root);
    }

    /// <summary>A folder the way an agent notes it: "C:/Users/ada/shop", or in small letters. Null when it isn't a whole path.</summary>
    public static string? FromKey(string key)
    {
        if (key.Starts(@"\\?\UNC\")) key = @"\\" + key[8..]; else if (key.Starts(@"\\?\")) key = key[4..];
        return Path.IsPathFullyQualified(key) ? Paths.Full(key) : null;
    }

    /// <summary>In upper and lower case as it is on disk. Codex only notes small letters.</summary>
    public static string Spelled(string url)
    {
        var root = Path.GetPathRoot(url) ?? "";
        var path = root.ToUpperInvariant();
        foreach (var name in url[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            string? found = null;
            try
            {
                found = Directory.GetFileSystemEntries(path, name).Select(Paths.Name).FirstOrDefault(other => other.Equals(name, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception error) when (Files.IsExpected(error)) { }
            path = Paths.Join(path, found ?? name);
        }
        return path;
    }

    /// <summary>Starts with "~" for anything in the home folder.</summary>
    public string ShortPath(string url) => Contains(url) ? "~" + url[Url.Length..] : url;

    /// <summary>The same with forward slashes, as it stands in a backup.</summary>
    public string SharedPath(string url) => ShortPath(url).Replace('\\', '/');

    /// <summary>Reads "~\x", "~/x", "$HOME/x", "%USERPROFILE%\x", "C:\x" and "/x". Null for anything else.</summary>
    public string? Place(string path)
    {
        if (HomeStart().Match(path) is { Success: true } home) return Paths.Full(Paths.Join(Url, path[home.Length..]));
        if (DataStart().Match(path) is { Success: true } data) return Paths.Full(Paths.Join(this["AppData/" + (data.Groups[1].Success ? "Local" : "Roaming")], path[data.Length..]));
        // The way Git Bash writes C:\x.
        if (DriveStart().Match(path) is { Success: true } drive) return Paths.Full($@"{drive.Groups[1].Value.ToUpperInvariant()}:\{path[drive.Length..]}");
        if (path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/') return Paths.Full(path);
        if (path.Starts(@"\\")) return Paths.Full(path);
        return path.Starts("/") ? Paths.Full(Path.GetPathRoot(Url) + path.TrimStart('/')) : null;
    }

    [GeneratedRegex(@"^(?:~|\$HOME|\$\{HOME\}|%USERPROFILE%|%HOMEDRIVE%%HOMEPATH%|\$\{USERPROFILE\}|\$env:USERPROFILE)[\\/]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HomeStart();

    [GeneratedRegex(@"^(?:%(LOCAL)?APPDATA%|\$\{(LOCAL)?APPDATA\}|\$env:(LOCAL)?APPDATA)[\\/]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DataStart();

    [GeneratedRegex(@"^/([A-Za-z])/")]
    private static partial Regex DriveStart();

    /// <summary>True for a place on a drive that isn't plugged in, or on another computer, where nobody can tell what is there.</summary>
    public static bool IsAway(string url)
    {
        if (url.Starts(@"\\")) return true;
        var root = Path.GetPathRoot(url);
        return string.IsNullOrEmpty(root) || !Directory.Exists(root);
    }

    /// <summary>The folder and its parents below the home folder, topmost first. Elsewhere, below the drive.</summary>
    public IReadOnlyList<string> Folders(string downTo)
    {
        List<string> folders = [];
        var isInside = Contains(downTo);
        for (var folder = downTo; isInside ? Contains(folder) : folder.Length > 3 && Reaches(folder); folder = Paths.Parent(folder)) folders.Insert(0, folder);
        return folders;
    }

    /// <summary>The file or folder that links lead to in the end.</summary>
    public string Real(string url) => IsIndirect ? PathOf(url) ?? Paths.Full(url) ?? url : Links.Resolve(url);

    // MARK: Looking

    public bool Exists(string url) => IsIndirect ? PathOf(url) is { } path && (Planned.Holds(path) || KindOf(path) != SeenFiles.Kind.Nothing) : Links.Exists(url);

    public bool IsFolder(string url) => IsIndirect ? PathOf(url) is { } path && (Planned.HasFolder(path) || KindOf(path) == SeenFiles.Kind.Folder) : Links.IsFolder(url);

    public IReadOnlyList<string> Children(string folder)
    {
        if (IsIndirect)
        {
            if (PathOf(folder) is not { } path) return [];
            // The names on disk come first, so one that is there keeps its spelling.
            var names = Names(path).Concat(Planned.NamesIn(path)).Distinct(Paths.Comparer).Where(name => !Planned.IsGone(Paths.Join(path, name)));
            return [.. names.Order(StringComparer.Ordinal).Select(name => Paths.Join(folder, name))];
        }
        try
        {
            return [.. Directory.GetFileSystemEntries(folder).Select(Paths.Name).Order(StringComparer.Ordinal).Select(name => Paths.Join(folder, name))];
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            return [];
        }
    }

    public IEnumerable<string> MarkdownFiles(string folder) => MarkdownFiles(folder, 0);

    // A link may lead back up.
    private IEnumerable<string> MarkdownFiles(string folder, int depth) => depth > 12 ? [] : Children(folder).SelectMany(child =>
        IsFolder(child) ? MarkdownFiles(child, depth + 1) : Paths.Extension(child) == "md" ? [child] : (IEnumerable<string>)[]);

    /// <summary>Without the ones in folders further down.</summary>
    public IEnumerable<string> MarkdownFilesRightIn(string folder) => Children(folder).Where(child => Paths.Extension(child) == "md" && !IsFolder(child));

    /// <summary>Where a link leads when nothing is there. Null for a working link, and for anything else.</summary>
    public string? DeadTarget(string url) => Links.Target(url) is { } target && !Exists(url) ? target : null;

    // MARK: Reading

    /// <summary>Null when the file is empty, too large or not text.</summary>
    public string? Text(string url)
    {
        if (!IsIndirect) return TextAt(url);
        if (PathOf(url) is not { } path) return null;
        if (Planned.Content(path) is { } data) return data.Length is > 0 and <= LargestFile && TextFile.From(data)?.Text is { } planned && !planned.IsBlank() ? planned : null;
        return Seen is { } seen ? seen.Text(path, () => TextAt(path)) : TextAt(path);
    }

    public JsonTable? Json(string url)
    {
        if (!IsIndirect) return JsonAt(url);
        if (PathOf(url) is not { } path) return null;
        if (Planned.Content(path) is { } data) return Core.Json.Table(data);
        return Seen is { } seen ? seen.Object(path, () => JsonAt(path)) : JsonAt(path);
    }

    /// <summary>The settings in a TOML file. Null when it can't be read.</summary>
    public TomlText? Toml(string url)
    {
        if (!IsIndirect) return TomlAt(url);
        if (PathOf(url) is not { } path) return null;
        if (Planned.Content(path) is { } data) return TextFile.From(data) is { } file ? new TomlText(file.Text) : null;
        // Taking a long file apart takes a while, so that is kept too.
        return Seen is { } seen ? seen.Settings(path, () => TomlAt(path)) : TomlAt(path);
    }

    private static string? TextAt(string url)
    {
        if (Files.Length(url) is null or 0 or > LargestFile) return null;
        return TextFile.Read(url)?.Text is { } text && !text.IsBlank() ? text : null;
    }

    private static JsonTable? JsonAt(string url) => TextFile.Read(url) is { } file ? Core.Json.Table(file.Text) : null;

    private static TomlText? TomlAt(string url) => TextFile.Read(url) is { } file ? new TomlText(file.Text) : null;

    // MARK: Through a plan, or through what was seen

    /// <summary>
    /// True when the files aren't looked at as they are right now. Everything is then asked about the
    /// place a path leads to in the end, by that path.
    /// </summary>
    private bool IsIndirect => !Planned.IsEmpty || Seen is not null;

    private SeenFiles.Kind KindOf(string path)
    {
        SeenFiles.Kind Look()
        {
            try
            {
                return File.GetAttributes(path).HasFlag(FileAttributes.Directory) ? SeenFiles.Kind.Folder : SeenFiles.Kind.File;
            }
            catch (Exception error) when (Files.IsExpected(error))
            {
                return SeenFiles.Kind.Nothing;
            }
        }
        return Seen is { } seen ? seen.KindOf(path, Look) : Look();
    }

    private IReadOnlyList<string> Names(string path)
    {
        IReadOnlyList<string> Look()
        {
            try
            {
                return [.. Directory.GetFileSystemEntries(path).Select(Paths.Name)];
            }
            catch (Exception error) when (Files.IsExpected(error))
            {
                return [];
            }
        }
        return Seen is { } seen ? seen.Names(path, Look) : Look();
    }
}
