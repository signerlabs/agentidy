namespace AgenTidy.Core.Tests;

/// <summary>Where a scan looks on Windows, and where it doesn't.</summary>
public sealed class WindowsPlacesTests : IDisposable
{
    /// <summary>`other` stands for a folder on another drive.</summary>
    private readonly TemporaryHome home = new(), other = new();

    public WindowsPlacesTests() => home.Program("claude", "codex", "agy");

    public void Dispose()
    {
        home.Dispose();
        other.Dispose();
    }

    private ScanResult Scan(Func<string, bool>? isBuiltIn, IMachine? machine = null) => new PCScanner(new HomeFolder(home.Url, isBuiltIn), home.Variables, machine).Scan();

    private void UseOther(string more = "")
    {
        other.Write("# Shop\nBe brief.\n", "Shop/CLAUDE.md");
        home.Write($"{{\"projects\": {{\"{other.Key("Shop")}\": {{{more}}}}}}}", ".claude.json");
        home.Write($"[projects.'{other["Shop"].ToLowerInvariant()}']\ntrust_level = \"trusted\"\n", ".codex/config.toml");
    }

    [Fact]
    public void ReadsProjectsOutsideOfTheHomeFolder()
    {
        UseOther();
        var scan = Scan(_ => true);
        // Noted by both, with different slashes and letters, and shown as it is on disk.
        Assert.Equal([other["Shop"]], scan.Projects);
        Assert.Equal([other["Shop/CLAUDE.md"]], scan.RuleFiles.Select(file => file.Path));
    }

    [Fact]
    public void FixesProjectsOutsideOfTheHomeFolder()
    {
        UseOther();
        other.Write("# Shop\nAsk first.\n", "Shop/AGENTS.md");
        var finding = Assert.Single(Scan(_ => true).Findings);
        Assert.Equal($"unread:{other["Shop"]}", finding.Id);
        var before = other.Contents();
        var change = home.Changer.Apply(finding.Options[0].Actions, "", "");
        Assert.StartsWith("@AGENTS.md\n", other.Text("Shop/CLAUDE.md"));
        Assert.Empty(Scan(_ => true).Findings);
        home.Changer.Undo(change);
        Assert.Equal(before, other.Contents());
    }

    [Fact]
    public void LeavesOutDrivesThatCanBeUnplugged()
    {
        UseOther();
        List<string> asked = [];
        Assert.Empty(Scan(root =>
        {
            asked.Add(root);
            return false;
        }).Projects);
        Assert.All(asked, root => Assert.Equal(Path.GetPathRoot(other.Url), root, ignoreCase: true));
    }

    [Fact]
    public void NeverLooksAtAnotherComputer()
    {
        home.Write("""{"projects": {"//no-such-computer/share/shop": {}, "\\\\no-such-computer\\share\\blog": {}}}""", ".claude.json");
        home.Write("[projects.'\\\\?\\UNC\\no-such-computer\\share\\shop']\ntrust_level = \"trusted\"\n", ".codex/config.toml");
        List<string> asked = [];
        var time = System.Diagnostics.Stopwatch.StartNew();
        Assert.Empty(Scan(root =>
        {
            asked.Add(root);
            return true;
        }).Projects);
        Assert.Empty(asked);
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ReadsFoldersWithTheLongPathMark()
    {
        other.Write("x", "Shop/CLAUDE.md");
        home.Write($"[projects.'\\\\?\\{other["Shop"]}']\ntrust_level = \"trusted\"\n", ".codex/config.toml");
        Assert.Equal([other["Shop"]], Scan(_ => true).Projects);
    }

    [Fact]
    public void StaysInTheHomeFolderWithAnotherHome()
    {
        UseOther();
        Assert.Empty(home.Launch().Scanner().Scan().Projects);
    }

    [Fact]
    public void BacksUpNothingOutsideOfTheHomeFolder()
    {
        UseOther("\"mcpServers\": {\"db\": {\"command\": \"npx\"}}");
        other.Write("Out here.\n", "tone.md");
        other.Write("---\nname: s\n---\n", "Shop/.claude/skills/s/SKILL.md");
        home.Write($"In here.\n@{other.Key("tone.md")}\n", ".claude/CLAUDE.md");
        var folder = new HomeFolder(home.Url, _ => true);
        var scan = Scan(_ => true);
        Assert.Contains(scan.Servers, server => server.Name == "db");
        Assert.Contains(scan.Skills, skill => skill.Name == "s");
        Assert.Equal(["~/.claude/CLAUDE.md"], new BackupMaker(folder, scan).Backup().Items.Select(item => item.Path));
    }

    /// <summary>Like the Mac app, which doesn't look at them either.</summary>
    [Fact]
    public void IgnoresOtherConfigFolders()
    {
        home.Write("me", ".claude/CLAUDE.md");
        other.Write("not me", "CLAUDE.md");
        other.Write("not me", "AGENTS.md");
        string[] names = ["CLAUDE_CONFIG_DIR", "CODEX_HOME"];
        try
        {
            foreach (var name in names) Environment.SetEnvironmentVariable(name, other.Url);
            Assert.Equal([@"~\.claude\CLAUDE.md"], Scan(_ => true).RuleFiles.Select(file => file.Path));
        }
        finally
        {
            foreach (var name in names) Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public void ReadsWhatAnAdministratorSet()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"url\": \"https://example.com/${FROM_FILE}/${FROM_REGISTRY}\"\n    }\n  }\n}\n", ".claude.json");
        string[] Missing(string? policy) => [.. Scan(null, new TestMachine { ProgramFiles = other.Url, ClaudePolicy = policy }).Findings.Select(finding => finding.Id)];
        Assert.Equal(["missing-key:claude:FROM_FILE", "missing-key:claude:FROM_REGISTRY"], Missing(null));
        other.Write("{\"env\": {\"FROM_FILE\": \"1\"}}", "ClaudeCode/managed-settings.json");
        Assert.Equal(["missing-key:claude:FROM_REGISTRY"], Missing(null));
        // The registry counts instead of the file, not next to it.
        Assert.Equal(["missing-key:claude:FROM_FILE"], Missing("{\"env\": {\"FROM_REGISTRY\": \"1\"}}"));
        Assert.Equal(["missing-key:claude:FROM_REGISTRY"], Missing("not json"));
    }

    [Fact]
    public void FindsDesktopApps()
    {
        File.Delete(home[".local/bin/claude.exe"]);
        File.Delete(home[".local/bin/codex.exe"]);
        home.Write("x", "AppData/Local/Claude-Data/claude_pzs8sxrjxfjjc/claude-code/2.1.99/claude.exe");
        home.Write("x", "AppData/Local/Claude-Data/claude_pzs8sxrjxfjjc/claude-code/2.1.354/claude.exe");
        var installs = Scan(null, new TestMachine { Packages = ["Claude_pzs8sxrjxfjjc", "OpenAI.Codex_2p2nqsd0c76g0"] }).Installs;
        Assert.Equal([new ToolInstall(InstallPlace.Desktop, "2.1.354")], installs[AITool.Claude]);
        Assert.Equal([new ToolInstall(InstallPlace.Desktop, null)], installs[AITool.Codex]);
    }

    // MARK: Paths

    [Theory]
    [InlineData(@"~\.claude\a.md")]
    [InlineData("~/.claude/a.md")]
    [InlineData("$HOME/.claude/a.md")]
    [InlineData("${HOME}/.claude/a.md")]
    [InlineData(@"%USERPROFILE%\.claude\a.md")]
    [InlineData(@"%userprofile%/.claude/a.md")]
    [InlineData(@"$env:USERPROFILE\.claude\a.md")]
    public void KnowsEveryWayToWriteTheHomeFolder(string path) => Assert.Equal(home[".claude/a.md"], home.Folder.Place(path));

    [Fact]
    public void KnowsOtherPlaces()
    {
        Assert.Equal(home["AppData/Roaming/x"], home.Folder.Place(@"%APPDATA%\x"));
        Assert.Equal(home["AppData/Local/x"], home.Folder.Place(@"%LocalAppData%/x"));
        Assert.Equal(@"D:\work\a", home.Folder.Place("/d/work/a"));
        Assert.Equal(@"D:\work\a", home.Folder.Place("D:/work/./b/../a"));
        Assert.Null(home.Folder.Place("a.md"));
        Assert.Null(home.Folder.Place(@".\a.md"));
        Assert.Equal(@"~\.claude\a.md", home.Folder.ShortPath(home.Url.ToUpperInvariant() + @"\.claude\a.md"));
        Assert.Equal(@"D:\a.md", home.Folder.ShortPath(@"D:\a.md"));
        // Only starts with the same letters.
        Assert.Equal(home.Url + @"2\a.md", home.Folder.ShortPath(home.Url + @"2\a.md"));
    }
}
