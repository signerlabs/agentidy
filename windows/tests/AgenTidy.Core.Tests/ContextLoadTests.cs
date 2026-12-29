namespace AgenTidy.Core.Tests;

public sealed class ContextLoadTests
{
    private static readonly LoadScope always = new LoadScope.Always(), whenUsed = new LoadScope.WhenUsed(), newsletter = new LoadScope.Project("newsletter");

    private readonly IReadOnlyList<ContextLoad> before =
    [
        new(AITool.Claude, always, 5_694),
        new(AITool.Claude, newsletter, 417),
        new(AITool.Codex, always, 1_236)
    ];

    [Fact]
    public void AddsUpWhatAFixChanges()
    {
        var after = before.Applying([new(AITool.Claude, always, -2_310), new(AITool.Claude, always, -17), new(AITool.Gemini, whenUsed, 1_874)]);
        Assert.Equal([3_367, 417, 1_236, 1_874], after.Select(load => load.Tokens));
        // What wasn't touched is left out, and each agent's lines stay together.
        var lines = LoadChange.Lines(before, after);
        Assert.Equal(["claude Every request", "gemini Only when used"], lines.Select(line => line.Id));
        Assert.Equal(0, lines[^1].Before.Tokens);
    }

    [Fact]
    public void ShowsWhatIsNoLongerRead()
    {
        var line = Assert.Single(LoadChange.Lines(before, [.. before.Take(2)]));
        Assert.Equal(0, line.After.Tokens);
        Assert.Equal(1_236, line.Before.Tokens);
    }

    [Fact]
    public void CallsASmallChangeAboutTheSame()
    {
        // One rule swapped for another of the same length: nobody would notice seven tokens.
        var effect = new ContextEffect([new(AITool.Claude, always, 7), new(AITool.Codex, always, -2), new(AITool.Claude, newsletter, 41)]);
        Assert.Equal([41], effect.Noticeable.Select(load => load.Tokens));
        // Every request counts what one agent reads anywhere and in a project together.
        Assert.Equal([48], effect.EveryRequest.Select(load => load.Tokens));
        Assert.Equal(["claude In newsletter"], LoadChange.Lines(before, before.Applying(effect.Changes)).Select(line => line.Id));
    }

    [Fact]
    public void CountsARequestInOneProjectAtATime()
    {
        // The same line in three projects. No request reads it three times.
        var line = new ContextEffect([.. new[] { "shop", "blog", "newsletter" }.Select(name => new ContextLoad(AITool.Claude, new LoadScope.Project(name), 5))]);
        Assert.Empty(line.EveryRequest);
        Assert.Equal("What your agents read stays about the same size.", line.SameSize);
        // Where projects differ, it is the one that changes most. What is always read counts in all of them.
        var effect = new ContextEffect(
        [
            new(AITool.Codex, new LoadScope.Project("shop"), 40),
            new(AITool.Claude, always, 20),
            new(AITool.Claude, new LoadScope.Project("shop"), -320),
            new(AITool.Claude, new LoadScope.Project("blog"), 30),
            new(AITool.Gemini, whenUsed, 900)
        ]);
        Assert.Equal(["codex Every request", "claude Every request"], effect.EveryRequest.Select(load => load.Id));
        Assert.Equal([40, -300], effect.EveryRequest.Select(load => load.Tokens));
        Assert.Null(effect.SameSize);
        // A project that takes back what is added everywhere: the others still read more.
        var moved = new ContextEffect([new(AITool.Claude, always, 60), new(AITool.Claude, new LoadScope.Project("shop"), -60)]);
        Assert.Equal([60], moved.EveryRequest.Select(load => load.Tokens));
        Assert.Equal("Nothing your agents read changes size.", new ContextEffect([]).SameSize);
    }

    [Fact]
    public void MarksAnEstimateAndKeepsItsDigits()
    {
        var load = new ContextLoad(AITool.Codex, always, 1_236);
        Assert.Equal("1,236", load.Text);
        Assert.Equal("~1,236", load.Estimated.Text);
        Assert.Equal("~\u22122,352", new ContextLoad(AITool.Codex, always, -2_352).Estimated.SignedText);
        Assert.Equal("~+96", new ContextLoad(AITool.Codex, always, 96).Estimated.SignedText);
        Assert.Equal("0", new ContextLoad(AITool.Codex, always, 0).Estimated.Text);
        // Two tokens fewer are no line in the picture, and forty are one. Rounded to two digits, the
        // first would look like a hundred and the second like none.
        IReadOnlyList<ContextLoad> loads = [new ContextLoad(AITool.Codex, always, 5_651).Estimated];
        Assert.Empty(LoadChange.Lines(loads, loads.Applying([new(AITool.Codex, always, -2)])));
        Assert.Equal(["~5,611"], LoadChange.Lines(loads, loads.Applying([new(AITool.Codex, always, -40)])).Select(line => line.After.Text));
    }

    [Fact]
    public void SavesAnEffectWithTheRecordOfAChange()
    {
        var effect = new ContextEffect(
            [new(AITool.Claude, always, -34, true), new(AITool.Codex, new LoadScope.Project("shop"), 120, true), new(AITool.Gemini, whenUsed, 7)],
            Gain: "Codex starts reading AGENTS.md in shop.");
        var planned = new ContextEffect([], Note: "Nothing they read changes size.");
        var change = new SavedChange(Guid.NewGuid(), DateTimeOffset.Now, "Fixed", "repeat", [], []) { Effect = effect, Planned = planned };
        var saved = change.Text;
        var read = Assert.IsType<SavedChange>(SavedChange.Read(saved));
        Assert.Equal(effect, read.Effect);
        Assert.Equal(planned, read.Planned);
        Assert.Contains("\"scope\":\"project\"", saved);
        // A record from before effects were noted.
        var old = SavedChange.Read("""{"id":"6F9619FF-8B86-D011-B42D-00C04FC964FF","date":"2026-12-24T10:00:00.0000000+00:00","title":"Fixed","findingID":"repeat","isUndone":false,"newFolders":[],"steps":[]}""");
        Assert.NotNull(old);
        Assert.Null(old.Effect);
        Assert.Null(old.Planned);
        Assert.False(old.IsUndone);
    }

    [Fact]
    public void ShowsTheLargestOfManyLines()
    {
        IReadOnlyList<ContextLoad> loads = [.. Enumerable.Range(1, 10).Select(n => new ContextLoad(AITool.Claude, new LoadScope.Project($"p{n + 10}"), n == 3 ? 500 : n * 20))];
        var lines = LoadChange.Lines([], loads);
        // Without the two smallest, and still in order.
        Assert.Equal([500, 80, 100, 120, 140, 160, 180, 200], LoadChange.Largest(lines).Select(line => line.After.Tokens));
        Assert.Equal(8, LoadChange.Largest([.. lines.Take(8)]).Count);
    }

    [Fact]
    public void JoinsTheFixesMadeTogether()
    {
        IReadOnlyList<ContextEffect> effects =
        [
            new([new(AITool.Claude, always, 7), new(AITool.Claude, newsletter, 41)], Gain: "One."),
            new([new(AITool.Claude, always, -7), new(AITool.Claude, whenUsed, 386)], Gain: "Two.", Note: "A note.")
        ];
        var joined = ContextEffect.Joining(effects);
        Assert.NotNull(joined);
        Assert.Equal([0, 41, 386], joined.Changes.Select(load => load.Tokens));
        Assert.Equal("One. Two.", joined.Gain);
        Assert.Equal("A note.", joined.Note);
        // What is read only when used isn't part of every request, and nothing is said about no change.
        Assert.Equal([41], joined.EveryRequest.Select(load => load.Tokens));
        Assert.Null(ContextEffect.Joining([]));
    }
}
