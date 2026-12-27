using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Tells whether a program is on this PC, without starting anything.</summary>
public sealed partial class ProgramFinder
{
    private readonly HomeFolder home;
    private readonly IReadOnlyList<string> endings;
    private readonly List<string> folders;

    public ProgramFinder(HomeFolder home, IMachine machine)
    {
        this.home = home;
        endings = machine.ProgramEndings;
        const string Local = "AppData/Local/", Roaming = "AppData/Roaming/";
        IEnumerable<string> InHome(params string[] paths) => paths.Select(path => home[path]);
        // One folder per installed version.
        IEnumerable<string> Versions(string path, string below = "") => home.Children(home[path]).Select(folder => Paths.Join(folder, below));
        List<string> all =
        [
            // Where the makers of the agents put them.
            .. InHome(".local/bin", Local + "Programs/OpenAI/Codex/bin", Local + "agy/bin"),
            .. machine.SearchFolders,
            .. InHome(
                Roaming + "npm", Local + "Microsoft/WinGet/Links", "scoop/shims", ".bun/bin", ".deno/bin", ".cargo/bin", Local + "Volta/bin", Local + "pnpm/bin", Local + "pnpm",
                Local + "Yarn/bin", "go/bin", Local + "Python/bin", ".pyenv/pyenv-win/shims", ".pyenv/pyenv-win/bin", Local + "mise/shims"),
            .. Versions(Local + "nvm"), .. Versions(Roaming + "nvm"), .. Versions(Roaming + "fnm/node-versions", "installation"), .. Versions(".fnm/node-versions", "installation"),
            .. Versions(Local + "Programs/Python"), .. Versions(Local + "Programs/Python", "Scripts"),
            .. home.Children(home[Local + "Microsoft/WinGet/Packages"]),
            home[Local + "Microsoft/WindowsApps"]
        ];
        if (machine.ProgramFiles is { } programs)
        {
            all.AddRange(new[] { "nodejs", "Git/cmd", "Go/bin", "WinGet/Links", "Docker/Docker/resources/bin" }.Select(path => Paths.Join(programs, path)));
            all.Add(Paths.Join(Path.GetPathRoot(programs)!, "nvm4w/nodejs"));
        }
        if (machine.ProgramData is { } data) all.AddRange(new[] { "chocolatey/bin", "scoop/shims" }.Select(path => Paths.Join(data, path)));
        folders = [.. all.Distinct(Paths.Comparer)];
    }

    /// <summary>The first place this program is in.</summary>
    public string? Find(string name) => FindAll(name).FirstOrDefault(place => !IsAlias(place) || !IsPython(name));

    /// <summary>Every place, in the order Windows would try them.</summary>
    internal IEnumerable<string> FindAll(string name) => name.Length == 0 || name.IndexOfAny(['\\', '/', ':']) >= 0 ? [] : folders.SelectMany(folder => Names(Paths.Join(folder, name))).Where(IsProgram);

    /// <summary>
    /// With each ending a program can have. A file without one, such as the `npx` that comes along for Git
    /// Bash, can't be started by an agent.
    /// </summary>
    private IEnumerable<string> Names(string place) => HasEnding(place) ? [place] : endings.Select(ending => place + ending.ToLowerInvariant());

    private bool HasEnding(string place) => endings.Any(ending => place.EndsWith(ending, StringComparison.OrdinalIgnoreCase));

    private static bool IsProgram(string place) => File.Exists(place);

    internal static bool IsAlias(string place) => Paths.Name(Paths.Parent(place)).Equals("WindowsApps", StringComparison.OrdinalIgnoreCase);

    private static bool IsPython(string name) => PythonName().IsMatch(name);

    /// <summary>Null when that can't be told, as for a path that starts in the project's folder.</summary>
    public bool? IsMissing(string command)
    {
        if (home.Place(command) is { } place)
        {
            // A drive that isn't plugged in right now.
            if (HomeFolder.IsAway(place)) return null;
            return !home.Exists(place) && !Names(place).Any(IsProgram);
        }
        if (command.Length == 0 || Unclear().IsMatch(command)) return null;
        if (Find(command) is not null) return false;
        // Without Python, Windows has a python.exe that opens the Store. Nobody can tell the two apart from here.
        return FindAll(command).Any() ? null : true;
    }

    /// <summary>
    /// Where a program went that was in one of the usual folders before, such as after a change to another
    /// version of Node. Not for a program inside a project, which may differ from another one with the same name.
    /// </summary>
    public string? NewPlace(string command)
    {
        if (home.Place(command) is not { } old) return null;
        var name = Path.GetFileNameWithoutExtension(old);
        // The last two for settings that came from a Mac.
        return UsualFolder().IsMatch(Paths.Parent(old) + "\\") || UsualOnMac().IsMatch(command) ? Find(HasEnding(old) ? name : Paths.Name(old)) : null;
    }

    [GeneratedRegex(@"[\\/$~%:\s]")]
    private static partial Regex Unclear();

    [GeneratedRegex(@"\A(?:python[\d.]*|pythonw)(?:\.exe)?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PythonName();

    [GeneratedRegex(@"\\(?:nodejs|npm|nvm\\[^\\]+|node-versions\\[^\\]+\\installation|Programs\\Python\\[^\\]+(?:\\Scripts)?|\.local\\bin|WinGet\\Links|scoop\\shims|chocolatey\\bin)\\\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsualFolder();

    [GeneratedRegex(@"\A(?:/usr/local/bin|/opt/homebrew/bin|/usr/bin|/bin)/[^/]+\z|/versions/node/")]
    private static partial Regex UsualOnMac();

    /// <summary>Commands of cmd itself, as in `cmd /c set NAME=x&amp;&amp; npx server`. There is no file with that name.</summary>
    [GeneratedRegex(@"\A@?(?:call|cd|chdir|copy|del|dir|echo|for|if|md|mkdir|path|popd|pushd|set|start|title|type)(?=[\s&]|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuiltIn();

    internal static bool IsBuiltIn(string program) => BuiltIn().IsMatch(program);

    /// <summary>What a server really runs. `cmd /c npx` only passes it on.</summary>
    public static string? Program(MCPServer server)
    {
        if (server.Command is not { } command || Paths.Name(command).ToLowerInvariant() is not ("cmd" or "cmd.exe")) return server.Command;
        return server.Table.List("args") is [string option, string program, ..] && option.Equals("/c", StringComparison.OrdinalIgnoreCase) && !IsBuiltIn(program) ? program : command;
    }
}
