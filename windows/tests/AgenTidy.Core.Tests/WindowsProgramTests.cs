namespace AgenTidy.Core.Tests;

/// <summary>How a program is found: by the endings of Windows, and never by starting it.</summary>
public sealed class WindowsProgramTests : SetupTest
{
    public WindowsProgramTests() => home.Program("claude", "codex");

    private ProgramFinder Finder(IMachine? machine = null) => new(home.Folder, machine ?? new TestMachine());

    [Fact]
    public void GoesByTheEndingsOfWindows()
    {
        // npm puts both of them there. Only Git Bash can start the first one.
        home.Write("#!/bin/sh", "AppData/Roaming/npm/npx");
        Assert.True(Finder().IsMissing("npx"));
        home.Write("@echo off", "AppData/Roaming/npm/npx.cmd");
        Assert.False(Finder().IsMissing("npx"));
        Assert.False(Finder().IsMissing("NPX.CMD"));
        Assert.True(Finder().IsMissing("npx.exe"));
        Assert.True(Finder(new TestMachine { ProgramEndings = [".exe"] }).IsMissing("npx"));
        Assert.False(Finder().IsMissing(home["AppData/Roaming/npm/npx"]));
        Assert.False(Finder().IsMissing(@"%APPDATA%\npm\npx"));
    }

    [Fact]
    public void LooksWhereWindowsLooks()
    {
        home.Write("x", "tools/first/uvx.exe");
        home.Write("x", "tools/second/uvx.exe");
        var finder = Finder(new TestMachine { SearchFolders = [home["tools/first"], home["tools/second"]] });
        Assert.Equal(home["tools/first/uvx.exe"], finder.Find("uvx"));
        // The first word of a command, a variable or a path in the project say nothing.
        Assert.Null(finder.IsMissing("uvx --from x"));
        Assert.Null(finder.IsMissing("${TOOL}"));
        Assert.Null(finder.IsMissing("%TOOL%"));
        Assert.Null(finder.IsMissing(@".\run.cmd"));
        Assert.Null(finder.IsMissing(@"\\server\share\run.exe"));
    }

    [Fact]
    public void DoesNotTrustThePythonOfTheStore()
    {
        home.Write("", "AppData/Local/Microsoft/WindowsApps/python.exe");
        Assert.Null(Finder().IsMissing("python"));
        home.Write("x", "AppData/Local/Programs/Python/Python314/python.exe");
        Assert.False(Finder().IsMissing("python"));
    }

    [Fact]
    public void LeavesOutOtherComputersOnThePath() =>
        Assert.Equal([@"C:\a b", @"C:\c", Environment.SystemDirectory], Machine.Folders([@"C:\a b;\\server\tools;relative; ""C:\c\"" ;;c:\A B", null]));

    /// <summary>Both work with today's agents, so neither is reported.</summary>
    [Fact]
    public void AcceptsNpxWithAndWithoutCmd()
    {
        home.Program("npx.cmd");
        home.Write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"command\": \"npx\",\n      \"args\": [\"-y\", \"a\"]\n    },\n    \"b\": {\n      \"command\": \"cmd\",\n      \"args\": [\"/c\", \"npx\", \"-y\", \"b\"]\n    }\n  }\n}\n", ".claude.json");
        Assert.Empty(Titles());
    }

    [Fact]
    public void LooksBehindCmd()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"b\": {\n      \"command\": \"cmd\",\n      \"args\": [\n        \"/c\",\n        \"no-such-program\"\n      ]\n    }\n  }\n}\n", ".claude.json");
        var finding = Only();
        Assert.Equal(("b can’t start in Claude Code", "\"no-such-program\"", 7), (finding.Title, finding.Evidence[0].Quote, finding.Evidence[0].Line));
        FixAndUndo(finding, () => Assert.Empty(Scan().Servers));
    }

    /// <summary>Such as `cmd /c set NAME=x&& npx b`. There is no program called set.</summary>
    [Theory]
    [InlineData("set NAME=x&& npx b"), InlineData("set"), InlineData("ECHO")]
    public void KnowsWhatCmdDoesItself(string argument)
    {
        home.Write($"{{\n  \"mcpServers\": {{\n    \"b\": {{\n      \"command\": \"cmd\",\n      \"args\": [\n        \"/c\",\n        \"{argument}\"\n      ]\n    }}\n  }}\n}}\n", ".claude.json");
        Assert.Empty(Titles());
    }

    /// <summary>A Mac has no cmd. What only cmd can run stays as it is, though, or it would break here too.</summary>
    [Theory]
    [InlineData("npx", "npx"), InlineData("set NAME=x&& npx b", "cmd"), InlineData("echo", "cmd"), InlineData("npx -y b", "cmd")]
    public void BacksUpWithoutCmdWhereThatWorks(string argument, string command) =>
        Assert.Equal(command, BackupMaker.Plainly(new() { ["command"] = "cmd", ["args"] = new JsonList(["/c", argument]) }).Text("command"));

    [Fact]
    public void LeavesServersAloneThatAreOff()
    {
        home.Program("node");
        const string Server = "[mcp_servers.a]\ncommand = 'C:\\Old Programs\\nodejs\\node.exe'\n";
        home.Write(Server, ".codex/config.toml");
        Only();
        home.Write(Server + "enabled = false\n", ".codex/config.toml");
        Assert.Empty(Titles());
    }

    [Fact]
    public void FindsAProgramThatMovedInJson()
    {
        home.Program("node");
        home.Write("{\r\n  \"mcpServers\": {\r\n    \"b\": {\r\n      \"command\": \"C:\\\\Old Programs\\\\nodejs\\\\node.exe\"\r\n    }\r\n  }\r\n}\r\n", ".claude.json");
        var finding = Only();
        Assert.Equal(@"Use ~\.local\bin\node.exe", finding.Options[0].Title);
        FixAndUndo(finding, () =>
        {
            Assert.Equal(home[".local/bin/node.exe"], Assert.Single(Scan().Servers).Command);
            Assert.DoesNotContain("\n", home.Text(".claude.json")!.Replace("\r\n", ""));
        });
    }
}
