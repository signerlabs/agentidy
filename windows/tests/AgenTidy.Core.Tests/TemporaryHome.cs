using System.Text;

namespace AgenTidy.Core.Tests;

/// <summary>A home folder made for one test, so the real one is never touched.</summary>
public sealed class TemporaryHome : IDisposable
{
    public string Url { get; } = Paths.Full(Path.Combine(Path.GetTempPath(), $"agentidy-{Guid.NewGuid():N}"))!;

    public TemporaryHome() => Directory.CreateDirectory(Url);

    public void Dispose() => Links.Remove(Url);

    public string this[string path] => Paths.Join(Url, path);

    /// <summary>With forward slashes, the way Claude Code notes it.</summary>
    public string Key(string path) => this[path].Replace('\\', '/');

    public HomeFolder Folder => new(Url);
    public string DataFolder => this["AppData/Local/SignerLabs/AgenTidy"];
    public FileVariables Variables => new(Paths.Join(DataFolder, "variables.json"));
    public FileChanger Changer => new(Paths.Join(DataFolder, "History"), Variables);
    public PCScanner Scanner => new(Folder, Variables);
    public ScanResult Scan() => Scanner.Scan();
    public Launch Launch(params string[] more) => new(["-atHome", Url, .. more], new MemorySecrets());

    public void Write(string text, string path) => Write(Encoding.UTF8.GetBytes(text), path);

    public void Write(byte[] data, string path)
    {
        Directory.CreateDirectory(Paths.Parent(this[path]));
        File.WriteAllBytes(this[path], data);
    }

    /// <summary>One that Windows would start.</summary>
    public void Program(params string[] names)
    {
        foreach (var name in names) Write("x", $".local/bin/{name}{(name.Contains('.') ? "" : ".exe")}");
    }

    /// <summary>A target without an ending is a folder, and need not be there.</summary>
    public void Link(string path, string target)
    {
        string url = this[path], real = this[target];
        Directory.CreateDirectory(Paths.Parent(url));
        if (Links.IsTaken(real) || Paths.Extension(real).Length > 0 || Paths.Name(real).StartsWith('.'))
        {
            Links.Make(url, real);
            return;
        }
        List<string> made = [];
        for (var folder = real; !Directory.Exists(folder); folder = Paths.Parent(folder)) made.Add(folder);
        Directory.CreateDirectory(real);
        Links.Make(url, real);
        foreach (var folder in made) Directory.Delete(folder);
    }

    public string? Text(string path) => File.Exists(this[path]) ? new UTF8Encoding(false).GetString(File.ReadAllBytes(this[path])) : null;

    public IReadOnlyList<string> Children(string path) => [.. Folder.Children(this[path]).Select(Paths.Name)];

    public JsonTable? Json(string path) => Folder.Json(this[path]);

    /// <summary>Every file and link except AgenTidy's own, to compare before and after.</summary>
    public SortedDictionary<string, string> Contents()
    {
        SortedDictionary<string, string> contents = new(StringComparer.Ordinal);
        void Look(string folder)
        {
            foreach (var url in Directory.GetFileSystemEntries(folder))
            {
                var path = url[(Url.Length + 1)..];
                if (path == "AppData") continue;
                if (Links.Target(url) is { } target) contents[path] = "-> " + target;
                else if (Directory.Exists(url)) Look(url);
                else contents[path] = Convert.ToBase64String(File.ReadAllBytes(url));
            }
        }
        Look(Url);
        return contents;
    }

    /// <summary>Notes these folders the way the agents do when they are used in one.</summary>
    public void UseProjects(string[] claude, string[] codex)
    {
        Write(Core.Json.Write(new JsonTable { ["projects"] = new JsonTable(claude.Select(path => KeyValuePair.Create(Key(path), (object?)new JsonTable()))) }), ".claude.json");
        Write(string.Join('\n', codex.Select(path => $"[projects.'{this[path].ToLowerInvariant()}']\ntrust_level = \"trusted\"\n")), ".codex/config.toml");
    }
}
