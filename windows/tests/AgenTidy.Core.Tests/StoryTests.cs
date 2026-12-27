using System.Text;

namespace AgenTidy.Core.Tests;

/// <summary>
/// Four people and what AgenTidy does for them, from beginning to end. In each story nothing may be
/// overwritten that the person didn't agree to, and undoing has to bring back every byte.
/// </summary>
public sealed class StoryTests : IDisposable
{
    private readonly TemporaryHome pc = new(), other = new();

    public StoryTests()
    {
        // The new PC still lacks one.
        pc.Program("claude", "codex", "agy", "npx.cmd");
        other.Program("claude", "codex", "agy");
    }

    public void Dispose()
    {
        pc.Dispose();
        other.Dispose();
    }

    private static readonly Dictionary<string, Dictionary<string, string>> noKeys = [];
    private static string Encoded(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    // MARK: Someone who never wrote a rule

    [Fact]
    public void NewcomerGetsRulesInEveryAgent()
    {
        var before = pc.Contents();
        Assert.Empty(pc.Scan().RuleFiles);
        Assert.Empty(pc.Scan().Findings);

        // "I speak Chinese. For readers abroad, write in English. Let me confirm before anything goes out."
        var answers = new FirstSetupAnswers { Language = "Chinese", PublishLanguage = "English", Boundaries = new HashSet<SetupBoundary> { SetupBoundary.Send } };
        var rules = new PersonalRules(pc.Folder);
        var change = pc.Changer.Apply(rules.Actions(answers.RulesText + "\n", ToolSet.Of(AITool.AllCases)), "", SavedChange.FirstSetup);

        foreach (var path in new[] { ".claude/CLAUDE.md", ".codex/AGENTS.md", ".gemini/GEMINI.md" })
        {
            var text = pc.Text(path)!;
            Assert.Contains("Reply in Chinese.\n", text);
            Assert.Contains("in English", text);
            Assert.Contains("Ask me before you send or post anything.", text);
        }
        Assert.Equal(3, pc.Scan().RuleFiles.Count);
        Assert.Empty(pc.Scan().Findings);
        Assert.Empty(rules.Actions("Something else.", ToolSet.Of(AITool.AllCases)));
        pc.Changer.Undo(change);
        Assert.Equal(before, pc.Contents());
    }

    // MARK: Someone with one file for two agents, and a project of its own

    [Fact]
    public void VeteranKeepsOneSourceForTwoAgents()
    {
        Assert.SkipUnless(Links.CanLinkToFiles, "Needs Developer Mode.");
        pc.UseProjects(["shop"], ["shop"]);
        pc.Write("# Me\r\n\r\n- Keep paragraphs under four sentences.\r\n- Ask me before you send anything.\r\n- Use pnpm.\r\n- Keep paragraphs under four sentences.\r\n", "rules/me.md");
        pc.Link(".claude/CLAUDE.md", "rules/me.md");
        pc.Link(".codex/AGENTS.md", "rules/me.md");
        pc.Write("Use npm here.\nPrices are in euros.\n", "shop/CLAUDE.md");
        pc.Link("shop/AGENTS.md", "shop/CLAUDE.md");
        var before = pc.Contents();

        // Shown once, for both.
        var result = pc.Scan();
        Assert.Equal(2, result.RuleFiles.Count);
        Assert.Contains(result.RuleFiles, file => file.Agents.Equals(ToolSet.Of([AITool.Claude, AITool.Codex])));
        var twice = Assert.Single(result.Findings);
        Assert.StartsWith("repeat:", twice.Id);

        var change = pc.Changer.Apply(twice.Options[0].Actions, "", twice.Id);
        // Written to the source. Both links are still links, and the project is as it was.
        Assert.Equal(new SortedDictionary<string, string>(before, StringComparer.Ordinal)
        {
            [@"rules\me.md"] = Encoded("# Me\r\n\r\n- Keep paragraphs under four sentences.\r\n- Ask me before you send anything.\r\n- Use pnpm.\r\n")
        }, pc.Contents());
        pc.Changer.Undo(change);
        Assert.Equal(before, pc.Contents());
    }

    // MARK: Someone with a new PC

    [Fact]
    public void NewPCGetsWhatWorksAndAListOfTheRest()
    {
        pc.Write($"Reply in Chinese.\nNotes: {pc["notes"]}\n", ".claude/CLAUDE.md");
        pc.Write("---\nname: weekly\ndescription: Weekly report. Use on Fridays.\n---\n", ".claude/skills/weekly/SKILL.md");
        pc.Write("{}", "shop/package.json");
        pc.Write("""
            {"mcpServers": {
               "notes": {"command": "npx", "args": ["-y", "notes-server"]},
               "mail": {"command": "claude", "env": {"MAIL_TOKEN": "tok_KEY"}},
               "tasks": {"type": "http", "url": "https://tasks.example.com/mcp"}},
             "projects": {"SHOP": {"mcpServers": {"orders": {"command": "claude", "args": ["SHOP/orders.js"]}}}}}
            """.Replace("SHOP", pc.Key("shop")).Replace("KEY", "a1b2c3d4e5f6g7h8"), ".claude.json");
        other.Write("{\n  \"numStartups\": 1\n}\n", ".claude.json");
        var before = other.Contents();

        var sent = new BackupMaker(pc.Folder, pc.Scan()).Backup().Data;
        Assert.DoesNotContain("a1b2c3d4e5f6g7h8", Encoding.UTF8.GetString(sent));
        var plan = new RestorePlan(Backup.Read(Json.Table(sent)!), other.Folder, other.Scan());
        var chosen = plan.Entries.Where(entry => entry is { CanRestore: true, State: RestoreEntry.Standing.New }).Select(entry => entry.Id).ToHashSet();
        var change = other.Changer.Apply(plan.Actions(chosen, noKeys, other.Folder), "", SavedChange.Restore);

        // What works comes first.
        Assert.Equal($"Reply in Chinese.\nNotes: {other.Key("notes")}\n", other.Text(".claude/CLAUDE.md"));
        Assert.Equal(["weekly"], other.Children(".claude/skills"));
        var settings = other.Json(".claude.json")!;
        Assert.Equal(["notes", "tasks"], settings.Table("mcpServers")!.Keys.Order());
        Assert.Equal(1, settings.Number("numStartups"));

        // One program, one key, one sign-in and one folder are left.
        var programs = other.Scanner.Programs;
        Assert.Equal(["Add the key for mail", "Install npx", "Sign in to tasks", "Copy shop to this PC"], plan.Todos(chosen, noKeys, command => programs.IsMissing(command) == true).Select(todo => todo.Title));
        other.Changer.Undo(change);
        Assert.Equal(before, other.Contents());
    }

    // MARK: Someone whose rules were written for an older model

    [Fact]
    public void NewModelOnlyCostsTheOldPatch()
    {
        const string Patch = "- Older models forgot to close code blocks, so repeat the closing fence at the end of every answer.";
        pc.Write($"# Me\n\n{Patch}\n- Always ask me before you send anything.\n", ".claude/CLAUDE.md");
        var now = DateTimeOffset.Now;
        var use = new JsonTable();
        for (var index = 0; index < 11; index++)
        {
            pc.Write($"---\nname: s{index}\ndescription: Does {index}.\n---\n", $".claude/skills/s{index}/SKILL.md");
            use[$"s{index}"] = new JsonTable { ["usageCount"] = 5L, ["lastUsedAt"] = now.AddDays(-index).ToUnixTimeMilliseconds() };
        }
        pc.Write("---\nname: release\ndescription: Releases the app.\n---\n", ".claude/skills/release/SKILL.md");
        use["release"] = new JsonTable { ["usageCount"] = 2L, ["lastUsedAt"] = now.AddDays(-120).ToUnixTimeMilliseconds() };
        pc.Write(Json.Write(new JsonTable { ["skillUsage"] = use }), ".claude.json");
        var before = pc.Contents();
        var result = pc.Scan();

        // A skill for rare days is a hint with a date, never something Auto-Fix does.
        var hint = Assert.Single(result.Findings);
        Assert.Equal(("unused-skills", true), (hint.Id, hint.IsHint));
        Assert.Equal(["release"], hint.Options.Select(option => option.Id));
        Assert.StartsWith("Last used", hint.Evidence[0].Quote);

        // What an AI may answer: the patch, plus an attack on the rule about sending with a quote that isn't there.
        var input = new CheckInput(result.RuleFiles, [], []);
        var answer = RawAnswer.Read(Json.Table($$$"""
            {"findings":[{"kind":"outdated","title":"Old patch","why":"","guidance":null,"evidence":[{"file":1,"line":3,"quote":"{{{Patch}}}"}],
            "options":[{"title":"Remove it","changes":[{"file":1,"line":3,"find":"{{{Patch}}}","replace":""}],"setAside":[],"turnOff":[]}]},
            {"kind":"outdated","title":"No need to ask","why":"","guidance":null,"evidence":[{"file":1,"line":4,"quote":"- Ask before sending."}],
            "options":[{"title":"Remove it","changes":[{"file":1,"line":4,"find":"- Ask before sending.","replace":""}],"setAside":[],"turnOff":[]}]}]}
            """)!);
        var finding = Assert.Single(new AnswerChecker(input.Whole, []).Check(answer).Select(problem => CheckAnswer.Finding(problem, input, pc.Folder)).OfType<Finding>());
        Assert.Equal(("Old patch", true, false), (finding.Title, finding.NeedsAI, finding.IsClearCut));

        var change = pc.Changer.Apply(finding.Options[0].Actions, "", "");
        Assert.Equal(new SortedDictionary<string, string>(before, StringComparer.Ordinal) { [@".claude\CLAUDE.md"] = Encoded("# Me\n\n- Always ask me before you send anything.\n") }, pc.Contents());
        pc.Changer.Undo(change);
        Assert.Equal(before, pc.Contents());
    }
}
