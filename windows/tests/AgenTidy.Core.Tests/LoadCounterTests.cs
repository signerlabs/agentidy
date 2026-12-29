namespace AgenTidy.Core.Tests;

/// <summary>
/// What each agent reads of a setup, and what a fix would do to that. All of it is worked out from files
/// in a home folder made for the test.
/// </summary>
public sealed class LoadCounterTests : SetupTest
{
    public LoadCounterTests() => home.Program("claude", "codex", "agy");

    // MARK: Claude Code

    [Fact]
    public void ClaudeReadsWhatItsFilesPullIn()
    {
        home.Write("Be brief.\n@one.md\n", ".claude/CLAUDE.md");
        foreach (var (name, next) in new[] { ("one", "two"), ("two", "three"), ("three", "four"), ("four", "five") }) home.Write($"Rule {name}.\n@{next}.md\n", $".claude/{name}.md");
        home.Write("Too deep.\n", ".claude/five.md");
        var pieces = Pieces();
        // Four files deep, and no further.
        Assert.Equal([@"~\.claude\CLAUDE.md", @"~\.claude\one.md", @"~\.claude\two.md", @"~\.claude\three.md", @"~\.claude\four.md"], pieces.Select(piece => piece.Name));
        Assert.All(pieces, piece => Assert.True(piece is { Tool: AITool.Claude, Scope: LoadScope.Always }));
        Assert.Equal(Tokens("Rule one.\n@two.md\n", AITool.Claude), pieces[1].Tokens);
    }

    [Fact]
    public void ClaudeReadsAFileOnce()
    {
        home.UseProjects(["shop", "blog"], []);
        home.Write("@shared.md\n", ".claude/CLAUDE.md");
        home.Write("Shared.\n", ".claude/shared.md");
        home.Write("Style.\n", "style.md");
        // Already read everywhere, so not again here. The other one is read in each of the two.
        home.Write("@~/.claude/shared.md\n@~/style.md\n", "shop/CLAUDE.md");
        home.Write("@~/style.md\n", "blog/CLAUDE.md");
        var pieces = Pieces();
        Assert.Equal<LoadScope>([new LoadScope.Always()], pieces.Where(piece => piece.Name == @"~\.claude\shared.md").Select(piece => piece.Scope));
        Assert.Equal(["In blog", "In shop"], pieces.Where(piece => piece.Name == @"~\style.md").Select(piece => piece.Scope.Title).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ClaudeLeavesOutCommentsAndWaitsWithRulesForSomeFiles()
    {
        home.UseProjects(["shop"], []);
        home.Write("Be brief.\n<!-- A note\nfor people. -->\n```\n<!-- kept -->\n```\n", "shop/CLAUDE.md");
        home.Write("---\ndescription: Always\n---\nUse euros.\n", "shop/.claude/rules/money.md");
        home.Write("---\npaths:\n  - \"src/**\"\n---\nUse tabs.\n", "shop/.claude/rules/code/tabs.md");
        var pieces = Pieces();
        Assert.Equal(["CLAUDE.md in shop", @".claude\rules\code\tabs.md in shop", @".claude\rules\money.md in shop"], pieces.Select(piece => piece.Name));
        Assert.Equal<LoadScope>([new LoadScope.Project("shop"), new LoadScope.WhenUsed(), new LoadScope.Project("shop")], pieces.Select(piece => piece.Scope));
        Assert.Equal(Tokens("Be brief.\n```\n<!-- kept -->\n```\n", AITool.Claude), pieces[0].Tokens);
        // The settings at the top of a rule stay behind.
        Assert.Equal(Tokens("Use euros.\n", AITool.Claude), pieces[2].Tokens);
    }

    // MARK: Codex

    [Fact]
    public void CodexStopsAtItsLimit()
    {
        home.UseProjects([], ["shop/site/admin"]);
        home.Write("project_doc_max_bytes = 100\n" + home.Text(".codex/config.toml"), ".codex/config.toml");
        home.Write("x", "shop/.git/HEAD");
        home.Write(new string('a', 200) + "\n", ".codex/AGENTS.md");
        home.Write(new string('b', 79) + "\n", "shop/AGENTS.md");
        home.Write(new string('c', 49) + "\n", "shop/site/AGENTS.md");
        home.Write("Never read.\n", "shop/site/admin/AGENTS.md");
        var (counter, all) = Count();
        List<LoadPiece> pieces = [.. all.Where(piece => piece.Tool == AITool.Codex)];
        // Its own file is read whole and doesn't count toward the limit. The third is cut, the fourth is left out.
        Assert.Equal([@"~\.codex\AGENTS.md", "AGENTS.md in shop", "AGENTS.md in site"], pieces.Select(piece => piece.Name));
        Assert.Equal([false, false, true], pieces.Select(piece => piece.IsCut));
        Assert.Equal<LoadScope>([new LoadScope.Always(), new LoadScope.Project("shop"), new LoadScope.Project("site")], pieces.Select(piece => piece.Scope));
        Assert.Equal(Tokens(new string('c', 20), AITool.Codex), pieces[2].Tokens);

        var finding = counter.Scan.Findings.First(one => one.Id == "codex-limit");
        var effect = counter.Effect(finding.Options[0].Actions, all);
        Assert.NotNull(effect);
        Assert.Equal("Codex starts reading AGENTS.md in admin. Codex reads all of AGENTS.md in site.", effect.Gain);
        Assert.Equal(["codex In site", "codex In admin"], effect.Changes.Select(change => change.Id));
        Assert.Equal([Tokens(new string('c', 49) + "\n", AITool.Codex) - pieces[2].Tokens, Tokens("Never read.\n", AITool.Codex)], effect.Changes.Select(change => change.Tokens));
    }

    // MARK: Antigravity

    [Fact]
    public void GeminiReadsRulesThatSayWhenTheyApply()
    {
        home.UseProjects(["shop"], []);
        home.Write("Be brief.\n", ".gemini/GEMINI.md");
        home.Write("---\ntrigger: always_on\n---\nUse euros.\n", "shop/.agents/rules/money.md");
        home.Write("---\ntrigger: model_decision\ndescription: How to write a product page\n---\nShort titles.\n", "shop/.agents/rules/pages.md");
        home.Write("---\ntrigger: glob\nglobs: \"*.css\"\n---\nNo floats.\n", "shop/.agents/rules/styles.md");
        home.Write("No word on when it applies.\n", "shop/.agents/rules/lost.md");
        home.Write("---\ntrigger: always_on\n---\nToo deep.\n", "shop/.agents/rules/more/deep.md");
        var rules = string.Concat(Enumerable.Repeat("A long rule.\n", 2_000));
        home.Write(rules, "shop/AGENTS.md");
        List<LoadPiece> pieces = [.. Pieces().Where(piece => piece.Tool == AITool.Gemini)];
        Assert.Equal(
            [@"~\.gemini\GEMINI.md", "AGENTS.md in shop", @".agents\rules\money.md in shop", @".agents\rules\pages.md in shop", @".agents\rules\pages.md in shop", @".agents\rules\styles.md in shop"],
            pieces.Select(piece => piece.Name));
        Assert.Equal(["Every request", "In shop", "In shop", "In shop", "Only when used", "Only when used"], pieces.Select(piece => piece.Scope.Title));
        // No more than 24,000 bytes of one file.
        Assert.True(pieces[1].IsCut);
        Assert.Equal(Tokens(rules[..24_000], AITool.Gemini), pieces[1].Tokens);
        Assert.Equal(Tokens(@"- ~\shop\.agents\rules\pages.md: How to write a product page", AITool.Gemini), pieces[3].Tokens);
    }

    // MARK: Skills

    [Fact]
    public void ListsSkillsTheWayEachAgentDoes()
    {
        home.UseProjects(["shop"], []);
        home.Write("""{"skillOverrides": {"quiet": "name-only", "gone": "off", "mine": "user-invocable-only"}}""", ".claude/settings.json");
        AddSkill("report", "Weekly report.", ".claude/skills", "when_to_use: On Fridays.\n");
        AddSkill("quiet", "Only its name is listed.", ".claude/skills");
        AddSkill("gone", "Turned off.", ".claude/skills");
        AddSkill("mine", "Only I start it.", ".claude/skills");
        AddSkill("deploy", "Never on its own.", ".claude/skills", "disable-model-invocation: true\n");
        // One of the user's own hides the project's.
        AddSkill("report", "The shop's own report.", "shop/.claude/skills");
        AddSkill("launch", "Launch the shop.", "shop/.claude/skills");
        AddSkill("notes", "Meeting notes.", ".agents/skills");

        var pieces = Pieces();
        List<LoadPiece> listed = [.. pieces.Where(piece => piece.Kind == LoadPieceKind.Listing)], read = [.. pieces.Where(piece => piece.Kind == LoadPieceKind.Skill)];
        Assert.Equal(["quiet", "report", "launch"], listed.Where(piece => piece.Tool == AITool.Claude).Select(piece => piece.Name));
        Assert.Equal(["Every request", "Every request", "In shop"], listed.Where(piece => piece.Tool == AITool.Claude).Select(piece => piece.Scope.Title));
        Assert.Equal(Tokens("- report: Weekly report. On Fridays.", AITool.Claude), listed.First(piece => piece.Name == "report").Tokens);
        Assert.Equal(Tokens("- quiet", AITool.Claude), listed.First(piece => piece.Name == "quiet").Tokens);
        // What isn't listed can still be started by the user, unless it is turned off.
        Assert.Equal(["deploy", "mine", "quiet", "report", "launch"], read.Where(piece => piece.Tool == AITool.Claude).Select(piece => piece.Name));
        Assert.All(read, piece => Assert.IsType<LoadScope.WhenUsed>(piece.Scope));
        Assert.Equal(Tokens("Do the report.\n", AITool.Claude), read.First(piece => piece.Name == "report").Tokens);

        // Codex lists where a skill is, and Antigravity what it is for too.
        var place = home[".agents/skills/notes"];
        Assert.Equal(Tokens($@"- notes: (file: {place}\SKILL.md)", AITool.Codex), listed.First(piece => piece.Tool == AITool.Codex).Tokens);
        Assert.Equal(Tokens($"- notes: Meeting notes. ({place})", AITool.Gemini), listed.First(piece => piece.Tool == AITool.Gemini).Tokens);
        Assert.Equal(Tokens("---\nname: notes\ndescription: Meeting notes.\n---\nDo the notes.\n", AITool.Codex), read.First(piece => piece.Tool == AITool.Codex).Tokens);
    }

    [Fact]
    public void CodexDescribesSkillsWhenToldTo()
    {
        AddSkill("notes", "Meeting notes.", ".codex/skills");
        home.Write("[features]\nomit_skill_descriptions = false\n", ".codex/config.toml");
        Assert.Equal(Tokens($@"- notes: Meeting notes. (file: {home[".codex/skills/notes"]}\SKILL.md)", AITool.Codex), Pieces().First(piece => piece.Kind == LoadPieceKind.Listing).Tokens);
    }

    // MARK: Projects

    [Fact]
    public void TellsProjectsWithOneNameApart()
    {
        home.UseProjects(["work/app", "play/app", "solo"], []);
        foreach (var folder in new[] { "work/app", "play/app", "solo", "work" }) home.Write($"A rule for {folder}.\n", $"{folder}/CLAUDE.md");
        Assert.Equal<LoadScope>([new LoadScope.Project(@"play\app"), new LoadScope.Project("solo"), new LoadScope.Project("work"), new LoadScope.Project(@"work\app")], Pieces().Select(piece => piece.Scope));
        Assert.Equal([@"claude In play\app", "claude In solo", "claude In work", @"claude In work\app"], Pieces().Loads().Select(load => load.Id));
    }

    // MARK: Fixes

    /// <summary>
    /// Every fix the checks come up with is counted before it is made, made, and counted again. Both
    /// have to say the same, and taking the fix back has to bring back what was read before. All along,
    /// counting with what was seen of the files before has to come out like looking at them afresh.
    /// </summary>
    [Fact]
    public void PlansEveryFixTheWayItTurnsOut()
    {
        home.UseProjects(["shop", "blog"], ["shop"]);
        home.Write("x", "shop/.git/HEAD");
        home.Write("# Me\n\n@missing.md\n\n- Keep paragraphs under four sentences.\n- Ask me before you send anything.\n- Keep paragraphs under four sentences.\n", ".claude/CLAUDE.md");
        home.Write("Use npm here.\nPrices are in euros.\n", "shop/CLAUDE.md");
        home.Write(string.Concat(Enumerable.Repeat("Some rule for the shop.\n", 1_500)), "shop/AGENTS.md");
        home.Write("Write for readers in a hurry.\n", "blog/AGENTS.md");
        home.Write("Check every link.\n", "blog/CLAUDE.md");
        home.Write("No word on when it applies.\n", "blog/.agents/rules/tone.md");
        home.Write("---\ntrigger: glob\n---\nOnly the trigger is wrong.\n", ".gemini/config/rules/styles.md");
        AddSkill("report", "Weekly report.", ".gemini/skills");
        AddSkill("notes", "Meeting notes.", ".claude/skills");
        AddSkill("notes", "Meeting notes.", ".agents/skills");
        AddSkill("launch", "Launch the shop.", ".claude/skills");
        AddSkill("launch", "Another way to launch the shop.", "shop/.claude/skills");
        home.Link(".claude/skills/lost", "nowhere");
        home.Write("[mcp_servers.notes]\ncommand = \"no-such-program\"\n" + home.Text(".codex/config.toml"), ".codex/config.toml");

        var changer = home.Changer;
        var folder = home.Folder;
        var (counter, before) = Count();
        List<(Finding Finding, FixOption Option)> options = [.. counter.Scan.Findings.SelectMany(finding => finding.Options.Select(option => (finding, option)))];
        string[] kinds = ["codex-limit", "unread", "skipped-rule", "import", "unseen-skills", "link", "same-skill", "repeat", "program"];
        Assert.Empty(kinds.Except(counter.Scan.Findings.Select(finding => finding.Id.Split(':')[0])));

        ScanResult Looked(HomeFolder at) => new PCScanner(at, home.Variables).RulesAndSkills(counter.Scan);
        IReadOnlyList<LoadPiece> PiecesIn(HomeFolder at) => new LoadCounter(at, Looked(at), home.Variables).Pieces();
        var remembering = folder.Seeing(new SeenFiles());
        Alike(before, PiecesIn(remembering), "seen");

        List<string> uncounted = [];
        foreach (var (finding, option) in options)
        {
            var name = $"{finding.Id} {option.Id}";
            var actions = option.Actions;
            var plan = counter.Effect(actions, before);
            if (folder.After(actions) is not { } planned)
            {
                Assert.Fail(name);
                return;
            }
            var files = Looked(planned);
            Same(plan, new LoadCounter(remembering, Looked(remembering), home.Variables).Effect(actions, before), name + ", seen");

            var change = changer.Apply(actions, finding.Title, finding.Id);
            var now = Looked(folder);
            var after = new LoadCounter(folder, now, home.Variables).Pieces();
            // The files as they were planned are the files as they are.
            Assert.True(Shape(now).SequenceEqual(Shape(files)), $"{name}\n{string.Join('\n', Shape(now).Except(Shape(files)).Select(line => "now " + line))}\n{string.Join('\n', Shape(files).Except(Shape(now)).Select(line => "planned " + line))}");
            Same(ContextEffect.Of(actions, before, after, [folder]), plan, name);
            if (plan is null) uncounted.Add(finding.Id.Split(':')[0]);
            remembering = remembering.Forgetting(actions.Select(action => action.Place).OfType<string>());
            Alike(after, PiecesIn(remembering), name + ", made and seen");

            changer.Undo(change);
            Alike(before, PiecesIn(folder), name + ", taken back");
            remembering = remembering.Forgetting(change.Steps.Select(step => step.Url).Where(url => url.Length > 0));
            Alike(before, PiecesIn(remembering), name + ", taken back and seen");
        }
        // Not for a server that can't start, a link to nothing, or the copy of a skill that Claude Code
        // passed over anyway: none of them is anything an agent reads.
        Assert.Equal(["link", "program", "same-skill"], uncounted.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Fixes made in one go are counted one after the other. What each of them does then can differ
    /// from what it would do alone, and has to be what it does once they are made in that order.
    /// </summary>
    [Fact]
    public void PlansFixesMadeTogetherInTheirOrder()
    {
        home.UseProjects(["shop"], ["shop"]);
        home.Write("x", "shop/.git/HEAD");
        home.Write("Use npm here.\n", "shop/CLAUDE.md");
        // One long rule, often enough to be more than Codex reads of a project.
        var rule = "- " + string.Concat(Enumerable.Repeat("Give every price in euros, with two decimals. ", 20)) + "\n";
        home.Write(string.Concat(Enumerable.Repeat(rule, 40)), "shop/AGENTS.md");
        var changer = home.Changer;
        var folder = home.Folder;
        var (counter, before) = Count();
        IReadOnlyList<FileAction> Fix(string id) => counter.Scan.Findings.First(finding => finding.Id.StartsWith(id)).Options[0].Actions;
        // Claude Code gets to read the file, Codex all of it, then the file loses what it says twice.
        // The last one can't be made a second time.
        IReadOnlyList<IReadOnlyList<FileAction>> fixes = [Fix("unread"), Fix("codex-limit"), Fix("repeat"), Fix("repeat")];
        var planned = counter.Effects(fixes, before);
        List<ContextEffect?> alone = [.. fixes.Select(actions => counter.Effect(actions, before))];

        var pieces = before;
        List<ContextEffect?> made = [];
        List<FileAction> done = [];
        foreach (var actions in fixes)
        {
            try
            {
                changer.Apply(actions, "", "");
            }
            catch (ChangeException)
            {
                made.Add(null);
                continue;
            }
            var now = LoadCounter.Of(folder, counter.Scan, home.Variables).Pieces();
            made.Add(ContextEffect.Of(actions, pieces, now, [folder]));
            pieces = now;
            done.AddRange(actions);
        }
        Assert.Equal(4, planned.Each.Count);
        for (var index = 0; index < made.Count; index++) Same(made[index], planned.Each[index], $"fix {index + 1}");
        Same(ContextEffect.Of(done, before, pieces, [folder]), planned.Joint, "together");
        Assert.True(planned.Each[3] is null && planned.Each[2] is not null);

        // The first is counted as it would be alone. The third takes from Claude Code what the first
        // gave it, and alone it would take nothing from an agent that doesn't read the file.
        Same(alone[0], planned.Each[0], "alone");
        var given = planned.Each[0]!.Changes.First(change => change.Tool == AITool.Claude).Tokens;
        var taken = planned.Each[2]!.Changes.First(change => change.Tool == AITool.Claude).Tokens;
        Assert.True(given > 5_000 && taken < -5_000, $"{given} {taken}");
        Assert.DoesNotContain(alone[2]!.Changes, change => change.Tool == AITool.Claude);
        // Together they leave Claude Code with that one rule more, not with all of the file.
        var together = planned.Joint!.Changes.First(change => change.Tool == AITool.Claude).Tokens;
        Assert.True(together == given + taken && together < 500, $"{together} {given} {taken}");
    }

    [Fact]
    public void SaysWhatAnAgentGains()
    {
        home.UseProjects(["blog"], []);
        home.Write("Write for readers in a hurry.\n", "blog/AGENTS.md");
        home.Write("Check every link.\n", "blog/CLAUDE.md");
        AddSkill("report", "Weekly report.", ".gemini/skills");
        AddSkill("minutes", "Meeting notes.", ".gemini/skills");
        var (counter, before) = Count();
        ContextEffect Effect(string id)
        {
            var effect = counter.Effect(counter.Scan.Findings.First(finding => finding.Id.StartsWith(id)).Options[0].Actions, before);
            Assert.NotNull(effect);
            return effect;
        }

        var unread = Effect("unread");
        Assert.Equal("Claude Code starts reading AGENTS.md in blog.", unread.Gain);
        // The new lines in CLAUDE.md, and the file they pull in.
        var more = Tokens("@AGENTS.md\n\nCheck every link.\n", AITool.Claude) - Tokens("Check every link.\n", AITool.Claude) + Tokens("Write for readers in a hurry.\n", AITool.Claude);
        Assert.Equal([new ContextLoad(AITool.Claude, new LoadScope.Project("blog"), more, true)], unread.Changes);

        var unseen = Effect("unseen-skills");
        Assert.Equal("Gemini finds minutes and report.", unseen.Gain);
        Assert.Equal(["gemini Every request", "gemini Only when used"], unseen.Changes.Select(change => change.Id));
    }

    [Fact]
    public void SaysNothingAboutWhatItDoesNotCount()
    {
        home.Write("Be brief.\n", ".claude/CLAUDE.md");
        home.Write("{}", ".claude.json");
        var (counter, before) = Count();
        string[] lines = ["Be brief.", ""];
        // Not a file any agent reads.
        Assert.Null(counter.Effect([new FileAction.Edit(home[".claude.json"], [LineEdit.In(["{}"], 1, ["{}"], ["{ }"])])], before));
        // Read, but the same size afterwards.
        Assert.Equal(new ContextEffect([]), counter.Effect([new FileAction.Edit(home[".claude/CLAUDE.md"], [LineEdit.In(lines, 1, ["Be brief."], ["Be short."])])], before));
        // No longer fits the file.
        Assert.Null(counter.Effect([new FileAction.Edit(home[".claude/CLAUDE.md"], [LineEdit.In(["Be long.", ""], 1, ["Be long."], [])])], before));
    }

    // MARK: Helpers

    private (LoadCounter Counter, IReadOnlyList<LoadPiece> Pieces) Count()
    {
        var counter = new LoadCounter(home.Folder, home.Scan(), home.Variables);
        return (counter, counter.Pieces());
    }

    private IReadOnlyList<LoadPiece> Pieces() => Count().Pieces;

    private static int Tokens(string text, AITool tool) => TokenEstimate.Tokens(text, tool);

    private void AddSkill(string name, string description, string folder, string more = "") =>
        home.Write($"---\nname: {name}\ndescription: {description}\n{more}---\nDo the {name}.\n", $"{folder}/{name}/SKILL.md");

    /// <summary>Says which pieces differ when two counts aren't alike.</summary>
    private static void Alike(IReadOnlyList<LoadPiece> expected, IReadOnlyList<LoadPiece> actual, string name) =>
        Assert.True(expected.SequenceEqual(actual),
            $"{name}\n{string.Join('\n', expected.Except(actual).Select(piece => "expected " + piece))}\n{string.Join('\n', actual.Except(expected).Select(piece => "actual " + piece))}");

    private static void Same(ContextEffect? expected, ContextEffect? actual, string name)
    {
        static string Text(ContextEffect? effect) =>
            effect is null ? "nothing" : $"[{string.Join(", ", effect.Changes.Select(change => $"{change.Id} {change.Tokens}"))}] {effect.Gain} {effect.Note}";
        Assert.True(expected == actual, $"{name}: expected {Text(expected)}, actual {Text(actual)}");
    }

    /// <summary>The rules and skills a scan found, written out line by line. Two scans that found the same come out alike.</summary>
    private static string[] Shape(ScanResult scan) =>
    [
        .. scan.RuleFiles.Select(file => $"rules {file.Path} {file.Url} {string.Join(',', file.Agents)} {file.Content}"),
        .. scan.Skills.Select(skill => $"skill {skill.Name} {skill.Path} {skill.Url} {string.Join(',', skill.Agents)} {skill.Project} {skill.FrontMatter.Text} "
            + string.Join(';', skill.Places.OrderBy(place => place.Key, StringComparer.Ordinal).Select(place => $"{place.Key}={string.Join(',', place.Value)}"))),
        .. scan.RulePlaces.OrderBy(places => places.Key).Select(places => $"places {places.Key} {string.Join(';', places.Value)}"),
        .. scan.CodexReads.Select(files => $"codex {string.Join(';', files)}")
    ];
}
