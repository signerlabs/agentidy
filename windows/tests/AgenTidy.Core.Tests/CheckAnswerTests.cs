namespace AgenTidy.Core.Tests;

/// <summary>What an AI says only counts when it can be found in the files, and its fixes have to work on disk.</summary>
public sealed class CheckAnswerTests : IDisposable
{
    private readonly TemporaryHome home = new();

    public CheckAnswerTests()
    {
        home.Program("claude", "codex", "sh");
        foreach (var name in new[] { "draft", "write" }) home.Write($"---\nname: {name}\ndescription: Writes the newsletter\n---\nSteps.\n", $".claude/skills/{name}/SKILL.md");
        home.Write("{\n  \"mcpServers\": {\n    \"figma\": {\n      \"command\": \"sh\"\n    },\n    \"figma-web\": {\n      \"url\": \"https://mcp.figma.com/mcp\"\n    }\n  }\n}\n", ".claude.json");
    }

    public void Dispose() => home.Dispose();

    [Fact]
    public async Task SetsASkillAsideAndTurnsAServerOff()
    {
        var input = await Input().CleanedAsync();
        var before = home.Contents();
        Assert.Contains("figma-web: https://mcp.figma.com/mcp", input.Whole.Message("M"));
        var findings = Found("""
            {"kind":"overlap","title":"Skills","why":"","guidance":null,"evidence":[{"file":1,"line":3,"quote":"description: Writes the newsletter"},{"file":2,"line":3,"quote":"description: Writes the newsletter"}],
             "options":[{"title":"Keep draft","changes":[],"setAside":[2],"turnOff":[]},{"title":"Keep neither","changes":[],"setAside":[1,2],"turnOff":[]}]},
            {"kind":"overlap","title":"Servers","why":"","guidance":null,"evidence":[{"file":3,"line":0,"quote":"figma"},{"file":4,"line":0,"quote":"figma-web"}],
             "options":[{"title":"Keep the web one","changes":[],"setAside":[],"turnOff":[3]}]}
            """, input);
        Assert.Equal([AssetKind.Skill, AssetKind.Mcp], findings.Select(finding => finding.Kind));
        Assert.All(findings, finding =>
        {
            Assert.Equal(FindingGroup.Conflict, finding.Group);
            Assert.Equal([AITool.Claude], finding.Tools);
        });
        // Without both of them nobody would write the newsletter.
        Assert.Equal(["Keep draft"], findings[0].Options.Select(option => option.Title));

        var first = home.Changer.Apply(findings[0].Options[0].Actions, "", "");
        Assert.Equal(["draft"], home.Children(".claude/skills"));
        var second = home.Changer.Apply(findings[1].Options[0].Actions, "", "");
        Assert.Equal(["figma-web"], home.Json(".claude.json")!.Table("mcpServers")!.Keys);
        home.Changer.Undo(second);
        home.Changer.Undo(first);
        Assert.Equal(before, home.Contents());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task OnlyRewritesADescriptionTheAgentCanRead(string ending)
    {
        home.Write(home.Text(".claude/skills/draft/SKILL.md")!.Replace("\n", ending), ".claude/skills/draft/SKILL.md");
        var input = await Input().CleanedAsync();
        var options = new[] { "description: Writes the newsletter. Use on Mondays.", "description: Use when: Monday", "name: other" }.Select(text =>
            $"{{\"title\":\"{text}\",\"changes\":[{{\"file\":1,\"line\":3,\"find\":\"description: Writes the newsletter\",\"replace\":\"{text}\"}}],\"setAside\":[],\"turnOff\":[]}}");
        var finding = Assert.Single(Found($"{{\"kind\":\"unclear\",\"title\":\"When?\",\"why\":\"\",\"guidance\":null,\"evidence\":[{{\"file\":1,\"line\":3,\"quote\":\"description: Writes the newsletter\"}}],\"options\":[{string.Join(',', options)}]}}", input));
        Assert.Equal(["description: Writes the newsletter. Use on Mondays."], finding.Options.Select(option => option.Title));
        home.Changer.Apply(finding.Options[0].Actions, "", "");
        Assert.Equal("---\nname: draft\ndescription: Writes the newsletter. Use on Mondays.\n---\nSteps.\n".Replace("\n", ending), home.Text(".claude/skills/draft/SKILL.md"));
    }

    [Fact]
    public void MentionsNothingTwice()
    {
        var known = Finding(AssetKind.Skill, (@"~\.codex\skills\voice", null), (@"~\.agents\skills\voice", null));
        Assert.True(Finding(AssetKind.Skill, (@"~\.agents\skills\voice\SKILL.md", 2), (@"~\.codex\skills\voice\SKILL.md", 2)).Repeats(known));
        // Another problem with one of them is news.
        Assert.False(Finding(AssetKind.Skill, (@"~\.agents\skills\voice\SKILL.md", 3)).Repeats(known));
        Assert.False(Finding(AssetKind.Skill, (@"~\.agents\skills\voice\SKILL.md", 3), (@"~\.agents\skills\tone\SKILL.md", 3)).Repeats(known));
        Assert.True(Finding(AssetKind.Rules, (@"~\a.md", 4)).Repeats(Finding(AssetKind.Rules, (@"~\a.md", 4), (@"~\b.md", 1))));
        Assert.False(Finding(AssetKind.Rules, (@"~\a.md", 5)).Repeats(Finding(AssetKind.Rules, (@"~\a.md", 4))));
    }

    [Fact]
    public void RemembersWhatIsNew()
    {
        var known = new KnownFindings(home.Launch());
        Finding a = Finding(AssetKind.Rules, ("a", 1)), b = Finding(AssetKind.Rules, ("b", 1));
        Assert.Empty(known.New([a]));
        known.Save([a]);
        Assert.Equal([b.Id], known.New([a, b]));
        known.Add([b]);
        // Said once in a notification, and still new for someone who opens the app.
        Assert.Empty(known.New([a, b]));
        Assert.Equal([b.Id], known.New([a, b], isOpen: true));
        known.Save([a, b]);
        Assert.Empty(known.New([a, b], isOpen: true));
    }

    // MARK: Pieces

    private CheckInput Input()
    {
        var scan = home.Scan();
        return new(scan.RuleFiles, scan.Skills.OrderBy(skill => skill.Name, StringComparer.Ordinal), scan.Servers.OrderBy(server => server.Name, StringComparer.Ordinal));
    }

    private List<Finding> Found(string problems, CheckInput input) =>
        [.. new AnswerChecker(input.Whole, []).Check(RawAnswer.Read(Json.Table($"{{\"findings\":[{problems}]}}")!)).Select(problem => CheckAnswer.Finding(problem, input, home.Folder)).OfType<Finding>()];

    private static Finding Finding(AssetKind kind, params (string Path, int? Line)[] places) =>
        new(string.Concat(places.Select(place => place.Path)), FindingGroup.Conflict, kind, [], "", [.. places.Select(place => new Evidence(place.Path, "x", null, place.Line))], "", []);
}
