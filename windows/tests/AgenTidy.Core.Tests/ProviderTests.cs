namespace AgenTidy.Core.Tests;

/// <summary>Checks with the user's own key, against a stand-in for the providers.</summary>
public sealed class ProviderTests : IDisposable
{
    private readonly TemporaryHome home = new();
    private readonly Guidance guidance;
    private readonly CheckInput input = new(
    [
        new(@"~\.claude\CLAUDE.md", @"C:\x", [AITool.Claude], "Publish in English.\ntoken: " + "abcd" + "1234\n"),
        new(@"~\blog\CLAUDE.md", @"C:\y", [AITool.Claude], "Publish in Spanish.\n")
    ], [], []);

    public ProviderTests() => guidance = new GuidanceStore(home.Launch()).Current;

    public void Dispose() => home.Dispose();

    private const string Found = """
        {"findings":[{"kind":"conflict","title":"English or Spanish?","why":"Two rules disagree.","guidance":null,
        "evidence":[{"quote":"Publish in English.","file":1,"line":1},{"quote":"Publish in Spanish.","file":2,"line":1}],
        "options":[{"title":"English","changes":[{"find":"Publish in Spanish.","replace":"Publish in English.","file":2,"line":1}],"setAside":[],"turnOff":[]},
        {"title":"Made up","changes":[{"find":"Not in there","replace":"x","file":2,"line":1}],"setAside":[],"turnOff":[]}]}]}
        """;

    private const string Sound = """{"verdicts":[{"finding":1,"leave_out":null,"same_as":null,"options":[1],"fix":null,"worth":2}]}""";
    private const string Nothing = """{"findings":[]}""";

    private static (int, string) Good(APIProvider provider, string text) => (200, (provider switch
    {
        APIProvider.Claude => """{"stop_reason": "end_turn", "content": [{"type": "thinking", "thinking": ""}, {"type": "text", "text": TEXT}]}""",
        APIProvider.OpenAI => """{"status": "completed", "output": [{"type": "reasoning"}, {"type": "message", "content": [{"type": "output_text", "text": TEXT}]}]}""",
        _ => """{"status": "completed", "steps": [{"type": "thought"}, {"type": "model_output", "content": [{"type": "text", "text": TEXT}]}]}"""
    }).Replace("TEXT", Json.Quote(text)));

    private StandIn network = new([]);

    private ProviderService Service(APIProvider provider, params (int, string)[] answers)
    {
        network = new(answers);
        return new(new ProviderCall(provider), "test-key", network) { Pause = TimeSpan.Zero };
    }

    private Task<IReadOnlyList<CheckAnswer.Problem>> Check(ProviderService service, CheckInput? other = null) => service.CheckAsync(other ?? input, guidance, TestContext.Current.CancellationToken);

    private static async Task Fails(ProviderProblem problem, Task task) => Assert.Equal(problem, (await Assert.ThrowsAsync<ProviderException>(() => task)).Problem);

    [Theory]
    [InlineData(APIProvider.Claude)]
    [InlineData(APIProvider.OpenAI)]
    [InlineData(APIProvider.Gemini)]
    public async Task AsksAndReadsTheAnswer(APIProvider provider)
    {
        var problem = Assert.Single(await Check(Service(provider, Good(provider, Found), Good(provider, Sound))));
        Assert.Equal("English or Spanish?", problem.Title);
        Assert.Equal(["English"], problem.Options.Select(option => option.Title));

        Assert.Equal(2, network.Requests.Count);
        var request = network.Requests[0];
        Assert.DoesNotContain("abcd1234", request.Body);
        Assert.Contains("[removed]", request.Body);
        Assert.Contains(guidance.Models[provider.RawValue], request.Body);
        switch (provider)
        {
            case APIProvider.Claude:
                Assert.Equal(("https://api.anthropic.com/v1/messages", "test-key"), (request.Url, request.Headers["x-api-key"]));
                Assert.True(request.Headers.ContainsKey("anthropic-version"));
                break;
            case APIProvider.OpenAI:
                Assert.Equal(("https://api.openai.com/v1/responses", "Bearer test-key"), (request.Url, request.Headers["Authorization"]));
                Assert.Contains("\"store\":false", request.Body);
                break;
            default:
                Assert.Equal(("https://generativelanguage.googleapis.com/v1/interactions", "test-key"), (request.Url, request.Headers["x-goog-api-key"]));
                Assert.Contains("\"store\":false", request.Body);
                break;
        }
        // The second question shows what was found, next to the files.
        var review = network.Requests[1].Body;
        Assert.Contains("Review this finding.", review);
        Assert.Contains("English or Spanish?", review);
        Assert.DoesNotContain("abcd1234", review);
        // A key never travels in the address or the text.
        Assert.DoesNotContain("test-key", request.Url + request.Body);
    }

    [Theory]
    [InlineData(APIProvider.Claude)]
    [InlineData(APIProvider.OpenAI)]
    [InlineData(APIProvider.Gemini)]
    public async Task SaysWhatIsWrongWithTheKey(APIProvider provider)
    {
        const string Refusal = """{"error": {"type": "authentication_error", "message": "no"}}""";
        var stop = TestContext.Current.CancellationToken;
        await Fails(new ProviderProblem.BadKey(), Check(Service(provider, (401, Refusal))));
        await Fails(new ProviderProblem.BadKey(), Service(provider, (401, Refusal)).CheckKeyAsync(stop));
        await Service(provider, (200, "{}")).CheckKeyAsync(stop);
        // It may not list models, and still be good for a check.
        await Service(provider, (403, """{"error": {"message": "no access"}}""")).CheckKeyAsync(stop);
    }

    [Fact]
    public async Task TellsNoMoneyFromTooFast()
    {
        const string Fast = """{"error": {"type": "requests", "code": "rate_limit_exceeded", "message": "slow"}}""";
        Assert.Single(await Check(Service(APIProvider.OpenAI, (429, Fast), Good(APIProvider.OpenAI, Found), Good(APIProvider.OpenAI, Sound))));
        await Fails(new ProviderProblem.Busy(), Check(Service(APIProvider.OpenAI, [.. Enumerable.Repeat((429, Fast), 9)])));
        Assert.Equal(6, network.Requests.Count);
        foreach (var code in new[] { "insufficient_quota", "project_spend_limit_exceeded", "credit_balance_exhausted" })
        {
            await Fails(new ProviderProblem.NoCredit(), Check(Service(APIProvider.OpenAI, (429, $"{{\"error\": {{\"code\": \"{code}\"}}}}"))));
            Assert.Single(network.Requests);
        }
        await Fails(new ProviderProblem.NoCredit(), Check(Service(APIProvider.Claude, (400, """{"error": {"type": "invalid_request_error", "message": "Your credit balance is too low."}}"""))));
        await Fails(new ProviderProblem.Other("Needs a workspace"), Check(Service(APIProvider.Claude, (400, """{"error": {"type": "invalid_request_error", "message": "Needs a workspace"}}"""))));
    }

    [Theory]
    [InlineData(APIProvider.Claude, """{"input_tokens": 900, "cache_creation_input_tokens": 40, "cache_read_input_tokens": null, "output_tokens": 60}""")]
    [InlineData(APIProvider.OpenAI, """{"input_tokens": 940, "output_tokens": 60, "total_tokens": 1000}""")]
    [InlineData(APIProvider.Gemini, """{"total_input_tokens": 940, "total_output_tokens": 20, "total_thought_tokens": 40, "total_tokens": 1000}""")]
    public async Task CountsWhatACheckUsed(APIProvider provider, string usage)
    {
        (int, string) Counted(string text) => (200, $"{Good(provider, text).Item2[..^1]}, \"error\": null, \"usage\": {usage}}}");
        // The one that could not be used was paid for as well. An error was not.
        var asked = Service(provider, Counted("oops"), (429, """{"error": {"message": "slow"}}"""), Counted(Found), Counted(Sound));
        Assert.Single(await Check(asked));
        Assert.Equal(3000, asked.Tokens);
        // Without a count for one of them there is none for all.
        var silent = Service(provider, Counted(Found), Good(provider, Sound));
        Assert.Single(await Check(silent));
        Assert.Null(silent.Tokens);
    }

    [Fact]
    public async Task UsesTheFreeModelWhenTheKeyHasNoBilling()
    {
        const string Refusal = """{"error": {"code": "permission_denied", "message": "billing"}}""";
        Assert.Single(await Check(Service(APIProvider.Gemini, (403, Refusal), Good(APIProvider.Gemini, Found), Good(APIProvider.Gemini, Sound))));
        // The review does not try the other one again.
        Assert.Equal(3, network.Requests.Count);
        Assert.All(network.Requests.Skip(1), request => Assert.Contains(guidance.Models["geminiFree"], request.Body));
        await Fails(new ProviderProblem.NoAccess(), Check(Service(APIProvider.Gemini, (403, Refusal), (403, Refusal))));
    }

    [Fact]
    public async Task ThrowsAwayHalfAnAnswer()
    {
        var none = new ProviderProblem.NoAnswer();
        await Fails(none, Check(Service(APIProvider.Claude, (200, """{"stop_reason": "max_tokens", "content": [{"type": "text", "text": "{"}]}"""))));
        await Fails(none, Check(Service(APIProvider.Claude, (200, """{"stop_reason": "refusal", "content": []}"""))));
        await Fails(none, Check(Service(APIProvider.OpenAI, (200, """{"status": "incomplete", "output": []}"""))));
        // Broken JSON is worth one more try.
        Assert.Single(await Check(Service(APIProvider.Claude, Good(APIProvider.Claude, "oops"), Good(APIProvider.Claude, Found), Good(APIProvider.Claude, Sound))));
        Assert.Single(await Check(Service(APIProvider.Claude, (200, """{"stop_reason": "schema_enforcement_failed"}"""), Good(APIProvider.Claude, Found), Good(APIProvider.Claude, Sound))));
    }

    [Fact]
    public async Task LeavesOutWhatTheReviewTurnsDown()
    {
        var settled = Sound.Replace("\"leave_out\":null", "\"leave_out\":\"settled\"");
        Assert.Empty(await Check(Service(APIProvider.Claude, Good(APIProvider.Claude, Found), Good(APIProvider.Claude, settled))));
        // Nothing found, nothing to review.
        Assert.Empty(await Check(Service(APIProvider.Claude, Good(APIProvider.Claude, Nothing))));
        Assert.Single(network.Requests);
    }

    [Fact]
    public async Task GivesNoResultWhenAPartWasNotLookedAt()
    {
        var text = string.Concat(Enumerable.Repeat("- Long.\n", 1_500));
        var big = new CheckInput(new[] { "a", "b", "c" }.Select(name => new RuleFile($@"~\{name}\CLAUDE.md", $@"C:\{name}", [AITool.Claude], text)), [], []);
        var healthy = Good(APIProvider.Claude, Nothing);
        Assert.Empty(await Check(Service(APIProvider.Claude, healthy, healthy, healthy), big));
        Assert.Equal(3, network.Requests.Count);
        await Fails(new ProviderProblem.BadKey(), Check(Service(APIProvider.Claude, healthy, healthy, (401, "{}")), big));
    }

    [Fact]
    public void ComesWithSoundGuidance()
    {
        Assert.Subset(guidance.Models.Keys.ToHashSet(), APIProvider.AllCases.Select(provider => provider.RawValue).ToHashSet());
        Assert.NotEmpty(guidance.Check.Instructions);
        Assert.NotEmpty(guidance.Review.Instructions);
        Assert.True(guidance.Statements.Count > 20);
        Assert.All(guidance.AllNews, news => Assert.NotNull(news.Day));
        // What the three providers all take.
        var schema = Json.Write(guidance.Check.Schema) + Json.Write(guidance.Review.Schema);
        foreach (var word in new[] { "nullable", "oneOf", "allOf", "maxItems", "minimum" }) Assert.DoesNotContain($"\"{word}\"", schema);
    }
}
