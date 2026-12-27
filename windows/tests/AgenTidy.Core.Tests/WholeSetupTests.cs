using System.Text;

namespace AgenTidy.Core.Tests;

/// <summary>A PC with something wrong nearly everywhere: everything is fixed one after the other, then taken back.</summary>
public sealed class WholeSetupTests : IDisposable
{
    private readonly TemporaryHome home = new();

    public WholeSetupTests()
    {
        home.Program("claude", "codex", "agy", "node", "npx.cmd");
        home.Write("x", "shop/.git/HEAD");
        home.Write("""
            {
              "numStartups": 12,
              "oauthAccount": { "emailAddress": "ada@example.com" },
              "theme": "dark",
              "tipsHistory": {
                "shift-enter": 3
              },
              "mcpServers": {
                "moved": {
                  "command": "C:\\Old Programs\\nodejs\\node.exe",
                  "args": ["server.js"]
                },
                "gone": {
                  "command": "no-such-program"
                },
                "files": {
                  "command": "cmd",
                  "args": ["/c", "npx", "-y", "files"]
                },
                "maps": {
                  "command": "npx",
                  "args": ["-y", "maps"],
                  "env": {
                    "MAPS_API_KEY": "${MAPS_API_KEY}"
                  }
                }
              },
              "projects": {
                "SHOP": {}
              }
            }
            """.ReplaceLineEndings("\r\n").Replace("SHOP", home.Key("shop")), ".claude.json");
        home.Write($"""
            model = "gpt-6"
            project_doc_max_bytes = 40

            [mcp_servers.docs]
            url = "https://example.com/mcp"

            [mcp_servers.docs2]
            url = "https://example.com/mcp"

            [mcp_servers.old]
            command = 'C:\Old Programs\nodejs\node.exe'

            [projects.'{home["shop"].ToLowerInvariant()}']
            trust_level = "trusted"
            """.ReplaceLineEndings("\r\n"), ".codex/config.toml");
        home.Write([.. new UTF8Encoding(true).GetPreamble(), .. Encoding.UTF8.GetBytes("# Me\r\n- Run every test before you push anything.\r\n- Übersetze nichts ohne zu fragen, bitte.\r\n- Run every test before you push anything.\r\n\r\nSee @docs\\tone.md\r\nToken: sk-proj-AbCdEfGh1234567890abcd\r\n")], ".claude/CLAUDE.md");
        home.Write("Short.\r\n", ".claude/docs/tone.md");
        home.Write([.. new UnicodeEncoding(false, true).GetPreamble(), .. Encoding.Unicode.GetBytes("Be brief.\r\n")], ".gemini/config/rules/style.md");
        home.Write("# Shop\r\nAsk before you deploy, every single time.\r\n", "shop/AGENTS.md");
        home.Write("# Shop\nUse pnpm.\n", "shop/CLAUDE.md");
        home.Write("{\r\n  \"mcpServers\": {\r\n    \"notion\": {\r\n      \"command\": \"npx\",\r\n      \"env\": {\r\n        \"NOTION_TOKEN\": \"ntn_4f9a8b7c6d5e4f3a2b1c\"\r\n      }\r\n    }\r\n  }\r\n}\r\n", "shop/.mcp.json");
        foreach (var folder in new[] { ".codex/skills", ".agents/skills" }) home.Write("---\r\nname: report\r\ndescription: Weekly numbers\r\n---\r\n", folder + "/report/SKILL.md");
        home.Write("---\nname: draw\ndescription: Pictures\n---\n", "tools/draw/SKILL.md");
        home.Link(".claude/skills/draw", "tools/draw");
        home.Write("---\nname: draw\ndescription: Diagrams\n---\n", "shop/.claude/skills/draw/SKILL.md");
        home.Link(".claude/skills/gone", "tools/gone");
        home.Write("---\nname: old\n---\n", ".gemini/skills/old/SKILL.md");
    }

    public void Dispose() => home.Dispose();

    [Fact]
    public void FixesEverythingAndTakesItAllBack()
    {
        var before = home.Contents();
        string[] kinds = [.. home.Scan().Findings.Select(finding => finding.Id.Split(':')[0]).Order(StringComparer.Ordinal)];
        string[] expected = ["codex-limit", "import", "key", "key", "missing-key", "program", "program", "program", "repeat", "same-server", "same-skill", "same-skill", "skipped-rule", "unread", "unseen-skills", "link"];
        Assert.Equal(expected.Order(StringComparer.Ordinal), kinds);

        List<SavedChange> changes = [];
        while (home.Scan().Findings is [var finding, ..])
        {
            Assert.True(changes.Count < 40, finding.Id);
            changes.Add(home.Changer.Apply(finding.Options[0].Filled("k1").Actions, finding.Title, finding.Id));
            Assert.DoesNotContain(home.Scan().Findings, one => one.Id == finding.Id);
        }
        Assert.True(changes.Count >= kinds.Length);
        Assert.Equal("ada@example.com", home.Json(".claude.json")!.Table("oauthAccount")!.Text("emailAddress"));
        Assert.Equal("ntn_4f9a8b7c6d5e4f3a2b1c", home.Variables.Own("NOTION_TOKEN"));
        // The sign-in is in none of the copies.
        Assert.DoesNotContain(Directory.GetFiles(home.Changer.Folder, "*", SearchOption.AllDirectories), file => File.ReadAllText(file).Contains("ada@example.com"));

        foreach (var change in home.Changer.Load()) home.Changer.Undo(change);
        Assert.Equal(before, home.Contents());
        Assert.Empty(home.Variables.Names);
        Assert.Equal(kinds, home.Scan().Findings.Select(finding => finding.Id.Split(':')[0]).Order(StringComparer.Ordinal));
        Assert.All(home.Changer.Load(), change => Assert.True(change.IsUndone));
    }

    [Fact]
    public void TakesChangesBackInTheOrderTheyWereMade()
    {
        var before = home.Contents();
        // Only those that don't build on each other.
        foreach (var kind in new[] { "import", "repeat", "skipped-rule", "unread", "unseen-skills", "link" })
        {
            var finding = home.Scan().Findings.First(one => one.Id.StartsWith(kind + ":") || one.Id == kind);
            home.Changer.Apply(finding.Options[0].Actions, finding.Title, finding.Id);
        }
        foreach (var change in home.Changer.Load().Reverse()) home.Changer.Undo(change);
        Assert.Equal(before, home.Contents());
    }
}
