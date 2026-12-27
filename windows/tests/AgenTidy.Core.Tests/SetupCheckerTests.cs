namespace AgenTidy.Core.Tests;

/// <summary>Every check is run on a setup with that one problem, fixed, and run again.</summary>
public sealed class SetupCheckerTests : SetupTest
{
    public SetupCheckerTests() => home.Program("claude", "codex", "agy", "sh");

    // MARK: Programs

    [Theory]
    [InlineData("\"/usr/local/bin/node\"", "/usr/local/bin/node")]
    [InlineData(@"'C:\Old Programs\nodejs\node.exe'", @"C:\Old Programs\nodejs\node.exe")]
    [InlineData(@"""C:\\Old Programs\\nodejs\\node.exe""", @"C:\Old Programs\nodejs\node.exe")]
    public void PointsToWhereAProgramWent(string written, string old)
    {
        Assert.False(File.Exists(old));
        home.Program("node");
        home.Write($"model = \"x\"\n\n[mcp_servers.notes]\ncommand = {written} # old\nargs = [\"a.js\"]\n", ".codex/config.toml");
        var finding = Only();
        Assert.Equal("notes can’t start in Codex", finding.Title);
        Assert.True(finding.IsClearCut);
        Assert.Equal(4, finding.Evidence[0].Line);
        FixAndUndo(finding, () => Assert.Equal(home[".local/bin/node.exe"], Assert.Single(Scan().Servers).Command));
    }

    [Fact]
    public void TurnsOffServersThatCannotStart()
    {
        home.Write("[mcp_servers.notes]\ncommand = \"no-such-program\"\n\n[mcp_servers.off]\ncommand = \"no-such-program\"\nenabled = false\n", ".codex/config.toml");
        home.Write("{\n  \"mcpServers\": {\n    \"mail\": {\n      \"command\": \"no-such-program\"\n    }\n  }\n}\n", ".gemini/config/mcp_config.json");
        var findings = Findings();
        Assert.Equal([@"program:~\.codex\config.toml:notes", @"program:~\.gemini\config\mcp_config.json:mail"], findings.Select(finding => finding.Id));
        Assert.DoesNotContain(findings, finding => finding.IsClearCut);
        FixAndUndo(findings[0], () => Assert.StartsWith("[mcp_servers.notes]\nenabled = false\ncommand", home.Text(".codex/config.toml")));
        FixAndUndo(findings[1], () => Assert.Contains("\"mail\": {\n      \"disabled\": true,\n", home.Text(".gemini/config/mcp_config.json")));
    }

    [Fact]
    public void RemovesAServerFromClaudeWithoutACopyOfTheSignIn()
    {
        home.Write("""
            {
              "oauthAccount": "private",
              "mcpServers": {
                "good": {
                  "command": "sh"
                },
                "gone": {
                  "command": "no-such-program",
                  "args": []
                }
              }
            }
            """, ".claude.json");
        FixAndUndo(Only(), () =>
        {
            Assert.Equal(["good"], home.Json(".claude.json")!.Table("mcpServers")!.Keys);
            var kept = Assert.Single(Directory.GetFiles(home.Changer.Folder, "*", SearchOption.AllDirectories));
            Assert.Equal("change.json", Paths.Name(kept));
            Assert.DoesNotContain("private", File.ReadAllText(kept));
        });
    }

    [Fact]
    public void LeavesServersAloneThatMayWork()
    {
        var away = Enumerable.Range('D', 23).Select(letter => (char)letter).Last(letter => !Directory.Exists(letter + ":\\"));
        home.Write($"""
            [mcp_servers.a]
            command = "sh"
            [mcp_servers.b]
            command = "./run.sh"
            [mcp_servers.c]
            command = '{away}:\Work\run.exe'
            [mcp_servers.d]
            url = "https://example.com/mcp"
            [mcp_servers.e]
            command = '\\server\share\run.exe'
            """, ".codex/config.toml");
        Assert.Equal(5, Scan().Servers.Count);
        Assert.Empty(Titles());
    }

    // MARK: Rules

    [Fact]
    public void RaisesTheLimitOfCodex()
    {
        home.Write(string.Concat(Enumerable.Repeat("Some rule for the shop.\n", 1500)), "shop/AGENTS.md");
        home.UseProjects([], ["shop"]);
        var finding = Only();
        Assert.Equal("codex-limit", finding.Id);
        Assert.True(finding.IsClearCut);
        FixAndUndo(finding, () => Assert.StartsWith("project_doc_max_bytes = 65536\n[projects.", home.Text(".codex/config.toml")));
        home.Write("project_doc_max_bytes = 40_000\n" + home.Text(".codex/config.toml"), ".codex/config.toml");
        Assert.Empty(Titles());
    }

    [Fact]
    public void IncludesRulesClaudeSkips()
    {
        home.Write("# Shop\nAsk before you deploy.\n", "shop/AGENTS.md");
        home.Write("# Shop\nBe brief.\n", "shop/CLAUDE.md");
        home.UseProjects(["shop"], []);
        var finding = Only();
        Assert.Equal(["Ask before you deploy.", "Be brief."], finding.Evidence.Select(quote => quote.Quote));
        Assert.False(finding.IsClearCut);
        FixAndUndo(finding, () => Assert.Equal("@AGENTS.md\n\n# Shop\nBe brief.\n", home.Text("shop/CLAUDE.md")));

        home.Write("First read AGENTS.md.\n", "shop/CLAUDE.md");
        Assert.Empty(Titles());
        // A copy with the line ends of Windows.
        home.Write("# Shop\r\nAsk before you deploy.\r\n", "shop/CLAUDE.md");
        Assert.Empty(Titles());
    }

    [Fact]
    public void FindsWhereAnImportWent()
    {
        home.Write("Follow the tone in @docs/style.md, always.\n", "shop/CLAUDE.md");
        home.Write("x", "shop/writing/style.md");
        home.UseProjects(["shop"], []);
        var finding = Only();
        Assert.True(finding.IsClearCut);
        FixAndUndo(finding, () => Assert.Equal("Follow the tone in @writing/style.md, always.\n", home.Text("shop/CLAUDE.md")));
    }

    [Fact]
    public void TakesOutImportsOfNothing()
    {
        home.Write("""
            # Me
            @gone.md
            See @here.md. Ask @ada, use @types/node, or `@code.md`.
            ```
            @fenced.md
            ```
            <!-- @comment.md -->
            Read @~/nowhere/more.md first.

            """, ".claude/CLAUDE.md");
        home.Write("x", ".claude/here.md");
        var findings = Findings();
        Assert.Equal([@"import:~\.claude\CLAUDE.md:gone.md", @"import:~\.claude\CLAUDE.md:~/nowhere/more.md"], findings.Select(finding => finding.Id));
        Assert.Equal([true, false], findings.Select(finding => finding.IsClearCut));
        FixAndUndo(findings[0], () => Assert.StartsWith("# Me\nSee @here.md", home.Text(".claude/CLAUDE.md")!.ReplaceLineEndings("\n")));
    }

    [Fact]
    public void TurnsBackslashesInImportsAround()
    {
        home.Write("Read @docs\\style.md first.\r\n", ".claude/CLAUDE.md");
        home.Write("x", ".claude/docs/style.md");
        var finding = Only();
        Assert.Equal("Claude Code skips a file with backslashes", finding.Title);
        FixAndUndo(finding, () => Assert.Equal("Read @docs/style.md first.\r\n", home.Text(".claude/CLAUDE.md")));
    }

    [Fact]
    public void KeepsOneOfTheSameRules()
    {
        const string Rule = "- Run every test before you push anything.";
        home.Write($"# A\n{Rule}\n- Short one.\n- Short one.\n{Rule}\n  with more below it\n{Rule}\n", ".claude/CLAUDE.md");
        var finding = Only();
        Assert.True(finding.IsClearCut);
        Assert.Equal([2, 7], finding.Evidence.Select(quote => quote.Line));
        FixAndUndo(finding, () => Assert.Equal($"# A\n{Rule}\n- Short one.\n- Short one.\n{Rule}\n  with more below it\n", home.Text(".claude/CLAUDE.md")));

        home.Write($"# A\n{Rule}\n\n# B\n{Rule}\n", ".claude/CLAUDE.md");
        Assert.False(Only().IsClearCut);
        home.Write($"```\n{Rule}\n{Rule}\n```\n", ".claude/CLAUDE.md");
        Assert.Empty(Titles());
    }

    // MARK: Skills and links

    [Fact]
    public void LinksOldGeminiSkills()
    {
        home.Write("x", ".gemini/skills/report/SKILL.md");
        home.Write("x", ".gemini/skills/shared/SKILL.md");
        home.Write("x", ".agents/skills/shared/SKILL.md");
        var finding = Only();
        Assert.Equal(["report"], finding.Evidence.Select(quote => quote.Quote));
        FixAndUndo(finding, () =>
        {
            Assert.Equal("x", home.Text(".gemini/config/skills/report/SKILL.md"));
            Assert.Equal(["report", "shared"], Scan().Skills.Select(skill => skill.Name));
        });
        // Gemini CLI still reads the old folder.
        home.Program("gemini.cmd");
        Assert.Empty(Titles());
    }

    [Fact]
    public void RemovesLinksToNothing()
    {
        home.Link(".claude/skills/gone", "old/gone");
        home.Write("x", ".claude/skills/here/SKILL.md");
        var finding = Only();
        Assert.Equal("The skill gone leads nowhere", finding.Title);
        Assert.True(finding.IsClearCut);
        FixAndUndo(finding, () => Assert.Equal(["here"], home.Children(".claude/skills")));
    }

    [Fact]
    public void KeepsLinksToADriveThatIsNotPluggedIn()
    {
        Assert.SkipUnless(Links.CanLinkToFiles, "Needs Developer Mode.");
        var away = Enumerable.Range('D', 23).Select(letter => (char)letter).Last(letter => !Directory.Exists(letter + ":\\"));
        Directory.CreateDirectory(home[".claude/skills"]);
        Directory.CreateSymbolicLink(home[".claude/skills/away"], $@"{away}:\skills\away");
        Directory.CreateSymbolicLink(home[".claude/skills/network"], @"\\no-such-computer\skills\x");
        Assert.Empty(Titles());
    }

    [Fact]
    public void TidiesLinksLeftByGeminiCLI()
    {
        home.Link(".gemini/skills/one", "old/one");
        home.Link(".gemini/skills/two", "old/two");
        var finding = Only();
        Assert.Equal((FindingGroup.Tidy, "2 skills lead nowhere"), (finding.Group, finding.Title));
        FixAndUndo(finding, () => Assert.Empty(home.Children(".gemini/skills")));
    }

    // MARK: Keys

    [Fact]
    public void MovesKeysOutOfSharedFiles()
    {
        const string Key = "ntn_4f9a8b7c6d5e4f3a2b1c";
        home.Write($"{{\n  \"mcpServers\": {{\n    \"notion\": {{\n      \"command\": \"sh\",\n      \"env\": {{\n        \"NOTION_TOKEN\": \"{Key}\",\n        \"MODE\": \"fast\"\n      }}\n    }}\n  }}\n}}\n", "shop/.mcp.json");
        home.Write("x", "shop/.git/HEAD");
        home.UseProjects(["shop"], []);
        var finding = Only();
        Assert.DoesNotContain(finding.Evidence, quote => quote.Quote.Contains(Key));
        Assert.DoesNotContain(Shown(finding, 0), line => line.Contains(Key));
        FixAndUndo(finding, () =>
        {
            Assert.Contains("\"NOTION_TOKEN\": \"${NOTION_TOKEN}\",\n        \"MODE\": \"fast\"", home.Text("shop/.mcp.json"));
            Assert.Equal(Key, home.Variables.Own("NOTION_TOKEN"));
            // The variable itself is not written into the history. The copy of the old file has it, as on a Mac.
            Assert.DoesNotContain(Key, SetVariableStep());
        });
        // Taken for something else.
        home.Variables.Set("Notion_Token", "other");
        Assert.Empty(Titles());
        home.Variables.Remove("Notion_Token");
        home.Write(".mcp.json\n", "shop/.gitignore");
        Assert.Empty(Titles());
    }

    private string SetVariableStep() => Json.Write(Json.Table(home.Changer.Load()[0].Text)!.List("steps")![1]);

    [Fact]
    public void TakesKeysOutOfRules()
    {
        const string Key = "sk-proj-AbCdEfGh1234567890abcd";
        home.Write($"# Me\nUse {Key} for images.\n", ".claude/CLAUDE.md");
        var finding = Only();
        Assert.False(finding.IsClearCut);
        Assert.DoesNotContain(finding.Evidence, quote => quote.Quote.Contains(Key));
        FixAndUndo(finding, () => Assert.Equal("# Me\nUse [ask me for this key] for images.\n", home.Text(".claude/CLAUDE.md")));
    }
}
