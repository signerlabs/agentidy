namespace AgenTidy.Core.Tests;

/// <summary>Splitting a setup, edits of a few words, and what the review does with what was found. The cases are those of AgenTidy's server.</summary>
public sealed class CheckPartTests
{
    // MARK: Parts

    private static readonly string large = new('x', 9_000);

    private static RuleFile File(string path, string? content = null) => new(path, @"C:\x", [AITool.Claude], content ?? large);

    /// <summary>One line per part: the files to compare with, then the ones to check.</summary>
    private static string[] Shown(params RuleFile[] files) =>
        [.. new CheckInput(files, [], []).Parts.Select(part => string.Join(' ', part.Files.Take(part.Shared).Select(file => file.Path)) + " | " + string.Join(' ', part.Files.Skip(part.Shared).Select(file => file.Path)))];

    [Fact]
    public void AsksOnceAboutASmallSetup() =>
        Assert.Equal([@" | ~\.claude\CLAUDE.md ~\a\CLAUDE.md"], Shown(File(@"~\.claude\CLAUDE.md", "a"), File(@"~\a\CLAUDE.md", "b")));

    [Fact]
    public void PutsEveryFileNextToTheOnesReadWithIt()
    {
        const string Me = @"~\.claude\CLAUDE.md", Work = @"~\work\CLAUDE.md", Rule = @"~\work\.claude\rules\a.md", Shop = @"~\work\shop\CLAUDE.md", Blog = @"~\work\blog\CLAUDE.md", Notes = @"~\workshop\CLAUDE.md";
        Assert.Equal(
        [
            $" | {Me}",
            // Both are about the same folder, so they stay together although they are too much for one part.
            $"{Me} | {Work} {Rule}",
            $"{Me} {Work} {Rule} | {Blog}",
            $"{Me} {Work} {Rule} | {Shop}",
            // Not a folder in ~\work, only one that starts with the same letters.
            $"{Me} | {Notes}"
        ], Shown([.. new[] { Me, Work, Rule, Shop, Blog, Notes }.Select(path => File(path))]));
    }

    [Fact]
    public void KeepsAProjectOnAnotherDriveApart()
    {
        const string Me = @"~\.claude\CLAUDE.md", Top = @"D:\work\CLAUDE.md", Shop = @"D:\Work\shop\CLAUDE.md";
        Assert.Equal([$" | {Me}", $"{Me} | {Top}", $"{Me} {Top} | {Shop}"], Shown(File(Me), File(Top), File(Shop)));
    }

    [Fact]
    public void ChecksSmallProjectsTogether()
    {
        const string Me = @"~\.codex\AGENTS.md";
        var small = new string('x', 6_000);
        Assert.Equal([$" | {Me}", $@"{Me} | ~\a\AGENTS.md ~\b\AGENTS.md", $@"{Me} | ~\c\AGENTS.md"], Shown([File(Me), .. new[] { "a", "b", "c" }.Select(name => File($@"~\{name}\AGENTS.md", small))]));
    }

    [Fact]
    public void MarksWhatIsOnlyThereToCompareWith()
    {
        var message = new CheckInput([File(@"~\.claude\CLAUDE.md"), File(@"~\a\CLAUDE.md")], [], []).Parts[1].Message("M");
        Assert.Contains("path=\"~\\.claude\\CLAUDE.md\" read_by=\"Claude Code\" lines=\"1\" shared=\"yes\">", message);
        Assert.Contains("path=\"~\\a\\CLAUDE.md\" read_by=\"Claude Code\" lines=\"1\">", message);
    }

    // MARK: Edits of a few words

    /// <summary>What the lines become. Null when the fix isn't sound.</summary>
    private static string[]? Change(int line, params (string Find, string Replace)[] edits)
    {
        var part = new CheckPart([new(@"~\a\CLAUDE.md", [AITool.Claude], "# A\n- Port 5173, wait 8 seconds, then retry. Port 80 is taken.\n- Ask first.\n")]);
        var fix = new CheckReview.Fix("Fix", [.. edits.Select(edit => new RawAnswer.Change(1, line, edit.Find, edit.Replace))]);
        return new AnswerChecker(part, []).Check(fix, "unclear") is { } option ? [.. option.Changes.Select(change => string.Join('\n', change.Added))] : null;
    }

    [Fact]
    public void ChangesAFewWordsOfALine()
    {
        Assert.Equal(["- Port 5273, wait 8 seconds, then retry. Port 80 is taken."], Change(2, ("5173", "5273"))!);
        Assert.Equal(["- Port 52730, wait 5 seconds, then retry. Port 80 is taken."], Change(2, ("8 seconds", "5 seconds"), ("5173", "52730"))!);
        Assert.Null(Change(2, ("wait 8 seconds", ""), ("8 seconds", "5 seconds")));
        // There twice, or not at all.
        Assert.Null(Change(2, ("Port", "Socket")));
        Assert.Null(Change(2, ("9 seconds", "")));
        // Only the bullet would be left.
        Assert.Equal([""], Change(3, ("Ask first.", ""))!);
    }

    // MARK: The review

    private readonly CheckPart part = new(
    [
        new(@"~\CLAUDE.md", [AITool.Claude], "See below.\n"), new(@"~\a\CLAUDE.md", [AITool.Claude], "one\ntwo\nthree\n"), new(@"~\b\CLAUDE.md", [AITool.Claude], "one\n")
    ]);

    private const string A = @"~\a\CLAUDE.md", B = @"~\b\CLAUDE.md";

    private static CheckAnswer.Problem Problem(string title, string path, int line, string kind = "conflict", params string[] added) =>
        new("", kind, AssetKind.Rules, title, "", [AITool.Claude], null, [new(path, line, title)], [new("", title, [new(path, line, [title], added)])]);

    private IReadOnlyList<CheckAnswer.Problem> Review(CheckAnswer.Problem[] problems, params string[] verdicts)
    {
        var all = verdicts.Select((more, index) =>
        {
            var given = more.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(one => one.Split('=', 2)).ToDictionary(one => one[0], one => one[1]);
            return $"{{\"finding\":{index + 1},\"leave_out\":{given.GetValueOrDefault("leave_out", "null")},\"same_as\":{given.GetValueOrDefault("same_as", "null")},\"options\":{given.GetValueOrDefault("options", "[1]")},\"fix\":{given.GetValueOrDefault("fix", "null")},\"worth\":{given.GetValueOrDefault("worth", "2")}}}";
        });
        return CheckReview.Gather([new CheckReview(problems, part, []).Apply(CheckReview.Read(Json.Table($"{{\"verdicts\":[{string.Join(',', all)}]}}")!))]);
    }

    [Fact]
    public void ShowsTheMostUsefulFirst()
    {
        CheckAnswer.Problem[] found = [Problem("one", A, 1, "duplicate"), Problem("two", A, 2), Problem("three", A, 3), Problem("one", B, 1)];
        var shown = Review(found, "", "", "worth=3", "leave_out=\"settled\"");
        Assert.Equal(["three", "two", "one"], shown.Select(problem => problem.Title));
        Assert.Equal(["ai-1", "ai-2", "ai-3"], shown.Select(problem => problem.Id));
        // Two fixes for one line cannot both be made.
        Assert.Equal(["also two", "three"], Review([found[1], Problem("also two", A, 2), found[2]], "", "worth=3", "").Select(problem => problem.Title));
    }

    [Fact]
    public void TakesABetterFixWhenItIsProven()
    {
        IReadOnlyList<CheckAnswer.Problem> Better(string find) => Review([Problem("two", A, 2)], $"options=[];fix={{\"title\":\"Better\",\"changes\":[{{\"file\":2,\"line\":2,\"find\":\"{find}\",\"replace\":\"2\"}}]}}");
        Assert.Equal(["Better"], Assert.Single(Better("two")).Options.Select(option => option.Title));
        Assert.Empty(Better("made up"));
    }

    [Fact]
    public void MakesOneOfTheSameIssueInSeveralPlaces()
    {
        var joined = Assert.Single(Review([Problem("one", A, 1), Problem("one", B, 1)], "", "same_as=1"));
        Assert.Equal([A, B], joined.Options[0].Changes.Select(change => change.Path));

        // The same words get the same new words.
        static CheckAnswer.Problem Pointer(string path, string start, string added) => Problem($"{start} (how: see \"Overview\" in the workspace file)", path, 1, "conflict", added);
        var fixedOnes = Review([Pointer(A, "Shop", "Shop (how: see \"Overview\" in notes.md)"), Pointer(B, "Blog", "Blog")], "", "same_as=1");
        Assert.Equal(["Shop (how: see \"Overview\" in notes.md)", "Blog (how: see \"Overview\" in notes.md)"], fixedOnes[0].Options[0].Changes.Select(change => Assert.Single(change.Added)));
    }

    [Fact]
    public void JoinsADeadPointerThatPartsHaveInCommon()
    {
        static IReadOnlyList<CheckReview.Passed> Pointing(string path, string kind)
        {
            var one = Problem("one", path, 1, kind);
            return [new(one with { Evidence = [.. one.Evidence, new(@"~\CLAUDE.md", 1, "See below.")] }, 2)];
        }
        var joined = Assert.Single(CheckReview.Gather([Pointing(A, "unclear"), Pointing(B, "unclear")]));
        Assert.Equal((3, 2), (joined.Evidence.Count, joined.Options[0].Changes.Count));
        Assert.Equal(2, CheckReview.Gather([Pointing(A, "conflict"), Pointing(B, "conflict")]).Count);
    }

    [Fact]
    public void FillsAShortListWithTidyingUp()
    {
        static IReadOnlyList<CheckReview.Passed> Passed(int worth, int count) => [.. Enumerable.Range(0, count).Select(index => new CheckReview.Passed(Problem($"{worth}", $@"~\{worth}\{index}", 1), worth))];
        Assert.Equal(["2", "2", .. Enumerable.Repeat("1", 8)], CheckReview.Gather([Passed(1, 12), Passed(2, 2)]).Select(problem => problem.Title));
        Assert.Equal(Enumerable.Repeat("3", 15), CheckReview.Gather([Passed(1, 9), Passed(3, 20)]).Select(problem => problem.Title));
    }
}
