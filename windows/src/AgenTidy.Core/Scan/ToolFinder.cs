using System.Diagnostics;
using System.Text.RegularExpressions;

namespace AgenTidy.Core;

/// <summary>Finds the installed agents and their versions. Reads what stands next to a program, and never starts one.</summary>
public sealed partial class ToolFinder(HomeFolder home, IMachine machine, ProgramFinder programs)
{
    public IReadOnlyList<ToolInstall> Installs(AITool tool)
    {
        List<ToolInstall> installs = [];
        if (Program(tool) is { } program) installs.Add(new(InstallPlace.Terminal, VersionOf(program, tool)));
        if (Desktop(tool) is { } desktop) installs.Add(desktop);
        return installs;
    }

    // MARK: In the terminal

    private string? Program(AITool tool) => tool switch
    {
        // An older desktop app leaves a Claude.exe of its own where Windows looks for programs.
        AITool.Claude => programs.FindAll("claude").FirstOrDefault(place => !ProgramFinder.IsAlias(place) && Details(place)?.ProductName != "Claude"),
        AITool.Codex => programs.Find("codex") ?? home.Children(home["AppData/Local/Microsoft/WinGet/Packages"]).Where(folder => Paths.Name(folder).Starts("OpenAI.Codex_"))
            .SelectMany(home.Children).FirstOrDefault(file => Paths.Name(file).Starts("codex-") && Paths.Extension(file) == "exe"),
        _ => programs.Find("agy") ?? programs.Find("gemini")
    };

    private string? VersionOf(string program, AITool tool)
    {
        if (Paths.Extension(program) is "cmd" or "bat")
        {
            var package = tool switch { AITool.Claude => "@anthropic-ai/claude-code", AITool.Codex => "@openai/codex", _ => "@google/gemini-cli" };
            return Short(home.Json(Paths.Join(Paths.Parent(program), $"node_modules/{package}/package.json"))?.Text("version"));
        }
        var real = Links.Resolve(Behind(program));
        var folder = Paths.Parent(real);
        var version = tool switch
        {
            AITool.Claude => Short(Details(real)?.ProductVersion),
            AITool.Codex => new[] { folder, Paths.Parent(folder) }.Select(place => Short(home.Json(Paths.Join(place, "codex-package.json"))?.Text("version"))).FirstOrDefault(found => found is not null)
                ?? (program.Contains(@"\WinGet\", StringComparison.OrdinalIgnoreCase) ? Short(machine.App("OpenAI.Codex_")?.Version) : null),
            _ => null
        };
        // Some installers put each version in a folder named after it.
        return version ?? real.Split('\\').Reverse().Select(part => FolderVersion().Match(part)).Where(match => match.Success).Select(match => match.Groups[1].Value).FirstOrDefault();
    }

    /// <summary>Scoop starts programs through a small one of its own, and notes the real one next to it.</summary>
    private static string Behind(string program) =>
        TextFile.Read(Path.ChangeExtension(program, "shim")) is { } shim && ShimPath().Match(shim.Text) is { Success: true } match ? match.Groups[1].Value : program;

    private static FileVersionInfo? Details(string program)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(program);
        }
        catch (Exception error) when (Files.IsExpected(error))
        {
            return null;
        }
    }

    // MARK: On the desktop

    /// <summary>With the version of the agent inside the app, which is not the app's own version. Null when the app doesn't say.</summary>
    private ToolInstall? Desktop(AITool tool)
    {
        const string Local = "AppData/Local/";
        bool Any(params string[] paths) => paths.Any(path => home.Exists(home[path]));
        switch (tool)
        {
            case AITool.Claude:
                string[] families = ["Claude_pzs8sxrjxfjjc", "AnthropicPBC.Claude_fnn82j28hfe8t"];
                if (!families.Any(machine.HasPackage) && !Any(Local + "AnthropicClaude/claude.exe", "scoop/apps/claude/current/claude.exe")) return null;
                var folders = families.SelectMany(family => new[] { $"{Local}Claude-Data/{family.ToLowerInvariant()}", $"{Local}Packages/{family}/LocalCache/Roaming/Claude" })
                    .Concat([Local + "Claude-Data", "AppData/Roaming/Claude", Local + "Claude-3p"]);
                return new(InstallPlace.Desktop, folders.SelectMany(folder => home.Children(home[folder + "/claude-code"])).Select(Paths.Name)
                    .Where(name => WholeVersion().IsMatch(name)).MaxBy(name => Version.Parse(name)));
            // It ships as ChatGPT, and doesn't say which Codex is inside.
            case AITool.Codex: return machine.HasPackage("OpenAI.Codex_2p2nqsd0c76g0") ? new(InstallPlace.Desktop, null) : null;
            default:
                if (machine.App("121a0be4-63bd-531e-acf8-fc3924c7e984") is { } app) return new(InstallPlace.Desktop, Short(app.Version));
                return new[] { Local + "Programs/antigravity/Antigravity.exe", "scoop/apps/antigravity/current/Antigravity.exe" }.Select(path => home[path])
                    .FirstOrDefault(home.Exists) is { } program ? new(InstallPlace.Desktop, Short(Details(program)?.ProductVersion)) : null;
        }
    }

    private static string? Short(string? version) => version is not null && StartVersion().Match(version) is { Success: true } match ? match.Value : null;

    [GeneratedRegex(@"\A\d+\.\d+\.\d+")]
    private static partial Regex StartVersion();

    [GeneratedRegex(@"\A\d{1,9}\.\d{1,9}\.\d{1,9}\z")]
    private static partial Regex WholeVersion();

    [GeneratedRegex(@"\A(\d+\.\d+\.\d+)(?:\z|[-+_@])")]
    private static partial Regex FolderVersion();

    [GeneratedRegex("""(?m)^\s*path\s*=\s*"?([^"\r\n]+?)"?\s*$""")]
    private static partial Regex ShimPath();
}
