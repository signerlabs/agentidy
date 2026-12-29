using System.Diagnostics;

namespace AgenTidy.Core.Tests;

/// <summary>Every test builds a home folder of its own and never looks at the real one.</summary>
public sealed class PCScannerTests : IDisposable
{
    private readonly TemporaryHome home = new();

    public PCScannerTests()
    {
        // Claude Code says its version in the program, and Codex in a file next to it.
        Directory.CreateDirectory(home[".local/bin"]);
        File.Copy(Curl, home[".local/bin/claude.exe"]);
        const string Release = ".codex/packages/standalone/releases/0.177.4-x86_64-pc-windows-msvc";
        home.Write("x", Release + "/bin/codex.exe");
        home.Link("AppData/Local/Programs/OpenAI/Codex/bin", Release + "/bin");
    }

    private static string Curl => Path.Combine(Environment.SystemDirectory, "curl.exe");

    public void Dispose() => home.Dispose();

    [Fact]
    public void ReadsVersionsWithoutStartingAnything()
    {
        var result = home.Scan();
        var version = string.Join('.', FileVersionInfo.GetVersionInfo(Curl).ProductVersion!.Split('.').Take(3));
        Assert.Equal([new ToolInstall(InstallPlace.Terminal, version)], result.Installs[AITool.Claude]);
        // From the name of the folder.
        Assert.Equal([new ToolInstall(InstallPlace.Terminal, "0.177.4")], result.Installs[AITool.Codex]);
        Assert.False(result.Installs.ContainsKey(AITool.Gemini));

        home.Write("{\"version\": \"0.178.0\"}", ".codex/packages/standalone/releases/0.177.4-x86_64-pc-windows-msvc/codex-package.json");
        Assert.Equal("0.178.0", home.Scan().Installs[AITool.Codex][0].Version);
    }

    [Fact]
    public void ReadsVersionsOfNpmPackages()
    {
        File.Delete(home[".local/bin/claude.exe"]);
        home.Write("@echo off", "AppData/Roaming/npm/claude.cmd");
        home.Write("{\"version\": \"2.1.354\"}", "AppData/Roaming/npm/node_modules/@anthropic-ai/claude-code/package.json");
        Assert.Equal([new ToolInstall(InstallPlace.Terminal, "2.1.354")], home.Scan().Installs[AITool.Claude]);
    }

    [Fact]
    public void FindsPersonalAndProjectRules()
    {
        home.Write("me", ".claude/CLAUDE.md");
        home.Write("codex", ".codex/AGENTS.md");
        home.Write("gemini", ".gemini/GEMINI.md");
        home.Write("work", "Work/CLAUDE.md");
        home.Write("shop", "Work/shop/CLAUDE.md");
        home.Write("shop agents", "Work/shop/AGENTS.md");
        home.Write("notes", "notes/AGENTS.md");
        home.UseProjects(["Work/shop", "gone"], ["notes", "Work/shop"]);
        // Gemini isn't installed. Claude Code reads AGENTS.md only where there is no CLAUDE.md. Codex notes small letters.
        Assert.Equal(new Dictionary<string, ToolSet>
        {
            [@"~\.claude\CLAUDE.md"] = [AITool.Claude], [@"~\.codex\AGENTS.md"] = [AITool.Codex],
            [@"~\Work\CLAUDE.md"] = [AITool.Claude], [@"~\Work\shop\CLAUDE.md"] = [AITool.Claude],
            [@"~\Work\shop\AGENTS.md"] = [AITool.Codex], [@"~\notes\AGENTS.md"] = [AITool.Claude, AITool.Codex]
        }, Agents());
    }

    [Fact]
    public void CountsALinkedFileOnce()
    {
        Assert.SkipUnless(Links.CanLinkToFiles, "Needs Developer Mode.");
        home.Write("shared", ".claude/CLAUDE.md");
        home.Link(".codex/AGENTS.md", ".claude/CLAUDE.md");
        Assert.Equal(new Dictionary<string, ToolSet> { [@"~\.claude\CLAUDE.md"] = [AITool.Claude, AITool.Codex] }, Agents());
    }

    [Fact]
    public void CodexStartsAtTheRepositoryAndPrefersOverrides()
    {
        home.Write("above", "Work/AGENTS.md");
        home.Write("top", "Work/repo/AGENTS.md");
        home.Write("", "Work/repo/app/AGENTS.override.md");
        home.Write("app", "Work/repo/app/AGENTS.md");
        home.Write("override", "Work/repo/web/AGENTS.override.md");
        home.Write("web", "Work/repo/web/AGENTS.md");
        home.Write("x", "Work/repo/.git/HEAD");
        home.UseProjects([], ["Work/repo/app", "Work/repo/web"]);
        Assert.Equal([@"~\Work\repo\AGENTS.md", @"~\Work\repo\app\AGENTS.md", @"~\Work\repo\web\AGENTS.override.md"],
            Agents().Where(pair => pair.Value.Contains(AITool.Codex)).Select(pair => pair.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void StartsAtTheInnerRepository()
    {
        home.Write("outer", "Work/AGENTS.md");
        home.Write("inner", "Work/repo/AGENTS.md");
        home.Write("app", "Work/repo/app/AGENTS.md");
        home.Write("x", "Work/.git/HEAD");
        home.Write("x", "Work/repo/.git/HEAD");
        home.UseProjects(["Work/repo/app"], []);
        // Claude Code goes on above the repository.
        Assert.Equal(new Dictionary<string, ToolSet>
        {
            [@"~\Work\AGENTS.md"] = [AITool.Claude], [@"~\Work\repo\AGENTS.md"] = [AITool.Claude, AITool.Codex],
            [@"~\Work\repo\app\AGENTS.md"] = [AITool.Claude, AITool.Codex]
        }, Agents());
    }

    [Fact]
    public void ClaudeReadsAgentsFilesAsItsSettingSays()
    {
        home.Write("claude", "shop/CLAUDE.md");
        home.Write("agents", "shop/AGENTS.md");
        home.Write("hidden", "notes/.claude/AGENTS.md");
        home.UseProjects(["shop", "notes"], []);
        void Choose(string files) => home.Write("""{"pluginConfigs":{"cc-plugin-agents-md@builtin":{"options":{"instructionFiles":"FILES"}}}}""".Replace("FILES", files), ".claude/settings.json");
        Assert.Equal([@"~\notes\.claude\AGENTS.md", @"~\shop\CLAUDE.md"], ReadBy(AITool.Claude));
        Choose("claude-md-and-agents-md");
        Assert.Equal([@"~\notes\.claude\AGENTS.md", @"~\shop\AGENTS.md", @"~\shop\CLAUDE.md"], ReadBy(AITool.Claude));
        Choose("claude-md");
        Assert.Equal([@"~\shop\CLAUDE.md"], ReadBy(AITool.Claude));
    }

    [Fact]
    public void CodexLeavesOutProjectsItDoesNotTrust()
    {
        home.Write("top", "repo/AGENTS.md");
        home.Write("app", "repo/app/AGENTS.md");
        home.Write("x", "repo/.git/HEAD");
        IEnumerable<string> Codex(params (string Path, string Level)[] levels)
        {
            home.Write(string.Join('\n', levels.Select(one => $"[projects.'{home[one.Path].ToLowerInvariant()}']\ntrust_level = \"{one.Level}\"\n")), ".codex/config.toml");
            return ReadBy(AITool.Codex);
        }
        Assert.Empty(Codex(("repo", "untrusted")));
        Assert.Equal([@"~\repo\AGENTS.md"], Codex(("repo", "trusted"), ("repo/app", "untrusted")));
        Assert.Equal([@"~\repo\AGENTS.md", @"~\repo\app\AGENTS.md"], Codex(("repo", "untrusted"), ("repo/app", "trusted")));
    }

    [Fact]
    public void GeminiReadsOnlyFilesRightInARulesFolder()
    {
        File.Copy(Curl, home[".local/bin/agy.exe"]);
        home.Write("a", ".gemini/config/rules/one.md");
        home.Write("b", ".gemini/config/rules/more/two.md");
        home.Write("c", "shop/.agents/rules/three.md");
        home.Write("d", "shop/.agents/rules/more/four.md");
        home.UseProjects(["shop"], []);
        Assert.Equal([@"~\.gemini\config\rules\one.md", @"~\shop\.agents\rules\three.md"], ReadBy(AITool.Gemini));
    }

    private IEnumerable<string> ReadBy(AITool tool) => Agents().Where(pair => pair.Value.Contains(tool)).Select(pair => pair.Key).Order(StringComparer.Ordinal);

    [Fact]
    public void LeavesOutEmptyFilesCopiesAndPlacesOutsideHome()
    {
        home.Write(" \r\n", ".claude/CLAUDE.md");
        home.Write("copy", "app/.claude/worktrees/one/CLAUDE.md");
        home.UseProjects(["app/.claude/worktrees/one", "../../../../../../../../Windows"], []);
        Assert.Empty(Agents());
    }

    private Dictionary<string, ToolSet> Agents() => home.Scan().RuleFiles.ToDictionary(file => file.Path, file => file.Agents);
}
