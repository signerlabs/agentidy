namespace AgenTidy.Core.Tests;

/// <summary>
/// Rule files without a trigger, skills and servers that are there twice, missing keys and unused skills.
/// Every check has to find its problem, fix it, put everything back, and stay silent when in doubt.
/// </summary>
public sealed class MoreCheckTests : SetupTest
{
    public MoreCheckTests() => home.Program("claude", "codex", "agy", "notes-server", "sh");

    // MARK: Rule files Antigravity skips

    [Fact]
    public void LetsRulesWithoutATriggerApply()
    {
        home.Write("# Style\nBe brief.\n", ".gemini/config/rules/style.md");
        var finding = Only();
        Assert.Equal((@"skipped-rule:~\.gemini\config\rules\style.md", FindingGroup.Broken, true), (finding.Id, finding.Group, finding.IsClearCut));
        Assert.Equal(["# Style"], finding.Evidence.Select(quote => quote.Quote));
        FixAndUndo(finding, () => Assert.Equal("---\ntrigger: always_on\n---\n\n# Style\nBe brief.\n", home.Text(".gemini/config/rules/style.md")));
    }

    [Fact]
    public void CorrectsTriggersInAProject()
    {
        home.Write("x", "shop/.git/HEAD");
        home.Write("---\r\ndescription: Tests\r\ntrigger: modelDecision # often\r\n---\r\nRun them.\r\n", "shop/.agents/rules/tests.md");
        home.Write("---\ntrigger: \"always-on\"\n---\nBe brief.\n", "shop/app/.agents/rules/style.md");
        home.Write("---\nglobs: \"*.ts\"\nalwaysApply: false\n---\nNo any.\n", "shop/app/.agents/rules/types.md");
        home.UseProjects([], ["shop/app"]);
        var findings = Findings();
        Assert.Equal(["Correct it to model_decision", "Let it always apply", "Add the missing line"], findings.Select(finding => finding.Options[0].Title));
        Assert.All(findings, finding => Assert.True(finding.IsClearCut));
        Assert.Equal([3, 2, 2], findings.Select(finding => finding.Evidence[0].Line));
        FixAndUndo(findings[0], () => Assert.Equal("---\r\ndescription: Tests\r\ntrigger: model_decision\r\n---\r\nRun them.\r\n", home.Text("shop/.agents/rules/tests.md")));
        FixAndUndo(findings[1], () => Assert.Equal("---\ntrigger: always_on\n---\nBe brief.\n", home.Text("shop/app/.agents/rules/style.md")));
        FixAndUndo(findings[2], () => Assert.StartsWith("---\ntrigger: glob\nglobs:", home.Text("shop/app/.agents/rules/types.md")));
    }

    [Fact]
    public void AsksWhenATriggerLacksTheRest()
    {
        home.Write("---\ntrigger: glob\n---\nNo any.\n", ".gemini/config/rules/types.md");
        var finding = Only();
        Assert.False(finding.IsClearCut);
        Assert.Contains("also needs globs", finding.Why);
        FixAndUndo(finding, () => Assert.Equal("---\ntrigger: always_on\n---\nNo any.\n", home.Text(".gemini/config/rules/types.md")));
    }

    [Fact]
    public void PutsManySkippedRulesTogether()
    {
        foreach (var name in new[] { "a", "b", "c", "d" }) home.Write($"Rule {name}.\n", $".gemini/config/rules/{name}.md");
        var finding = Only();
        Assert.Equal(("skipped-rules", 4, 4), (finding.Id, finding.Evidence.Count, finding.Options[0].Changes.Count));
        FixAndUndo(finding, () => Assert.StartsWith("---\ntrigger: always_on\n---\n", home.Text(".gemini/config/rules/d.md")));
    }

    [Fact]
    public void LeavesRulesAloneThatGeminiReads()
    {
        foreach (var (name, block) in new[]
        {
            ("a", "trigger: always_on"), ("b", "trigger: 'manual' # for releases"), ("c", "trigger: model_decision\ndescription: >\n  Tests"),
            ("d", "trigger: glob\nglob: \"*.ts\""), ("e", "trigger : always_on"), ("f", "trigger: glob\nglobs:\n  - \"*.ts\"")
        })
        {
            home.Write($"---\n{block}\n---\nText.\n", $".gemini/config/rules/{name}.md");
            home.Write($"---\n{block}\n---\nText.\n".Replace("\n", "\r\n"), $".gemini/config/rules/{name}-windows.md");
        }
        // Files with these names need no trigger, others lie too deep, are no rules, or were left out on purpose.
        foreach (var name in new[] { "AGENTS.md", "GEMINI.md", "README.md", "deeper/g.md", "h.txt", "draft.md" }) home.Write("Text.\n", ".gemini/config/rules/" + name);
        home.Write(" \n", ".gemini/config/rules/empty.md");
        home.Write("\n---\ntrigger: always_on\n---\nText.\n", ".gemini/config/rules/late.md");
        home.Write("{\"exclude\": [\"draft.md\"]}", ".gemini/config/rules.json");
        // Not in the repository of the project.
        home.Write("Text.\n", "work/.agents/rules/i.md");
        home.Write("x", "work/shop/.git/HEAD");
        home.UseProjects([], ["work/shop"]);
        Assert.Empty(Titles());
    }

    [Fact]
    public void LeavesRulesAloneWithoutAntigravity()
    {
        home.Write("Text.\n", ".gemini/config/rules/a.md");
        File.Move(home[".local/bin/agy.exe"], home[".local/bin/gemini.exe"]);
        Assert.True(Scan().Installs.ContainsKey(AITool.Gemini));
        Assert.Empty(Titles());
    }

    // MARK: Skills with the same name

    [Fact]
    public void KeepsOneOfTwoSameSkills()
    {
        foreach (var folder in new[] { ".codex/skills", ".agents/skills" })
        {
            Skill("report", folder);
            home.Write("print(1)", folder + "/report/run.py");
        }
        var finding = Only();
        Assert.Equal((FindingGroup.Tidy, true), (finding.Group, finding.IsClearCut));
        Assert.Equal([@"Keep the one in ~\.agents\skills"], finding.Options.Select(option => option.Title));
        Assert.Equal([AITool.Codex], finding.Tools);
        FixAndUndo(finding, () =>
        {
            Assert.Empty(home.Children(".codex/skills"));
            Assert.Equal(["SKILL.md", "run.py"], home.Children(".agents/skills/report"));
        });
    }

    [Fact]
    public void KeepsTheSharedCopyWhenItServesAnotherAgent()
    {
        // Gemini prefers its own folder, but Codex would lose the shared one.
        foreach (var folder in new[] { ".gemini/config/skills", ".agents/skills" }) Skill("report", folder);
        var finding = Only();
        Assert.Equal([AITool.Gemini], finding.Tools);
        Assert.Equal([@"Keep the one in ~\.agents\skills"], finding.Options.Select(option => option.Title));
        FixAndUndo(finding, () => Assert.Equal(ToolSet.Of([AITool.Codex, AITool.Gemini]), Assert.Single(Scan().Skills).Agents));
    }

    [Fact]
    public void AsksWhichOfTwoDifferentSkillsToKeep()
    {
        Skill("report", ".claude/skills", "Weekly numbers");
        Skill("report", "shop/.claude/skills", "Bug reports");
        home.UseProjects(["shop"], []);
        var finding = Only();
        Assert.Equal((FindingGroup.Conflict, false, true), (finding.Group, finding.IsClearCut, finding.NeedsDecision));
        Assert.Equal(["Weekly numbers", "Bug reports"], finding.Evidence.Select(quote => quote.Quote));
        Assert.Equal([@"Keep the one in ~\.claude\skills", @"Keep the one in ~\shop\.claude\skills"], finding.Options.Select(option => option.Title));
        Assert.Equal(@"Claude Code uses the one in ~\.claude\skills and hides the other. The one in ~\.claude\skills also works in your other projects.", finding.Why);
        FixAndUndo(finding, () => Assert.Equal((0, 1), (home.Children("shop/.claude/skills").Count, home.Children(".claude/skills").Count)), 0);
        FixAndUndo(finding, () => Assert.Equal((1, 0), (home.Children("shop/.claude/skills").Count, home.Children(".claude/skills").Count)), 1);
    }

    [Fact]
    public void SaysWhatEachAgentDoes()
    {
        Skill("report", ".agents/skills", "Weekly numbers");
        Skill("report", "shop/.agents/skills", "Bug reports");
        // Every link to a skill goes with it.
        home.Link(".claude/skills/report", ".agents/skills/report");
        home.Link("shop/.claude/skills/report", "shop/.agents/skills/report");
        home.UseProjects(["shop"], []);
        var finding = Only();
        Assert.Equal(AITool.AllCases, finding.Tools);
        Assert.StartsWith(@"Claude Code uses the one in ~\.claude\skills and hides the other. Codex lists both and may pick either. Gemini uses the one in ~\shop\.agents\skills", finding.Why);
        FixAndUndo(finding, () => Assert.Empty(home.Children("shop/.claude/skills").Concat(home.Children("shop/.agents/skills"))), 0);
        FixAndUndo(finding, () => Assert.Empty(home.Children(".claude/skills").Concat(home.Children(".agents/skills"))), 1);
    }

    [Fact]
    public void OffersOnlyWhatNoAgentLosesBy()
    {
        Skill("report", ".codex/skills", "Weekly numbers");
        Skill("report", ".agents/skills", "Bug reports");
        // Without the shared one, Gemini would have none.
        var finding = Only();
        Assert.Equal(FindingGroup.Conflict, finding.Group);
        Assert.Equal([@"Keep the one in ~\.agents\skills"], finding.Options.Select(option => option.Title));
        FixAndUndo(finding, () => Assert.Empty(home.Children(".codex/skills")));
    }

    [Fact]
    public void LeavesSkillsAloneThatDoNotClash()
    {
        // Two unrelated projects.
        Skill("report", "shop/.claude/skills", "One");
        Skill("report", "blog/.claude/skills", "Two");
        // The same skill for everyone, and once more for the team.
        Skill("test", ".claude/skills");
        Skill("test", "shop/.claude/skills");
        // One folder, two ways in.
        Skill("draw", ".agents/skills");
        home.Link(".codex/skills/draw", ".agents/skills/draw");
        // Read by different agents.
        Skill("mail", ".claude/skills", "One");
        Skill("mail", ".codex/skills", "Two");
        // Codex goes by the name in the skill, not by its folder.
        home.Write("---\nname: plan-a\n---\n", ".codex/skills/plan/SKILL.md");
        home.Write("---\nname: plan-b\n---\n", ".agents/skills/plan/SKILL.md");
        // Turned off in the settings.
        Skill("quiet", ".claude/skills", "One");
        Skill("quiet", "shop/.claude/skills", "Two");
        home.Write("{\"skillOverrides\": {\"quiet\": \"off\"}}", ".claude/settings.json");
        home.UseProjects(["shop", "blog"], []);
        Assert.Empty(Titles());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavesSkillsAloneThatCodexTurnedOff(bool isForward)
    {
        Skill("report", ".codex/skills", "One");
        Skill("report", ".agents/skills", "Two");
        var path = home[".codex/skills/report/SKILL.md"];
        home.Write($"[[skills.config]]\npath = '{(isForward ? path.Replace('\\', '/') : path.ToLowerInvariant())}'\nenabled = false\n", ".codex/config.toml");
        Assert.Empty(Titles());
    }

    // MARK: Missing keys

    [Fact]
    public void AddsAVariableForClaude()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"notion\": {\n      \"type\": \"http\",\n      \"url\": \"https://example.com/mcp\",\n      \"headers\": {\n        \"Authorization\": \"Bearer ${NOTION_TOKEN}\"\n      }\n    }\n  }\n}\n", ".claude.json");
        home.Write("{\n  \"env\": {\n    \"MODE\": \"fast\"\n  },\n  \"model\": \"x\"\n}\n", ".claude/settings.json");
        home.Write("# $env:NOTION_TOKEN = 'old'\n<#\n$env:NOTION_TOKEN = 'x'\n#>\n$env:OTHER = 1\n", "Documents/PowerShell/profile.ps1");
        home.Write("# export NOTION_TOKEN=old\nexport OTHER=1 # NOTION_TOKEN=x\n", ".bashrc");
        var finding = Only();
        Assert.Equal(("missing-key:claude:NOTION_TOKEN", FindingGroup.Broken, false), (finding.Id, finding.Group, finding.IsClearCut));
        Assert.Equal([new Evidence(@"~\.claude.json", "\"Authorization\": \"Bearer ${NOTION_TOKEN}\"", AITool.Claude, 7)], finding.Evidence);
        Assert.Equal(["Add the key", "Remove notion"], finding.Options.Select(option => option.Title));
        Assert.Equal(new FixInput("NOTION_TOKEN"), finding.Options[0].Input);
        Assert.Contains("    \"NOTION_TOKEN\": \"your key\"", Shown(finding, 0));
        FixAndUndo(finding, () => Assert.Equal("{\n  \"env\": {\n    \"MODE\": \"fast\",\n    \"NOTION_TOKEN\": \"k\\\"1\"\n  },\n  \"model\": \"x\"\n}\n", home.Text(".claude/settings.json")), 0, "k\"1");
        FixAndUndo(finding, () => Assert.Empty(Scan().Servers), 1);
    }

    [Fact]
    public void MakesTheSettingsFileWhenThereIsNone()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"command\": \"notes-server\",\n      \"args\": [\"--key\", \"${NOTES_KEY}\"]\n    },\n    \"b\": {\n      \"command\": \"notes-server\",\n      \"env\": {\n        \"KEY\": \"${NOTES_KEY}\"\n      }\n    }\n  }\n}\n", ".claude.json");
        // One variable, one finding.
        var finding = Only();
        Assert.Equal("2 servers are missing a key", finding.Title);
        Assert.Equal(["${NOTES_KEY}", "\"KEY\": \"${NOTES_KEY}\""], finding.Evidence.Select(quote => quote.Quote));
        Assert.Equal(["{", "  \"env\": {", "    \"NOTES_KEY\": \"your key\"", "  }", "}"], Shown(finding, 0));
        FixAndUndo(finding, () => Assert.Equal("{\n  \"env\": {\n    \"NOTES_KEY\": \"k1\"\n  }\n}\n", home.Text(".claude/settings.json")), 0, "k1");
        FixAndUndo(finding, () => Assert.Empty(Scan().Servers), 1);
    }

    [Fact]
    public void AddsAVariableForCodex()
    {
        home.Write("[mcp_servers.notion]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"NOTION_TOKEN\"\n\n[mcp_servers.notes]\ncommand = \"notes-server\"\nenv_vars = [\"NOTES_KEY\", \"LOG_LEVEL\"]\n", ".codex/config.toml");
        home.Write("A=1", ".codex/.env");
        var findings = Findings();
        Assert.Equal(["missing-key:codex:NOTES_KEY", "missing-key:codex:NOTION_TOKEN"], findings.Select(finding => finding.Id));
        Assert.Equal([new Evidence(@"~\.codex\config.toml", "bearer_token_env_var = \"NOTION_TOKEN\"", AITool.Codex, 3)], findings[1].Evidence);
        Assert.Equal("NOTION_TOKEN='your key'", Shown(findings[1], 0)[^1]);
        FixAndUndo(findings[1], () => Assert.Equal("A=1\nNOTION_TOKEN='it'\\''s'", home.Text(".codex/.env")), 0, "it's");
        FixAndUndo(findings[1], () => Assert.Equal([false, true], Scan().Servers.Select(server => server.IsOn)), 1);
        File.Delete(home[".codex/.env"]);
        FixAndUndo(Findings()[0], () => Assert.Equal("NOTES_KEY='k1'\n", home.Text(".codex/.env")), 0, "k1");
    }

    [Fact]
    public void FillsInExamplesFromTheDocs()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"maps\": {\n      \"command\": \"notes-server\",\n      \"env\": {\n        \"MAPS_API_KEY\": \"YOUR_API_KEY\",\n        \"MODE\": \"xxx\"\n      }\n    }\n  }\n}\n", ".gemini/config/mcp_config.json");
        home.Write("[mcp_servers.mail]\nurl = \"https://example.com/mcp\"\nhttp_headers = { \"X-Team\" = \"a\", \"Authorization\" = \"Bearer <token>\" }\n\n[mcp_servers.notes]\ncommand = \"notes-server\"\n[mcp_servers.notes.env]\nNOTES_TOKEN = '' # soon\n", ".codex/config.toml");
        var findings = Findings();
        Assert.Equal(["mail is missing its key", "notes is missing its key", "maps is missing its key"], findings.Select(finding => finding.Title));
        Assert.Equal([3, 8, 6], findings.Select(finding => finding.Evidence[0].Line));
        Assert.Contains("        \"MAPS_API_KEY\": \"YOUR_API_KEY\",", Shown(findings[2], 0));
        Assert.Contains("        \"MAPS_API_KEY\": \"your key\",", Shown(findings[2], 0));
        FixAndUndo(findings[0], () => Assert.Contains("\"X-Team\" = \"a\", \"Authorization\" = \"Bearer k1\" }", home.Text(".codex/config.toml")), 0, "k1");
        FixAndUndo(findings[1], () => Assert.Contains("NOTES_TOKEN = \"k1\" # soon", home.Text(".codex/config.toml")), 0, "k1");
        FixAndUndo(findings[2], () => Assert.Contains("\"MAPS_API_KEY\": \"k1\",\n        \"MODE\": \"xxx\"", home.Text(".gemini/config/mcp_config.json")), 0, "k1");
        FixAndUndo(findings[2], () => Assert.False(Scan().Servers[^1].IsOn), 1);
    }

    [Fact]
    public void KeepsKeysOutOfSharedFiles()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"maps\": {\n      \"type\": \"http\",\n      \"url\": \"https://example.com/mcp\",\n      \"headers\": {\n        \"Authorization\": \"Bearer YOUR_TOKEN\"\n      }\n    }\n  }\n}\n", "shop/.mcp.json");
        home.Write("x", "shop/.git/HEAD");
        home.Write("{\"enabledMcpjsonServers\": [\"maps\"]}", "shop/.claude/settings.local.json");
        home.UseProjects(["shop"], []);
        FixAndUndo(Only(), () =>
        {
            Assert.Contains("\"Authorization\": \"Bearer ${MAPS_TOKEN}\"", home.Text("shop/.mcp.json"));
            Assert.Equal("{\n  \"env\": {\n    \"MAPS_TOKEN\": \"k1\"\n  }\n}\n", home.Text(".claude/settings.json"));
        }, 0, "k1");
    }

    [Fact]
    public void FillsInAKeyForOneProject()
    {
        // The key of the project stands there with forward slashes, and stays as it is.
        home.Write($"{{\n  \"projects\": {{\n    \"{home.Key("shop")}\": {{\n      \"mcpServers\": {{\n        \"maps\": {{\n          \"command\": \"notes-server\",\n          \"env\": {{\n            \"MAPS_API_KEY\": \"<key>\"\n          }}\n        }}\n      }}\n    }}\n  }}\n}}\n", ".claude.json");
        home.Write("x", "shop/a.txt");
        var before = home.Text(".claude.json")!;
        FixAndUndo(Only(), () => Assert.Equal(before.Replace("<key>", "k1"), home.Text(".claude.json")), 0, "k1");
    }

    [Fact]
    public void OnlyTurnsOffWhatNeedsAReservedName()
    {
        home.Write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"type\": \"http\",\n      \"url\": \"https://example.com/${ANTHROPIC_TEST_KEY}\"\n    }\n  }\n}\n", ".claude.json");
        Assert.Equal(["Remove a"], Only().Options.Select(option => option.Title));
    }

    [Fact]
    public void LeavesKeysAloneThatAreSet()
    {
        home.Write("""
            {
              "mcpServers": {
                "a": {
                  "command": "notes-server",
                  "args": ["${SET_IN_SETTINGS}", "${SET_IN_SHELL}", "${SET_FURTHER_ON}", "${SET_IN_POWERSHELL}", "${SET_IN_WINDOWS}", "${WITH_DEFAULT:-x}", "${USERPROFILE}/a", "${APPDATA}/a", "${OWN_KEY}", "${lowercase}"],
                  "env": {
                    "OWN_KEY": "k1",
                    "THEME": "",
                    "API_KEY": "sk-1",
                    "DB_PASSWORD": "password"
                  }
                },
                "b": {
                  "command": "sh",
                  "args": ["-c", "X=1; echo ${X_LATER}"]
                },
                "c": {
                  "command": "no-such-program",
                  "args": ["${NEVER_SET}"]
                }
              }
            }
            """, ".claude.json");
        home.Write("{\"env\": {\"SET_IN_SETTINGS\": \"\"}}", ".claude/settings.json");
        home.Variables.Set("Set_In_Windows", "1");
        home.Write("Import-Module posh-git\r\n[Environment]::SetEnvironmentVariable('SET_IN_POWERSHELL', '1')\r\noh-my-posh init pwsh | Invoke-Expression\r\n", "Documents/PowerShell/Microsoft.PowerShell_profile.ps1");
        home.Write("export SET_IN_SHELL=1 B=2\neval \"$(/opt/homebrew/bin/brew shellenv)\"\nsource <(kubectl completion bash)\n[ -s \"$NVM_DIR/nvm.sh\" ] && \\. \"$NVM_DIR/nvm.sh\"\nif [ -f ~/.more ]; then . ~/.more; fi\nsource ~/.bashrc\n", ".bashrc");
        home.Write("typeset -x SET_FURTHER_ON\n", ".more");
        home.Write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"SET_FOR_CODEX\"\n\n[mcp_servers.b]\ncommand = \"notes-server\"\nenabled = false\nenv_vars = [\"NEVER_SET_KEY\"]\n", ".codex/config.toml");
        home.Write("SET_FOR_CODEX=1\n", ".codex/.env");
        // Antigravity doesn't fill in variables, so nothing is known about this one.
        home.Write("{\"mcpServers\": {\"a\": {\"command\": \"notes-server\", \"env\": {\"A_KEY\": \"${NEVER_SET}\"}}}}", ".gemini/config/mcp_config.json");
        Assert.Equal(["c can’t start in Claude Code"], Titles());
    }

    [Theory]
    [InlineData(".bashrc", "source \"$DOTFILES/keys.sh\"")]
    [InlineData(".bashrc", "eval \"$(direnv hook bash)\"")]
    [InlineData(".bashrc", "eval \"$(my-keys)\"")]
    [InlineData(".bashrc", "for f in ~/.bash/*; do source $f; done")]
    [InlineData(".bashrc", "export $(cat ~/.keys | xargs)")]
    [InlineData(".bashrc", "source <(my-keys)")]
    [InlineData(".bash_profile", "op signin")]
    [InlineData("Documents/PowerShell/profile.ps1", ". $HOME\\keys.ps1")]
    [InlineData("OneDrive/Documents/WindowsPowerShell/profile.ps1", "Invoke-Expression (my-keys)")]
    [InlineData("Documents/PowerShell/Microsoft.PowerShell_profile.ps1", "$key = Get-Secret notion")]
    public void StaysSilentWhenTheShellMaySetMore(string file, string line)
    {
        home.Write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"NEVER_SET\"\n", ".codex/config.toml");
        Only();
        home.Write(line + "\n", file);
        Assert.Empty(Titles());
        // It makes no difference to an example from the docs.
        home.Write("[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nhttp_headers = { X-Api-Key = \"changeme\" }\n", ".codex/config.toml");
        Only();
    }

    [Fact]
    public void LeavesServersAloneThatAreNotInUse()
    {
        home.Write("{\"mcpServers\": {\"a\": {\"command\": \"notes-server\", \"env\": {\"A_KEY\": \"${NEVER_SET}\", \"B_KEY\": \"\"}}}}", "shop/.mcp.json");
        home.Write("[mcp_servers.a]\ncommand = \"notes-server\"\nenv_vars = [\"NEVER_SET_KEY\"]\n", "blog/.codex/config.toml");
        // Not approved by the user, and not trusted by Codex.
        home.UseProjects(["shop", "blog"], []);
        Assert.Empty(Titles());
        home.Write("{\"enableAllProjectMcpServers\": true}", ".claude/settings.json");
        Assert.Equal(2, Findings().Count);
        home.Write("{\"disabledMcpjsonServers\": [\"a\"]}", "shop/.claude/settings.local.json");
        Assert.Empty(Titles());
        home.UseProjects(["shop"], ["blog"]);
        Assert.Equal(["missing-key:codex:NEVER_SET_KEY"], Findings().Select(finding => finding.Id));
    }

    [Fact]
    public void LeavesServersAloneThatOneProjectTurnedOff()
    {
        string Notes(string off) => "{\"projects\": {\"" + home.Key("shop") + "\": {\n\"mcpServers\": {\"a\": {\"command\": \"notes-server\", \"env\": {\"A_KEY\": \"${NEVER_SET}\"}}},\n\"disabledMcpServers\": [" + off + "]\n}}}";
        home.Write("x", "shop/CLAUDE.md");
        home.Write(Notes("\"b\""), ".claude.json");
        Only();
        home.Write(Notes("\"a\""), ".claude.json");
        Assert.Empty(Titles());
    }

    [Theory]
    [InlineData("YOUR_API_KEY")]
    [InlineData("your-key-here")]
    [InlineData("<token>")]
    [InlineData("xxx")]
    [InlineData("sk-xxxxxxxx")]
    [InlineData("ghp_...")]
    [InlineData("changeme")]
    [InlineData("[your token]")]
    [InlineData("PASTE_TOKEN_HERE")]
    [InlineData("")]
    [InlineData("Bearer YOUR_TOKEN")]
    public void KnowsExamples(string value)
    {
        Header(value);
        Only();
    }

    [Theory]
    [InlineData("password")]
    [InlineData("secret")]
    [InlineData("dummy")]
    [InlineData("ntn_4f9a8b7c6d5e")]
    [InlineData("Bearer abc123")]
    [InlineData("op://work/notion/key")]
    [InlineData("${A_KEY}")]
    [InlineData("xoxb-12")]
    [InlineData("hunter2")]
    [InlineData("none")]
    public void LeavesValuesAloneThatMayBeReal(string value)
    {
        Header(value);
        Assert.Empty(Titles());
    }

    private void Header(string value) => home.Write($"{{\"mcpServers\": {{\"a\": {{\"url\": \"https://example.com\", \"headers\": {{\"Authorization\": \"{value}\"}}}}}}}}", ".gemini/config/mcp_config.json");

    // MARK: Plugins

    [Fact]
    public void PrefersTheSkillOfAPlugin()
    {
        Plugin("office@company", AITool.Claude);
        Skill("report", "plugins/office/skills", "Weekly numbers");
        Skill("report", ".claude/skills", "Weekly numbers");
        var finding = Only();
        Assert.Equal((@"plugin-skill:~\.claude\skills\report", FindingGroup.Tidy, true), (finding.Id, finding.Group, finding.IsClearCut));
        FixAndUndo(finding, () => Assert.Empty(home.Children(".claude/skills")));
        // Changed by the user, so worth a look.
        home.Write("---\nname: report\ndescription: Weekly numbers\n---\nIn blue.\n", ".claude/skills/report/SKILL.md");
        Assert.False(Only().IsClearCut);
    }

    [Fact]
    public void ReadsSkillsListedInAMarketplace()
    {
        Plugin("office@company", AITool.Claude, false);
        home.Write("{\"plugins\": [{\"name\": \"office\", \"skills\": [\"./skills/report\"]}]}", ".claude/plugins/marketplaces/company/.claude-plugin/marketplace.json");
        foreach (var name in new[] { "report", "draw" })
        {
            Skill(name, "plugins/office/skills");
            Skill(name, ".claude/skills");
        }
        // The other one is in the folder, but belongs to another plugin.
        Assert.Equal(["The skill report is also in a plugin"], Titles());
    }

    [Fact]
    public void LeavesSkillsAloneThatNoPluginReplaces()
    {
        Plugin("office@company", AITool.Claude);
        Plugin("office@company", AITool.Codex);
        Skill("report", "plugins/office/skills", "Weekly numbers");
        Skill("draw", ".codex/plugins/cache/company/office/1.0.0/skills");
        // About something else.
        Skill("report", ".claude/skills", "Bug reports");
        // Belongs to a project.
        Skill("report", "shop/.claude/skills", "Weekly numbers");
        // Gemini has no such plugin and would lose it.
        Skill("draw", ".agents/skills");
        // The plugin leads to the user's own folder.
        Skill("mail", ".claude/skills");
        home.Link("plugins/office/skills/mail", ".claude/skills/mail");
        Assert.Empty(Titles());
        // Turned off.
        Skill("plan", "plugins/office/skills");
        Skill("plan", ".claude/skills");
        Only();
        home.Write("{\"enabledPlugins\": {\"office@company\": false}}", ".claude/settings.json");
        Assert.Empty(Titles());
    }

    [Fact]
    public void TurnsOffServersThatAPluginStarts()
    {
        Plugin("office@company", AITool.Codex);
        home.Write("{\"mcpServers\": {\"wiki\": {\"type\": \"http\", \"url\": \"https://example.com/mcp\"}}}", ".codex/plugins/cache/company/office/1.0.0/.mcp.json");
        home.Write(home.Text(".codex/config.toml") + "\n[mcp_servers.docs]\nurl = \"https://example.com/mcp\"\n", ".codex/config.toml");
        home.Write("{\"name\": \"pics\"}", ".gemini/config/plugins/pics/plugin.json");
        home.Write("{\"mcpServers\": {\"draw\": {\"command\": \"notes-server\", \"args\": [\"--fast\"]}}}", ".gemini/config/plugins/pics/mcp_config.json");
        home.Write("{\n  \"mcpServers\": {\n    \"draw\": {\n      \"command\": \"notes-server\",\n      \"args\": [\"--fast\"]\n    }\n  }\n}\n", ".gemini/config/mcp_config.json");
        var findings = Findings();
        Assert.Equal(["docs runs twice in Codex", "draw runs twice in Gemini"], findings.Select(finding => finding.Title));
        Assert.All(findings, finding => Assert.Equal((FindingGroup.Tidy, false), (finding.Group, finding.IsClearCut)));
        foreach (var finding in findings) FixAndUndo(finding, () => Assert.Equal(1, Scan().Servers.Count(server => !server.IsOn)));

        // The plugin's own one is off already.
        home.Write(home.Text(".codex/config.toml") + "\n[plugins.\"office@company\".mcp_servers.wiki]\nenabled = false\n", ".codex/config.toml");
        Assert.Equal(["draw runs twice in Gemini"], Titles());
    }

    [Fact]
    public void LeavesServersAloneThatRunOnce()
    {
        foreach (var agent in new[] { AITool.Claude, AITool.Codex }) Plugin("office@company", agent);
        // Claude Code connects once by itself.
        home.Write("{\"wiki\": {\"command\": \"notes-server\"}}", "plugins/office/.mcp.json");
        home.Write("{\"mcpServers\": {\"docs\": {\"command\": \"notes-server\"}}}", ".claude.json");
        // Another key, another address, and a name that Codex only starts once.
        home.Write("{\"mcpServers\": {\"a\": {\"url\": \"https://example.com/a\"}, \"b\": {\"url\": \"https://example.com/b\"}, \"c\": {\"url\": \"https://example.com/c\"}}}", ".codex/plugins/cache/company/office/1.0.0/mcp.json");
        home.Write(home.Text(".codex/config.toml") + """

            [mcp_servers.a2]
            url = "https://example.com/a"
            http_headers = { X-Team = "1" }
            [mcp_servers.b2]
            url = "https://example.com/b?x=1"
            [mcp_servers.c]
            url = "https://example.com/c"

            """, ".codex/config.toml");
        Assert.Equal(4, Scan().Servers.Count);
        Assert.Empty(Titles());
    }

    [Fact]
    public void TurnsOffTheSecondOfTwoSameServers()
    {
        home.Write("[mcp_servers.docs]\nurl = \"https://example.com/mcp\"\n\n[mcp_servers.wiki]\nurl = \"https://example.com/mcp\"\n\n[mcp_servers.more]\nurl = \"https://example.com/mcp\"\n", ".codex/config.toml");
        var finding = Only();
        Assert.Equal("3 servers are the same one", finding.Title);
        Assert.Equal(["Turn the 2 servers off"], finding.Options.Select(option => option.Title));
        FixAndUndo(finding, () => Assert.Equal([true, false, false], Scan().Servers.Select(server => server.IsOn)));
        home.Write("{\n  \"mcpServers\": {\n    \"a\": {\n      \"command\": \"notes-server\"\n    },\n    \"b\": {\n      \"command\": \"notes-server\"\n    }\n  }\n}\n", ".claude.json");
        home.Write("", ".codex/config.toml");
        FixAndUndo(Only(), () => Assert.Equal(["a"], Scan().Servers.Select(server => server.Name)));
    }

    [Fact]
    public void LeavesServersAloneThatDiffer()
    {
        const string Server = "{\"command\": \"notes-server\"}";
        // One is for one project only, and the same name wins there.
        home.Write("""
            {"mcpServers": {"a": SERVER, "b": {"command": "notes-server", "env": {"TEAM": "1"}}, "c": {"command": "notes-server", "env": {"TEAM": "2"}}},
             "projects": {"SHOP": {"mcpServers": {"d": SERVER}}}}
            """.Replace("SERVER", Server).Replace("SHOP", home.Key("shop")), ".claude.json");
        home.Write("x", "shop/a.txt");
        home.Write("[mcp_servers.a]\ncommand = \"notes-server\"\n[mcp_servers.b]\ncommand = \"notes-server\"\nenabled = false\n", ".codex/config.toml");
        Assert.Equal(6, Scan().Servers.Count);
        Assert.Empty(Titles());
    }

    // MARK: Unused skills

    [Fact]
    public void SuggestsSkillsNobodyUses()
    {
        ManySkills(new() { ["s1"] = 1, ["s2"] = 5, ["s3"] = 20, ["s4"] = 80, ["s5"] = 200, ["gone"] = 400 });
        Age(["s6"], 100);
        var finding = Assert.Single(Unused());
        Assert.Equal((true, true, "unused-skills"), (finding.IsHint, finding.AllowsSeveral, finding.Id));
        Assert.Equal(["s5", "s6"], finding.Options.Select(option => option.Id));
        Assert.Equal(["Last used June 6, 2026", "No use noted"], finding.Evidence.Select(quote => quote.Quote));

        var before = home.Contents();
        var change = home.Changer.Apply(FixOption.Joining(finding.Options)!.Actions, "x", finding.Id);
        Assert.Equal(10, home.Children(".claude/skills").Count);
        Assert.Empty(Unused());
        home.Changer.Undo(change);
        Assert.Equal(before, home.Contents());
    }

    [Fact]
    public void LeavesSkillsAloneThatMayBeUsed()
    {
        ManySkills(new() { ["s1"] = 1, ["s2"] = 200, ["s3"] = 200, ["s4"] = 200, ["s5"] = 200, ["s6"] = 200, ["s8"] = 200 });
        // A project has one with the same name.
        Skill("s2", "shop/.claude/skills");
        // Codex reads the same folder.
        home.Link(".codex/skills/s3", ".claude/skills/s3");
        // These take no room.
        home.Write("---\nname: s4\ndisable-model-invocation: true\n---\n", ".claude/skills/s4/SKILL.md");
        home.Write("{\"skillOverrides\": {\"s5\": \"name-only\"}}", ".claude/settings.json");
        // Noted under the name in the skill.
        home.Write("---\nname: s1\n---\n", ".claude/skills/s6/SKILL.md");
        // Only linked lately, and nobody has used it yet.
        Skill("s13", "tools");
        home.Link(".claude/skills/s13", "tools/s13");
        Assert.Equal(["s8"], Assert.Single(Unused()).Options.Select(option => option.Id));
    }

    [Fact]
    public void StaysSilentWithTooFewNotes()
    {
        ManySkills(new() { ["s1"] = 1, ["s2"] = 200, ["s3"] = 3, ["s4"] = 4 });
        Assert.Empty(Unused());
        // Claude Code hasn't been used for a while.
        ManySkills(new() { ["s1"] = 20, ["s2"] = 200, ["s3"] = 30, ["s4"] = 40, ["s5"] = 50 });
        Assert.Empty(Unused());
        // Few skills, so there is room for all of them.
        ManySkills(new() { ["s1"] = 1, ["s2"] = 200, ["s3"] = 3, ["s4"] = 4, ["s5"] = 5 });
        Assert.Single(Unused());
        for (var number = 6; number <= 12; number++) Directory.Delete(home[$".claude/skills/s{number}"], true);
        Assert.Empty(Unused());
    }

    // MARK: Links that lead nowhere

    [Fact]
    public void SurvivesLinksToNothing()
    {
        Assert.SkipUnless(Links.CanLinkToFiles, "Needs Developer Mode.");
        foreach (var place in new[]
        {
            ".gemini/config/rules/a.md", ".gemini/config/rules.json", ".claude/skills/a", ".codex/skills/a", ".gemini/config/skills/a", ".agents/skills/a", ".bashrc", "Documents/PowerShell/profile.ps1", ".codex/.env",
            ".claude/settings.json", "shop/.agents/rules/a.md", "shop/.claude/skills/a", "shop/.mcp.json", ".gemini/config/plugins/a", ".gemini/config/plugins/b/skills"
        }) home.Link(place, "gone/" + place);
        home.Write("{}", ".gemini/config/plugins/b/plugin.json");
        home.Write($"[mcp_servers.a]\nurl = \"https://example.com/mcp\"\nbearer_token_env_var = \"NEVER_SET\"\n\n[projects.'{home["shop"]}']\ntrust_level = \"trusted\"\n", ".codex/config.toml");
        var findings = Findings();
        Assert.Equal(["missing-key:codex:NEVER_SET"], findings.Where(finding => !finding.Id.StartsWith("link:")).Select(finding => finding.Id));
        // There is no place to put the key.
        Assert.Equal(["Turn a off"], findings[0].Options.Select(option => option.Title));
    }

    [Fact]
    public void TakesAwayASkillInALinkedFolderOnce()
    {
        Skill("report", ".agents/skills");
        home.Link(".codex/skills", ".agents/skills");
        Skill("report", ".gemini/config/skills");
        FixAndUndo(Only(), () => Assert.Single(Scan().Skills));
        var own = Scan().Skills.First(skill => skill.Places.Count == 2);
        Assert.Single(SkillShelf.SettingAside(own, home.Folder));
    }

    // MARK: Helpers

    private static readonly DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(1_798_027_200);

    private IReadOnlyList<Finding> Unused() => [.. new SetupChecker(home.Folder, home.Scanner.Programs, Scan(), home.Variables, new NoMachine()).UnusedSkills(now)];

    private void Skill(string name, string folder, string about = "Some help") => home.Write($"---\nname: {name}\ndescription: {about}\n---\nText.\n", $"{folder}/{name}/SKILL.md");

    /// <summary>Turned on, and with its files where the agent notes them.</summary>
    private void Plugin(string id, AITool agent, bool hasManifest = true)
    {
        const string Manifest = "{\"name\": \"office\"}";
        if (agent == AITool.Claude)
        {
            home.Write($"{{\"enabledPlugins\": {{\"{id}\": true}}}}", ".claude/settings.json");
            home.Write($"{{\"plugins\": {{\"{id}\": [{{\"installPath\": {Json.Quote(home["plugins/office"])}}}]}}}}", ".claude/plugins/installed_plugins.json");
            if (hasManifest) home.Write(Manifest, "plugins/office/.claude-plugin/plugin.json");
        }
        else
        {
            home.Write($"[plugins.\"{id}\"]\nenabled = true\n", ".codex/config.toml");
            if (hasManifest) home.Write(Manifest, ".codex/plugins/cache/company/office/1.0.0/.codex-plugin/plugin.json");
        }
    }

    /// <summary>Twelve skills for Claude Code, and how many days ago some were used.</summary>
    private void ManySkills(Dictionary<string, double> used)
    {
        for (var number = 1; number <= 12; number++) Skill($"s{number}", ".claude/skills");
        var use = new JsonTable(used.Select(pair => KeyValuePair.Create(pair.Key, (object?)new JsonTable { ["usageCount"] = 1L, ["lastUsedAt"] = now.AddDays(-pair.Value).ToUnixTimeMilliseconds() })));
        home.Write(Json.Write(new JsonTable { ["skillUsage"] = use, ["projects"] = new JsonTable { [home.Key("shop")] = new JsonTable() } }), ".claude.json");
        home.Write("x", "shop/a.txt");
        Age(Enumerable.Range(1, 12).Select(number => $"s{number}"), 1);
    }

    private void Age(IEnumerable<string> skills, double days)
    {
        var date = now.AddDays(-days).UtcDateTime;
        foreach (var skill in skills)
        {
            var folder = home[".claude/skills/" + skill];
            File.SetCreationTimeUtc(Paths.Join(folder, "SKILL.md"), date);
            File.SetLastWriteTimeUtc(Paths.Join(folder, "SKILL.md"), date);
            Directory.SetCreationTimeUtc(folder, date);
            Directory.SetLastWriteTimeUtc(folder, date);
        }
    }
}
