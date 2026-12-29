using System.Text;

namespace AgenTidy.Core.Tests;

/// <summary>Signing in, backups, reminders and the store, against a stand-in for the server.</summary>
public sealed class ServiceTests : IDisposable
{
    private readonly TemporaryHome home = new();
    private readonly MemorySecrets secrets = new();

    public ServiceTests() => home.Program("claude", "codex");

    public void Dispose() => home.Dispose();

    private Launch Launch(params string[] more) => new(["-atHome", home.Url, "-atServer", "http://127.0.0.1:1", .. more], secrets);

    /// <summary>What AgenTidy's server does, for one account.</summary>
    private sealed class Server
    {
        public string? Backup;
        public StandIn Network { get; }

        public Server() => Network = new(asked => (asked.Method, new Uri(asked.Url).AbsolutePath) switch
        {
            ("POST", "/auth/code") => (200, "{}"),
            ("POST", "/auth/verify") => Json.Table(asked.Body)!.Text("code") == "123456"
                ? (200, """{"accessToken":"a1","expiresAt":4000000000,"refreshToken":"r1","email":"ada@example.com"}""") : (400, """{"error":"bad_code"}"""),
            ("POST", "/auth/refresh") => (401, """{"error":"signed_out"}"""),
            ("POST", "/auth/signout") => (200, "{}"),
            ("GET", "/v1/backup") => (200, $$"""{"device":"approved","needsApproval":false,"backups":[{{(Backup is null ? "" : """{"id":"b1","createdAt":1,"device":"PC","isThisDevice":true,"counts":{"rules":1}}""")}}],"devices":[],"waiting":[]}"""),
            ("PUT", "/v1/backup") => Save(asked.Body),
            ("GET", "/v1/backup/b1") => (200, Backup!),
            ("GET", "/v1/guidance") => (404, "{}"),
            _ => (404, """{"error":"not_found"}""")
        });

        private (int, string) Save(string body)
        {
            var isFirst = Backup is null;
            Backup = body;
            return (200, isFirst ? """{"recoveryCode":"ABCD-EFGH"}""" : "{}");
        }
    }

    [Fact]
    public async Task SignsInAndOut()
    {
        var server = new Server();
        var service = new AgenTidyService(Launch(), server.Network);
        await service.SendCodeAsync("ada@example.com");
        Assert.Equal(new ServiceProblem.BadCode(), (await Assert.ThrowsAsync<ServiceException>(() => service.SignInAsync("ada@example.com", "0"))).Problem);
        await service.SignInAsync("ada@example.com", "123456");
        Assert.Equal("ada@example.com", new AgenTidyService(Launch(), server.Network).Email);
        // Kept apart from the ones of the real user, and nowhere else.
        Assert.All(secrets.Values.Keys, name => Assert.EndsWith($"[{Launch().Suffix}]", name));
        Assert.Contains("r1", secrets.Values.Values);
        Assert.DoesNotContain("r1", home.Text("AppData/Local/SignerLabs/AgenTidy/settings.json"));
        service.SignOut();
        Assert.DoesNotContain("r1", secrets.Values.Values);
        Assert.Null(new AgenTidyService(Launch(), server.Network).Email);
    }

    [Fact]
    public async Task ForgetsASignInThatEnded()
    {
        var server = new Server();
        await new AgenTidyService(Launch(), server.Network).SignInAsync("ada@example.com", "123456");
        // The next start only has the long-lived token, which the server no longer takes.
        var service = new AgenTidyService(Launch(), server.Network);
        Assert.Equal(new ServiceProblem.SignedOut(), (await Assert.ThrowsAsync<ServiceException>(service.BackupStatusAsync)).Problem);
        Assert.Null(service.Email);
    }

    [Fact]
    public void FixesSkipsAndUndoesInTheStore() => OneThread.Run(async post =>
    {
        home.Write("- Run every test before you push anything.\n- Run every test before you push anything.\n", ".claude/CLAUDE.md");
        home.Write("[mcp_servers.a]\ncommand = \"no-such-program\"\n", ".codex/config.toml");
        var before = home.Contents();
        var store = new AppStore(Launch(), post, new Server().Network);
        var changes = 0;
        store.Changed += () => changes++;
        await store.Scan();
        Assert.Equal((AppStage.Main, 2), (store.Stage, store.OpenFindings.Count));
        Assert.True(changes > 0);

        var repeat = store.Findings.First(finding => finding.Id.StartsWith("repeat:"));
        store.Fix([(repeat, repeat.Options[0])]);
        Assert.Null(store.ChangeProblem);
        Assert.IsType<FindingState.Fixed>(store.StateOf(repeat));
        await Until(() => store.RuleFiles[0].Content == "- Run every test before you push anything.\n");
        var program = store.Findings.First(finding => finding.Id.StartsWith("program:"));
        store.Skip(program);
        Assert.Empty(store.OpenFindings);
        store.Undo(store.History[0]);
        Assert.True(store.StateOf(repeat).IsOpen);
        Assert.Equal(before, home.Contents());

        // The next start remembers both.
        var next = new AppStore(Launch(), post, new Server().Network);
        await next.Scan();
        Assert.True(Assert.Single(next.History).IsUndone);
        Assert.Equal([repeat.Id], next.OpenFindings.Select(finding => finding.Id));
    });

    [Fact]
    public void KeepsTheSheetForWhatCouldBeFixed() => OneThread.Run(async post =>
    {
        home.Write("- Run every test before you push anything.\n- Run every test before you push anything.\n", ".claude/CLAUDE.md");
        home.Write("[mcp_servers.a]\ncommand = \"no-such-program\"\n", ".codex/config.toml");
        home.Write("Old notes.\n", ".claude/notes/old.md");
        var store = new AppStore(Launch(), post, new Server().Network);
        await store.Scan();
        store.Sheet = new AppSheet.FixAll();
        var repeat = store.Findings.First(finding => finding.Id.StartsWith("repeat:"));
        var program = store.Findings.First(finding => finding.Id.StartsWith("program:"));
        // Both take the same folder away, so the second comes too late.
        var takeAway = new FixOption("take-away", "Remove the notes", [new FileChange("notes", [], new FileAction.SetAside(home[".claude/notes"]))]);
        var problem = Assert.IsType<ChangeProblem.SomeLeft>(store.Fix([(repeat, takeAway), (program, takeAway)], closingSheet: false));
        Assert.Equal((1, 2), (problem.Left, problem.All));
        Assert.IsType<AppSheet.FixAll>(store.Sheet);
        Assert.Null(store.ChangeProblem);
        Assert.False(store.StateOf(repeat).IsOpen);
        Assert.True(store.StateOf(program).IsOpen);
        // Nothing could be done: the sheet goes, and the store says why.
        Assert.Null(store.Fix([(program, takeAway)], closingSheet: false));
        Assert.Null(store.Sheet);
        Assert.IsType<ChangeProblem.FileChanged>(store.ChangeProblem);
    });

    [Fact]
    public void BacksUpAndRestoresInTheStore() => OneThread.Run(async post =>
    {
        home.Write("Be brief.\n", ".claude/CLAUDE.md");
        var server = new Server();
        var store = new AppStore(Launch("-atDevice", "PC"), post, server.Network);
        await store.Scan();
        await store.SignInAsync("ada@example.com", "123456");
        await store.BackUpAsync();
        Assert.IsType<AppSheet.RecoveryCode>(store.Sheet);
        Assert.Equal("ABCD-EFGH", store.Cloud!.RecoveryCode);
        Assert.Equal(BackupFreshness.Current, store.Cloud.Freshness);

        File.Delete(home[".claude/CLAUDE.md"]);
        var saved = store.Cloud.Latest!;
        var plan = await store.RestorePlanAsync(saved);
        store.Restore(plan, plan.Entries.Select(entry => entry.Id).ToHashSet(), new Dictionary<string, Dictionary<string, string>>(), saved);
        Assert.Equal("Be brief.\n", home.Text(".claude/CLAUDE.md"));
        store.Undo(store.History[0]);
        Assert.False(File.Exists(home[".claude/CLAUDE.md"]));
    });

    [Fact]
    public void ChecksWithAKeyInTheStore() => OneThread.Run(async post =>
    {
        home.Write("Publish in English.\n", ".claude/CLAUDE.md");
        home.Write("Publish in Spanish.\n", ".codex/AGENTS.md");
        const string Found = """{"findings":[{"kind":"conflict","title":"Which one?","why":"","guidance":null,"evidence":[{"quote":"Publish in English.","file":1,"line":1},{"quote":"Publish in Spanish.","file":2,"line":1}],"options":[{"title":"English","changes":[{"find":"Publish in Spanish.","replace":"Publish in English.","file":2,"line":1}],"setAside":[],"turnOff":[]}]}]}""";
        const string Sound = """{"verdicts":[{"finding":1,"leave_out":null,"same_as":null,"options":[1],"fix":null,"worth":2}]}""";
        var network = new StandIn(asked => asked.Url.EndsWith("/v1/models") ? asked.Headers["x-api-key"] == "good" ? (200, "{}") : (401, "{}")
            : asked.Url.EndsWith("/v1/messages") ? (200, $"{{\"stop_reason\":\"end_turn\",\"content\":[{{\"type\":\"text\",\"text\":{Json.Quote(asked.Body.Contains("Review this finding") ? Sound : Found)}}}],\"usage\":{{\"input_tokens\":700,\"output_tokens\":50}}}}") : (404, "{}"));
        var store = new AppStore(Launch(), post, network);
        await store.Scan();
        Assert.Equal(new ServiceProblem.BadKey(APIProvider.Claude), (await Assert.ThrowsAsync<ServiceException>(() => store.AddKeyAsync("bad", APIProvider.Claude))).Problem);
        Assert.Empty(store.SavedKeys);
        await store.AddKeyAsync("good", APIProvider.Claude);
        await store.RunAICheck(store.CheckInput);
        Assert.Null(store.AIProblem);
        // The question and its review.
        Assert.Equal(1500, store.AICheckTokens);
        var finding = Assert.Single(store.Findings);
        store.Apply(finding.Options[0], finding);
        Assert.Equal("Publish in English.\n", home.Text(".codex/AGENTS.md"));
        store.RemoveKey(APIProvider.Claude);
        Assert.Empty(secrets.Values);
    });

    private static async Task Until(Func<bool> isTrue)
    {
        for (var tries = 0; tries < 100 && !isTrue(); tries++) await Task.Delay(50);
        Assert.True(isTrue());
    }

    // MARK: Samples

    [Fact]
    public void ShowsEverySample() => OneThread.Run(async post =>
    {
        var before = home.Contents();
        var store = new AppStore(Launch("-atFastDemo"), post, new Server().Network);
        foreach (var scenario in DemoScenario.AllCases)
        {
            store.Start(scenario);
            await store.Scan();
            Assert.Equal(scenario.InstalledTools, store.FoundTools);
            Assert.Equal(scenario == DemoScenario.Experienced ? AppStage.Main : AppStage.Summary, store.Stage);
        }
        store.Start(DemoScenario.Experienced);
        await store.Scan();
        await store.RunSampleAICheck();
        Assert.True(store.NewFromAI > 0);
        store.Fix([.. store.OpenFindings.Select(finding => (finding, finding.Options[0]))]);
        Assert.Empty(store.OpenFindings);
        foreach (var entry in store.History) store.Undo(entry);
        Assert.NotEmpty(store.OpenFindings);
        store.Start(DemoScenario.NewPC);
        await store.Scan();
        await store.SignInAsync("ada@example.com", "000000");
        var saved = store.Cloud!.Latest!;
        Assert.NotEmpty((await store.RestorePlanAsync(saved)).Entries);
        // Nothing of this is about the files here.
        Assert.Equal(before, home.Contents());
    });

    // MARK: Reminders

    private sealed class Notes : INotifier
    {
        public bool IsAllowed { get; set; } = true;
        public List<string> Shown { get; } = [];
        public void Show(string title, string body) => Shown.Add($"{title}: {body}");
    }

    private sealed class DailyTask : IDailyTask
    {
        public DailyTaskState State { get; set; }
        public (string Program, string Arguments) Saved;
        public void Save(string program, string arguments) => (Saved, State) = ((program, arguments), DailyTaskState.On);
        public void Delete() => State = DailyTaskState.None;
    }

    [Fact]
    public async Task RemindsOnce()
    {
        var launch = Launch("--daily-check");
        Assert.True(launch.IsDailyCheck);
        var notes = new Notes();
        async Task Look()
        {
            if (await DailyCheck.MessageAsync(launch, new AgenTidyService(launch, new Server().Network)) is var (title, body)) notes.Show(title, body);
        }
        // News would come up too, and depends on today's date.
        foreach (var news in new GuidanceStore(launch).Current.AllNews) NewsFilter.MarkSeen(news, launch.Settings);
        new KnownFindings(launch).Save([]);
        await Look();
        Assert.Empty(notes.Shown);
        home.Write("[mcp_servers.a]\ncommand = \"no-such-program\"\n", ".codex/config.toml");
        var before = home.Contents();
        await Look();
        await Look();
        Assert.Equal(["1 new thing to fix: a can’t start in Codex"], notes.Shown);
        Assert.Equal(before, home.Contents());
    }

    [Fact]
    public async Task TurnsRemindersOnAndOff()
    {
        var task = new DailyTask();
        var notes = new Notes { IsAllowed = false };
        var reminder = new DailyReminder(Launch(), task) { Notifier = notes };
        Assert.False(await reminder.TurnOnAsync(@"C:\AgenTidy\AgenTidy.exe"));
        notes.IsAllowed = true;
        Assert.True(await reminder.TurnOnAsync(@"C:\AgenTidy\AgenTidy.exe"));
        Assert.True(reminder.IsOn);
        Assert.Equal((@"C:\AgenTidy\AgenTidy.exe", $"--daily-check -atHome \"{home.Url}\""), task.Saved);
        await reminder.RenewAfterUpdateAsync(@"D:\AgenTidy\AgenTidy.exe");
        Assert.Equal(@"D:\AgenTidy\AgenTidy.exe", task.Saved.Program);
        // Turned off in Task Scheduler, which AgenTidy respects.
        task.State = DailyTaskState.Off;
        reminder.Refresh();
        Assert.True(reminder.IsBlocked);
        await reminder.RenewAfterUpdateAsync(@"E:\AgenTidy.exe");
        Assert.Equal(DailyTaskState.Off, task.State);
        await reminder.TurnOffAsync();
        Assert.False(reminder.IsOn || reminder.IsBlocked);
    }

    [Fact]
    public void AsksTaskSchedulerWithoutChangingIt() => Assert.Equal(DailyTaskState.None, new WindowsDailyTask($"AgenTidy test {Guid.NewGuid()}").State);

    /// <summary>Under a name of its own, which is gone afterwards.</summary>
    [Fact]
    public void KeepsSecretsInCredentialManager()
    {
        var store = new CredentialStore();
        var name = $"AgenTidy test {Guid.NewGuid()}";
        Assert.Null(store.Read(name));
        try
        {
            Assert.SkipUnless(store.Save(name, "schlüssel €"), "Windows only opens Credential Manager to someone who signed in at the screen.");
            Assert.Equal("schlüssel €", store.Read(name));
            Assert.True(store.Save(name, "new"));
            Assert.Equal("new", store.Read(name));
        }
        finally
        {
            store.Delete(name);
        }
        Assert.Null(store.Read(name));
    }

    [Fact]
    public void KeepsAnotherHomeApart()
    {
        using var second = new TemporaryHome();
        Launch one = Launch(), two = new(["-atHome", second.Url], secrets);
        Assert.NotEqual(one.Suffix, two.Suffix);
        Assert.StartsWith(home.Url, one.DataFolder);
        Assert.StartsWith(home.Url, one.Changer().Folder);
        Assert.IsType<FileVariables>(one.Variables);
        Assert.True(new APIKeys(one).Save("k1", APIProvider.Claude));
        Assert.Null(new APIKeys(two)[APIProvider.Claude]);
        // The same folder in other letters is the same home.
        Assert.Equal(one.Suffix, new Launch(["-atHome", home.Url.ToUpperInvariant()], secrets).Suffix);
    }
}
