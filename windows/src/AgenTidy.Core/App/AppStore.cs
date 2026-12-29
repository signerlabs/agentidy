namespace AgenTidy.Core;

/// <summary>
/// Holds everything the app shows: this PC's own setup, or a sample one from the Demo menu.
/// Files are only changed after the user agreed to a fix, and every change can be undone.
/// Used from the thread of the interface only.
/// </summary>
public sealed class AppStore : Observed
{
    // MARK: Demo switches

    /// <summary>The sample setup being shown. Null for this PC.</summary>
    public DemoScenario? Scenario { get; private set => SetProperty(ref field, value); }
    /// <summary>Shortens waits when UI tests run.</summary>
    private readonly double speed;

    // MARK: This PC

    private readonly Action<Action> post;
    private readonly Launch launch;
    private readonly AgenTidyService service;
    private readonly HomeFolder home;
    private readonly FileChanger changer;
    private readonly APIKeys apiKeys;
    private readonly GuidanceStore guidance;
    private readonly PersonalRules personalRules;
    private readonly HttpMessageHandler? providerHandler;
    private CancellationTokenSource scanTask = new(), refreshTask = new(), checkTask = new(), countTask = new();
    private Task lastRefresh = Task.CompletedTask;
    /// <summary>What was seen of the files since all of them were last looked at.</summary>
    private SeenFiles seen = new();
    /// <summary>False from a scan until what it found has been counted.</summary>
    private bool hasBaseline;

    /// <summary>What the agents read of the rules and skills on this PC, as the files are now. Null until it is counted.</summary>
    private IReadOnlyList<LoadPiece>? Pieces
    {
        get;
        set
        {
            field = value;
            Announce();
        }
    }

    private ScanResult scanned = new();

    private ScanResult Scanned
    {
        get => scanned;
        set
        {
            scanned = value;
            CheckInput = new(value.RuleFiles, value.Skills, value.Servers);
            OnPropertyChanged(nameof(RuleFiles));
        }
    }

    /// <summary>Whether AgenTidy looks once a day by itself.</summary>
    public DailyReminder Reminder { get; }

    /// <summary>Why the last change could not be made or taken back.</summary>
    public ChangeProblem? ChangeProblem { get; set => SetProperty(ref field, value); }
    /// <summary>Why the last AI check gave no result.</summary>
    public ServiceProblem? AIProblem { get; private set => SetProperty(ref field, value); }
    /// <summary>Problems that weren't there at the last scan.</summary>
    public IReadOnlySet<string> NewFindings { get; private set => SetProperty(ref field, value); } = new HashSet<string>();
    /// <summary>What the makers of the user's agents changed lately, newest first.</summary>
    public IReadOnlyList<Guidance.News> News { get; private set => SetProperty(ref field, value); } = [];

    // MARK: Navigation

    public AppStage Stage { get; set => SetProperty(ref field, value); } = AppStage.Welcome;
    public MainSection Section { get; set => SetProperty(ref field, value); } = MainSection.Checkup;
    public AppSheet? Sheet { get; set => SetProperty(ref field, value); }

    // MARK: Scan

    public ScanStep ScanStep { get; private set => SetProperty(ref field, value); } = ScanStep.Tools;
    public bool HasFinishedScan { get; private set => SetProperty(ref field, value); }
    public string ScanPath { get; private set => SetProperty(ref field, value); } = "";
    public IReadOnlyList<AITool> FoundTools { get; private set => SetProperty(ref field, value); } = [];

    // MARK: Checkup

    public IReadOnlyList<Finding> Findings { get; private set => SetProperty(ref field, value); } = [];
    public IReadOnlyDictionary<string, FindingState> States { get; private set => SetProperty(ref field, value); } = new Dictionary<string, FindingState>();
    /// <summary>The list being reviewed. Null shows the overview.</summary>
    public CheckupTab? CheckupTab { get; private set => SetProperty(ref field, value); }
    public string? SelectedFindingID { get; set => SetProperty(ref field, value); }
    /// <summary>Whose model the AI check asks, with the user's own key.</summary>
    public APIProvider? AIProvider { get; private set => SetProperty(ref field, value); }
    /// <summary>The providers there is a key for on this PC.</summary>
    public IReadOnlyList<APIProvider> SavedKeys { get; private set => SetProperty(ref field, value); } = [];
    public bool IsRunningAICheck { get; private set => SetProperty(ref field, value); }
    public bool HasRunAICheck { get; private set => SetProperty(ref field, value); }
    /// <summary>How many problems the last AI check added.</summary>
    public int NewFromAI { get; private set => SetProperty(ref field, value); }
    /// <summary>What the last AI check spent on the user's key, in tokens. Null where that isn't known.</summary>
    public int? AICheckTokens { get; private set => SetProperty(ref field, value); }
    /// <summary>What the agents read when the checkup began.</summary>
    public IReadOnlyList<ContextLoad> Baseline { get; private set => SetProperty(ref field, value); } = [];

    // MARK: Library

    public IReadOnlyList<SetupItem> SetupItems { get; private set => SetProperty(ref field, value); } = [];
    /// <summary>What is being installed right now, by the ID of the catalog item.</summary>
    public IReadOnlySet<string> Installing { get; private set => SetProperty(ref field, value); } = new HashSet<string>();
    public FirstSetupAnswers? Answers { get; private set => SetProperty(ref field, value); }

    // MARK: Account

    public string? AccountEmail { get; private set => SetProperty(ref field, value); }
    /// <summary>The backups of the account. Null when nobody is signed in. Its changes also raise `Changed` here.</summary>
    public CloudStore? Cloud
    {
        get;
        private set
        {
            var old = field;
            if (!SetProperty(ref field, value)) return;
            if (old is not null) old.Changed -= Announce;
            if (value is not null) value.Changed += Announce;
        }
    }
    public bool HasRestored { get; private set => SetProperty(ref field, value); }

    public IReadOnlyList<HistoryEntry> History { get; private set => SetProperty(ref field, value); } = [];

    /// <param name="post">Runs something on the thread of the interface.</param>
    /// <param name="handler">Stands in for the network in tests.</param>
    public AppStore(Launch launch, Action<Action> post, HttpMessageHandler? handler = null) : base(post)
    {
        this.launch = launch;
        this.post = post;
        providerHandler = handler;
        service = new AgenTidyService(launch, handler);
        home = launch.Home;
        changer = launch.Changer();
        apiKeys = new APIKeys(launch);
        guidance = new GuidanceStore(launch);
        personalRules = new PersonalRules(home);
        Reminder = new DailyReminder(launch);
        speed = launch.IsFastDemo ? 0.1 : 1;
        Scenario = launch.IsFastDemo ? DemoScenario.Experienced : null;
        if (!launch.IsFastDemo) UseThisPC();
    }

    // MARK: Derived

    public bool IsDemo => Scenario is not null;
    /// <summary>My Setup only works with sample data so far.</summary>
    public IReadOnlyList<MainSection> VisibleSections => [.. MainSection.Visible.Where(section => IsDemo || section != MainSection.Setup)];
    public IReadOnlyList<RuleFile> RuleFiles => scanned.RuleFiles;
    /// <summary>Everything on this PC that AI can look at.</summary>
    public CheckInput CheckInput { get; private set; } = new([], [], []);
    /// <summary>The groups with something in them.</summary>
    public IReadOnlyList<FindingGroup> Groups => [.. FindingGroup.AllCases.Where(group => FindingsIn(new CheckupTab.Group(group)).Count > 0)];
    public bool CanAskAI => IsDemo || !CheckInput.IsEmpty;

    /// <summary>The agents that know nothing about the user yet.</summary>
    public IReadOnlyList<AITool> ToolsWithoutRules => IsDemo ? FoundTools : [.. FoundTools.Where(tool => !personalRules.Exist(tool))];
    /// <summary>True when no agent has rules about the user, though there may be skills or servers.</summary>
    public bool NeedsFirstRules => FoundTools.Count > 0 && (IsDemo ? !HasSetup : ToolsWithoutRules.Count == FoundTools.Count);

    public bool IsSignedIn => AccountEmail is not null;
    /// <summary>Only the server can tell, so this is never true before signing in.</summary>
    public bool HasSetupInCloud => Cloud?.Latest is not null && !HasRestored;
    public IReadOnlyList<Finding> VisibleFindings => [.. Findings.Where(finding => !finding.NeedsAI || HasRunAICheck)];
    public IReadOnlyList<Finding> OpenFindings => [.. VisibleFindings.Where(finding => StateOf(finding).IsOpen)];
    /// <summary>Without the hints, which are about things that aren't wrong.</summary>
    public IReadOnlyList<Finding> OpenProblems => [.. OpenFindings.Where(finding => !finding.IsHint)];
    public IReadOnlyList<Finding> ClosedFindings => [.. VisibleFindings.Where(finding => !StateOf(finding).IsOpen)];
    public Finding? SelectedFinding => VisibleFindings.FirstOrDefault(finding => finding.Id == SelectedFindingID);

    public int SkippedCount => VisibleFindings.Count(finding => StateOf(finding) is FindingState.Skipped);
    /// <summary>True once there are rules, skills or servers to look at on this PC.</summary>
    public bool HasSetup => IsDemo ? SetupItems.Count > 0 : scanned.RuleFiles.Count + scanned.Skills.Count + scanned.Servers.Count + scanned.Findings.Count > 0;

    /// <summary>Recommendations come from the checkup, or from the questions when there was nothing to check.</summary>
    public IReadOnlyList<CatalogItem> Catalog
    {
        get
        {
            if (Scenario == DemoScenario.Experienced || HasRestored) return SampleCatalog.All;
            List<SetupWork> work = [.. SetupWork.AllCases.Where(one => Answers?.Work.Contains(one) == true)];
            return [.. SampleCatalog.All.Select(item => item with
            {
                Reason = work.Where(one => one.SuggestedItemID == item.Id).Select(one => $"You use your agent for {one.RawValue.ToLowerInvariant()}.").FirstOrDefault(),
                SimilarTo = null
            })];
        }
    }

    public IReadOnlyList<CatalogItem> Picks => [.. Catalog.Where(item => item.Reason is not null).Take(3)];

    private static readonly FindingState open = new FindingState.Open();

    public FindingState StateOf(Finding finding) => States.GetValueOrDefault(finding.Id, open);

    /// <summary>What the agents read now. One problem's fix can be left out, to show what that fix does.</summary>
    public IReadOnlyList<ContextLoad> Loads(string? without = null)
    {
        if (!IsDemo)
        {
            // Counted from the files as they are. Without a fix is as it was before that fix.
            var loads = Pieces?.Loads() ?? [];
            if (without is null || MadeEffect(without) is not { } made) return loads;
            return [.. loads.Applying(made.Changes.Select(change => change with { Tokens = -change.Tokens })).Where(load => load.Tokens > 0)];
        }
        // A sample has no files: as it was at the scan, with every fix made since.
        return History.Where(entry => !entry.IsUndone && (without is null || entry.FindingID != without)).Select(entry => entry.Effect).OfType<ContextEffect>()
            .Aggregate(Baseline, (loads, effect) => loads.Applying(effect.Changes));
    }

    /// <summary>
    /// What fixing a problem did to what the agents read, counted once the fix was made. Null while
    /// the problem is open, and where nothing that is counted changed.
    /// </summary>
    public ContextEffect? MadeEffect(string findingID) =>
        States.GetValueOrDefault(findingID) is not FindingState.Fixed ? null : History.FirstOrDefault(entry => entry.FindingID == findingID && !entry.IsUndone)?.Effect;

    /// <summary>
    /// The numbers as the user gets them. On this PC all of them are estimates. In a sample, a key
    /// stands for a count by the maker of the agent's models.
    /// </summary>
    public IReadOnlyList<ContextLoad> Shown(IReadOnlyList<ContextLoad> loads) => [.. loads.Select(load => IsDemo && AIProvider == load.Tool.Provider ? load : load.Estimated)];

    public ContextEffect Shown(ContextEffect effect) => effect with { Changes = Shown(effect.Changes) };

    public IReadOnlyList<Finding> FindingsIn(CheckupTab tab) => tab is CheckupTab.Group group ? [.. VisibleFindings.Where(finding => finding.Group == group.Value)] : VisibleFindings;

    public int OpenCount(CheckupTab tab) => FindingsIn(tab).Count(finding => StateOf(finding).IsOpen);
    public int OpenCount(AITool tool) => OpenProblems.Count(finding => finding.Tools.Contains(tool));

    public int RuleCount(AITool tool) => RuleFiles.Count(file => file.Agents.Contains(tool));

    public IReadOnlyList<ToolInstall> Installs(AITool tool) => Scenario is { } scenario ? SampleSetup.Installs(tool, scenario) : scanned.Installs.GetValueOrDefault(tool, []);

    public int Count(ScanStep step) =>
        step == ScanStep.Tools ? FoundTools.Count
            : IsDemo ? ItemsOnDisk.Count(item => item.Kind == step.Kind)
            : step switch
            {
                ScanStep.Rules => scanned.RuleFiles.Count,
                ScanStep.Skills => scanned.Skills.Count,
                ScanStep.Mcp => scanned.Servers.Count,
                _ => scanned.Plugins.Values.Sum(plugins => plugins.Count)
            };

    /// <summary>What the mock scan will find: the sample setup the first time, the current one after that.</summary>
    private IReadOnlyList<SetupItem> ItemsOnDisk => Scenario == DemoScenario.Experienced && !HasSetup ? SampleSetup.Experienced : SetupItems;

    // MARK: Demo

    /// <summary>Shows a sample setup, or this PC when there is none.</summary>
    public void Start(DemoScenario? scenario)
    {
        scanTask.Cancel();
        checkTask.Cancel();
        refreshTask.Cancel();
        countTask.Cancel();
        Scanned = new ScanResult();
        seen = new();
        Pieces = null;
        hasBaseline = false;
        AIProblem = null;
        Scenario = scenario;
        Stage = AppStage.Welcome;
        Section = MainSection.Checkup;
        Sheet = null;
        ScanStep = ScanStep.Tools;
        ScanPath = "";
        FoundTools = [];
        Findings = [];
        States = new Dictionary<string, FindingState>();
        CheckupTab = null;
        SelectedFindingID = null;
        AIProvider = null;
        SavedKeys = [];
        IsRunningAICheck = false;
        HasRunAICheck = false;
        NewFromAI = 0;
        AICheckTokens = null;
        Baseline = [];
        NewFindings = new HashSet<string>();
        News = [];
        Answers = null;
        SetupItems = [];
        Installing = new HashSet<string>();
        AccountEmail = null;
        Cloud = null;
        HasRestored = false;
        History = [];
        if (!IsDemo) UseThisPC();
    }

    private void UseThisPC()
    {
        UseAccountHere();
        UpdateKeys();
        History = [.. changer.Load().Select(change => HistoryEntry.Of(change, home))];
    }

    private void UseAccountHere()
    {
        Cloud = service.Email is { } email ? new CloudStore(service, home, service.AccountID(email), launch.Settings, post) : null;
        AccountEmail = service.Email;
    }

    // MARK: Scan

    private static CancellationToken Restart(ref CancellationTokenSource task)
    {
        task.Cancel();
        task = new();
        return task.Token;
    }

    /// <summary>Starts something that goes on by itself. Being stopped is no error.</summary>
    private static async Task Quietly(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Completes when the results are there. Nobody has to wait for that.</summary>
    public Task Scan()
    {
        var stop = Restart(ref scanTask);
        ScanStep = ScanStep.Tools;
        HasFinishedScan = false;
        FoundTools = [];
        CheckupTab = null;
        Stage = AppStage.Scanning;
        return Quietly(async () =>
        {
            if (Scenario is { } scenario)
            {
                await RunScanAsync(scenario.InstalledTools, SampleSetup.ScanPaths, stop);
                return;
            }
            var result = await ScanFilesAsync();
            stop.ThrowIfCancellationRequested();
            UseScan(result);
            await RunScanAsync([.. result.Tools], result.Visited, stop);
        });
    }

    /// <summary>A new scan starts a new checkup: the last one may be about files that have changed.</summary>
    private void UseScan(ScanResult result)
    {
        checkTask.Cancel();
        refreshTask.Cancel();
        Scanned = result;
        Findings = result.Findings;
        States = SkippedBefore.Distinct().ToDictionary(id => id, FindingState (_) => new FindingState.Skipped());
        HasRunAICheck = false;
        IsRunningAICheck = false;
        AIProblem = null;
        var known = new KnownFindings(launch);
        NewFindings = known.New(Findings, isOpen: true);
        known.Save(Findings);
        UpdateNews();
        Pieces = null;
        hasBaseline = false;
        Count();
    }

    private Task<ScanResult> ScanFilesAsync() => Task.Run(() => launch.Scanner().Scan());

    /// <summary>Looks again after a change: lines have moved, and an undone problem is back.</summary>
    private void Refresh()
    {
        var stop = Restart(ref refreshTask);
        lastRefresh = Quietly(async () =>
        {
            var result = await ScanFilesAsync();
            stop.ThrowIfCancellationRequested();
            Scanned = result;
            // Settled problems stay on the list, and so does what AI found.
            List<Finding> fresh = [.. result.Findings], kept = [];
            foreach (var old in Findings)
            {
                var index = fresh.IndexOf(finding => finding.Id == old.Id);
                var now = index < 0 ? null : fresh[index];
                if (index >= 0) fresh.RemoveAt(index);
                if (old.NeedsAI || !StateOf(old).IsOpen) kept.Add(old);
                // What a fix would do stays on screen until it is worked out again.
                else if (now is not null) kept.Add(now with { Options = [.. now.Options.Select(option => option with { Effect = old.Options.FirstOrDefault(option.Shows)?.Effect })] });
            }
            Findings = [.. kept, .. fresh];
            // The user is looking at them, so a reminder would come too late.
            new KnownFindings(launch).Save(result.Findings);
            if (CheckupTab is { } tab && FindingsIn(tab).Count == 0) CloseReview();
            Count();
        });
    }

    private async Task RunScanAsync(IReadOnlyList<AITool> installed, IReadOnlyList<string> paths, CancellationToken stop)
    {
        var index = 0;
        foreach (var step in ScanStep.AllCases)
        {
            ScanStep = step;
            for (var tick = 0; tick < 4; tick++)
            {
                if (paths.Count > 0) ScanPath = paths[index % paths.Count];
                index++;
                await PauseAsync(IsDemo ? 0.26 : 0.12, stop);
                if (step == ScanStep.Tools && tick < installed.Count) FoundTools = [.. FoundTools, installed[tick]];
            }
            // Without tools there is no setup to look for.
            if (installed.Count > 0) continue;
            FinishScan();
            return;
        }
        HasFinishedScan = true;
        // A beat to see everything lit before the results take over.
        await PauseAsync(0.9, stop);
        FinishScan();
    }

    private void FinishScan()
    {
        if (Scenario == DemoScenario.Experienced && Findings.Count == 0)
        {
            Findings = SampleFindings.All;
            SetupItems = SampleSetup.Experienced;
            Baseline = SampleLoads.Experienced;
        }
        Section = MainSection.Checkup;
        // With nothing set up there are no results to show, only a next step.
        Stage = HasSetup ? AppStage.Main : AppStage.Summary;
    }

    public void OpenResults() => Stage = AppStage.Main;

    // MARK: AI check

    private void UpdateKeys()
    {
        SavedKeys = apiKeys.Providers;
        AIProvider = apiKeys.Current;
    }

    /// <summary>Asks the provider whether the key works before it is kept.</summary>
    /// <exception cref="ServiceException"/>
    public async Task AddKeyAsync(string key, APIProvider provider)
    {
        if (!IsDemo)
        {
            try
            {
                await Provider(provider, key).CheckKeyAsync();
            }
            catch (ProviderException error)
            {
                throw new ServiceException(ServiceProblem.Of(error.Problem, provider));
            }
            if (!apiKeys.Save(key, provider)) throw new ServiceException(new ServiceProblem.NoKey(provider));
            UpdateKeys();
        }
        AIProvider = provider;
    }

    public void UseKey(APIProvider provider)
    {
        if (!IsDemo) apiKeys.Use(provider);
        AIProvider = provider;
    }

    public void RemoveKey(APIProvider provider)
    {
        apiKeys.Remove(provider);
        UpdateKeys();
    }

    private ProviderService Provider(APIProvider provider, string key) => new(new ProviderCall(provider, launch.Provider), key, providerHandler);

    /// <summary>Asks AI about what the user agreed to send, and shows what comes back. Completes when that is there.</summary>
    public Task RunAICheck(CheckInput input)
    {
        if (AIProvider is not { } provider) return Task.CompletedTask;
        ShowAICheck();
        var stop = Restart(ref checkTask);
        return Quietly(async () =>
        {
            try
            {
                // As they are now. The scan may be a while ago.
                var clean = await input.CleanedAsync();
                var (problems, tokens) = await AskAsync(provider, clean, stop);
                stop.ThrowIfCancellationRequested();
                FinishAICheck([.. problems.Select(problem => CheckAnswer.Finding(problem, clean, home)).OfType<Finding>()], tokens);
            }
            catch (ServiceException error)
            {
                stop.ThrowIfCancellationRequested();
                IsRunningAICheck = false;
                AIProblem = error.Problem;
            }
        });
    }

    private async Task<(IReadOnlyList<CheckAnswer.Problem> Problems, int? Tokens)> AskAsync(APIProvider provider, CheckInput input, CancellationToken stop)
    {
        if (apiKeys[provider] is not { } key)
        {
            RemoveKey(provider);
            throw new ServiceException(new ServiceProblem.NoKey(provider));
        }
        await RefreshGuidanceAsync();
        var asked = Provider(provider, key);
        try
        {
            return (await asked.CheckAsync(input, guidance.Current, stop), asked.Tokens);
        }
        catch (ProviderException error)
        {
            throw new ServiceException(ServiceProblem.Of(error.Problem, provider));
        }
    }

    private void FinishAICheck(IReadOnlyList<Finding> found, int? tokens)
    {
        List<Finding> own = [.. Findings.Where(finding => !finding.NeedsAI)];
        // The scan may have noticed the same thing already.
        List<Finding> fresh = [.. found.Where(finding => !own.Any(finding.Repeats))];
        IsRunningAICheck = false;
        Findings = [.. own, .. fresh];
        NewFromAI = fresh.Count;
        AICheckTokens = tokens;
        HasRunAICheck = true;
        if (Pieces is { } pieces)
        {
            var stop = Restart(ref countTask);
            _ = Quietly(() => PlanFixesAsync(pieces, stop));
        }
    }

    private void ShowAICheck()
    {
        Sheet = null;
        Section = MainSection.Checkup;
        CheckupTab = null;
        AIProblem = null;
        OpenResults();
        IsRunningAICheck = true;
    }

    public Task RunSampleAICheck()
    {
        ShowAICheck();
        var stop = Restart(ref checkTask);
        return Quietly(async () =>
        {
            await PauseAsync(3.2, stop);
            IsRunningAICheck = false;
            NewFromAI = HasRunAICheck ? 0 : Findings.Count(finding => finding.NeedsAI);
            AICheckTokens = SampleLoads.CheckTokens;
            HasRunAICheck = true;
        });
    }

    // MARK: News

    /// <summary>Asks the server what is new. Only for people who signed in, use their own key or turned reminders on.</summary>
    public async Task RefreshGuidanceAsync()
    {
        await guidance.RefreshAsync(service);
        UpdateNews();
    }

    public bool UsesNetwork => !IsDemo && (IsSignedIn || SavedKeys.Count > 0 || Reminder.IsOn);

    private void UpdateNews()
    {
        if (!IsDemo) News = NewsFilter.Unseen(guidance.Current.AllNews, FoundTools.Count > 0 ? ToolSet.Of(FoundTools) : scanned.Tools, launch.Settings);
    }

    public void Dismiss(Guidance.News item)
    {
        if (!IsDemo) NewsFilter.MarkSeen(item, launch.Settings);
        News = [.. News.Where(other => other.Id != item.Id)];
    }

    // MARK: Reviewing

    public void Review(CheckupTab tab)
    {
        var findings = FindingsIn(tab);
        if (!findings.Any(finding => finding.Id == SelectedFindingID && StateOf(finding).IsOpen))
        {
            SelectedFindingID = (findings.FirstOrDefault(finding => StateOf(finding).IsOpen) ?? findings.FirstOrDefault())?.Id;
        }
        CheckupTab = tab;
    }

    public void CloseReview() => CheckupTab = null;

    /// <summary>Moves the selection up or down the list on screen.</summary>
    public void MoveSelection(int step)
    {
        if (CheckupTab is not { } tab) return;
        var list = FindingsIn(tab);
        var index = list.IndexOf(finding => finding.Id == SelectedFindingID);
        if (index >= 0) SelectedFindingID = list[Math.Clamp(index + step, 0, list.Count - 1)].Id;
    }

    // MARK: Fixing

    public void Apply(FixOption option, Finding finding)
    {
        try
        {
            Change(option, finding);
        }
        catch (ChangeException error)
        {
            ChangeProblem = error.Problem;
        }
    }

    /// <summary>
    /// Makes every fix the user agreed to. One that no longer fits stays on the list, and the others go ahead.
    /// The sheet can stay to show how it turned out, unless nothing could be done. What went wrong is then
    /// for the sheet to say.
    /// </summary>
    public ChangeProblem? Fix(IReadOnlyList<(Finding Finding, FixOption Option)> choices, bool closingSheet = true)
    {
        List<ChangeProblem> problems = [];
        foreach (var (finding, option) in choices)
        {
            try
            {
                Change(option, finding);
            }
            catch (ChangeException error)
            {
                problems.Add(error.Problem);
            }
        }
        var problem = problems.Count == 0 ? null : choices.Count == 1 ? problems[0] : new ChangeProblem.SomeLeft(problems.Count, choices.Count, problems[0]);
        var staysOpen = !closingSheet && problems.Count < choices.Count;
        if (!staysOpen)
        {
            Sheet = null;
            if (problem is not null) ChangeProblem = problem;
        }
        if (CheckupTab is not null) SelectNextOpenFinding();
        return staysOpen ? problem : null;
    }

    /// <summary>Changes the files on this PC, or only the picture of them in a sample.</summary>
    private void Change(FixOption option, Finding finding)
    {
        var title = $"Fixed “{finding.Title}”";
        if (IsDemo)
        {
            Record(title, [.. option.Changes.Select(change => change.Path)], new HistoryAction.Finding(finding.Id), option.Effect);
        }
        else
        {
            Make(option.Actions, title, finding.Id, option.Effect);
        }
        SetState(finding.Id, new FindingState.Fixed(option.Id));
    }

    /// <summary>Changes the files, and notes what that did to what the agents read.</summary>
    /// <exception cref="ChangeException"/>
    private void Make(IReadOnlyList<FileAction> actions, string title, string findingID, ContextEffect? planned = null)
    {
        var change = changer.Apply(actions, title, findingID);
        // Counted again from the files, to stand next to what was planned.
        var effect = Recount(actions.Select(action => action.Place).OfType<string>()) is { } counted ? ContextEffect.Of(actions, counted.Before, counted.Now, [Counted]) : null;
        if (effect is not null || planned is not null)
        {
            change = change with { Effect = effect, Planned = planned };
            changer.Note(change);
        }
        History = [HistoryEntry.Of(change, home), .. History];
        Refresh();
    }

    // MARK: What the agents read

    /// <summary>This PC's home folder, with what was seen of its files before.</summary>
    private HomeFolder Counted => home.Seeing(seen);

    /// <summary>
    /// Counts what the agents read, then what every open fix would do to that. Called when all the
    /// files have just been looked at again, so nothing that was seen of them before is used.
    /// </summary>
    private void Count()
    {
        var stop = Restart(ref countTask);
        seen = new();
        var counted = Counted;
        var scan = scanned;
        _ = Quietly(async () =>
        {
            var pieces = await Task.Run(() => launch.Counter(counted, scan).Pieces());
            stop.ThrowIfCancellationRequested();
            Pieces = pieces;
            if (!hasBaseline)
            {
                Baseline = pieces.Loads();
                hasBaseline = true;
            }
            await PlanFixesAsync(pieces, stop);
        });
    }

    /// <summary>Works out what each fix that is still open would do to what the agents read.</summary>
    private async Task PlanFixesAsync(IReadOnlyList<LoadPiece> pieces, CancellationToken stop)
    {
        var counted = Counted;
        var scan = scanned;
        List<(string Finding, FixOption Option)> open = [.. Findings.Where(finding => StateOf(finding).IsOpen).SelectMany(finding => finding.Options.Select(option => (finding.Id, option)))];
        var effects = await Task.Run(() =>
        {
            var counter = launch.Counter(counted, scan);
            return open.Select(planned => counter.Effect(planned.Option.Actions, pieces)).ToList();
        });
        stop.ThrowIfCancellationRequested();
        List<Finding> findings = [.. Findings];
        var hasNews = false;
        for (var index = 0; index < open.Count; index++)
        {
            var (id, planned) = open[index];
            var at = findings.FindIndex(finding => finding.Id == id);
            if (at < 0) continue;
            // The same fix as when this began, and not one a later look at the files brought.
            var position = findings[at].Options.IndexOf(option => option.Id == planned.Id && ReferenceEquals(option.Changes, planned.Changes));
            if (position < 0 || Equals(findings[at].Options[position].Effect, effects[index])) continue;
            findings[at] = findings[at] with { Options = [.. findings[at].Options.Select((option, order) => order == position ? option with { Effect = effects[index] } : option)] };
            hasNews = true;
        }
        if (hasNews) Findings = findings;
    }

    /// <summary>
    /// Counts again once files have changed at these places, looking at nothing else anew. Returns what
    /// the agents read before and what they read now. Null when it hadn't been counted before.
    /// </summary>
    private (IReadOnlyList<LoadPiece> Before, IReadOnlyList<LoadPiece> Now)? Recount(IEnumerable<string> urls)
    {
        // What is being worked out right now is about the files as they were.
        countTask.Cancel();
        var counted = Counted.Forgetting(urls);
        seen = counted.Seen ?? seen;
        if (Pieces is not { } before) return null;
        var now = launch.Counter(counted, scanned).Pieces();
        Pieces = now;
        return (before, now);
    }

    /// <summary>
    /// What several fixes would do, made one after the other: each one's share, and all of them
    /// together. One can change what another does, so they are counted in that order and not added up.
    /// </summary>
    public async Task<(IReadOnlyList<ContextEffect?> Each, ContextEffect? Joint)> EffectsAsync(IReadOnlyList<FixOption> options)
    {
        if (IsDemo || Pieces is not { } pieces)
        {
            IReadOnlyList<ContextEffect?> each = [.. options.Select(option => option.Effect)];
            return (each, ContextEffect.Joining([.. each.OfType<ContextEffect>()]));
        }
        var counted = Counted;
        var scan = scanned;
        IReadOnlyList<IReadOnlyList<FileAction>> changes = [.. options.Select(option => option.Actions)];
        return await Task.Run(() => launch.Counter(counted, scan).Effects(changes, pieces));
    }

    private void SetState(string id, FindingState state) => States = new Dictionary<string, FindingState>(States) { [id] = state };

    public void Skip(Finding finding)
    {
        SetState(finding.Id, new FindingState.Skipped());
        // What AI says differs each time, so there is nothing to remember it by.
        if (!IsDemo && !finding.NeedsAI) SkippedBefore = [.. SkippedBefore, finding.Id];
        SelectNextOpenFinding();
    }

    public void Reopen(Finding finding)
    {
        if (StateOf(finding) is not FindingState.Skipped && History.FirstOrDefault(entry => entry.FindingID == finding.Id && !entry.IsUndone) is { } entry)
        {
            Undo(entry);
            return;
        }
        SetState(finding.Id, open);
        if (!IsDemo) SkippedBefore = [.. SkippedBefore.Where(id => id != finding.Id)];
    }

    internal static string SkippedKey(HomeFolder home) => $"skipped {home.Url}";

    /// <summary>What the user doesn't want to fix, so the next scan doesn't bring it up again.</summary>
    private IReadOnlyList<string> SkippedBefore
    {
        get => launch.Settings.Texts(SkippedKey(home)) ?? [];
        set => launch.Settings.Set(SkippedKey(home), value.Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Moves down the list from the current row, then wraps to the top. Goes on to the next group when
    /// this one is finished, and back to the overview when everything is.
    /// </summary>
    public void SelectNextOpenFinding()
    {
        if (CheckupTab is not { } tab || OpenFindings.FirstOrDefault() is not { } fallback)
        {
            CloseReview();
            return;
        }
        var list = FindingsIn(tab);
        var position = Math.Max(list.IndexOf(finding => finding.Id == SelectedFindingID), 0);
        var next = list.Skip(position).Concat(list).FirstOrDefault(finding => StateOf(finding).IsOpen);
        SelectedFindingID = (next ?? fallback).Id;
        if (next is null) CheckupTab = new CheckupTab.Group(fallback.Group);
    }

    // MARK: Library

    public ToolSet InstalledTools(CatalogItem item) => SetupItems.FirstOrDefault(other => other.Id == item.Id)?.Enabled ?? [];

    /// <summary>Installs straight away when nothing runs on the computer, otherwise asks first.</summary>
    public void RequestInstall(CatalogItem item)
    {
        if (item.Runs.Count == 0) _ = Install(item, ToolSet.Of(item.Tools).Shared(ToolSet.Of(FoundTools))); else Sheet = new AppSheet.ForCatalogItem(item);
    }

    public Task Install(CatalogItem item, ToolSet tools)
    {
        if (tools.IsEmpty || Installing.Contains(item.Id)) return Task.CompletedTask;
        Sheet = null;
        Installing = Installing.Append(item.Id).ToHashSet();
        return Quietly(async () =>
        {
            await PauseAsync(1.1, CancellationToken.None);
            Installing = Installing.Where(id => id != item.Id).ToHashSet();
            SetupItems = [.. SetupItems.Where(other => other.Id != item.Id), new SetupItem(item.Id, item.Name, item.Kind, $"From Discover, by {item.Publisher}", item.Tools, tools)];
            Record($"Installed {item.Name}", [tools.Select(tool => tool.Name).Listed()], new HistoryAction.Install(item.Id));
        });
    }

    public void Uninstall(CatalogItem item)
    {
        if (History.FirstOrDefault(entry => entry.Action == new HistoryAction.Install(item.Id) && !entry.IsUndone) is { } entry) Undo(entry);
        else SetupItems = [.. SetupItems.Where(other => other.Id != item.Id)];
        Sheet = null;
    }

    public bool IsOn(string itemID, AITool tool) => SetupItems.FirstOrDefault(item => item.Id == itemID)?.Enabled.Contains(tool) ?? false;

    public void SetOn(string itemID, AITool tool, bool isOn)
    {
        if (SetupItems.FirstOrDefault(item => item.Id == itemID) is not { } item || item.Enabled.Contains(tool) == isOn) return;
        SetTool(itemID, tool, isOn);
        Record(isOn ? $"Added {item.Name} to {tool.Name}" : $"Turned off {item.Name} in {tool.Name}", [item.Location], new HistoryAction.Toggle(itemID, tool, !isOn));
    }

    private void SetTool(string itemID, AITool tool, bool isOn) =>
        SetupItems = [.. SetupItems.Select(item => item.Id != itemID ? item : item with { Enabled = isOn ? item.Enabled.With([tool]) : item.Enabled.Without([tool]) })];

    // MARK: First setup

    public void OpenFirstSetup() => Stage = AppStage.FirstSetup;

    public void SkipFirstSetup()
    {
        Section = MainSection.Checkup;
        OpenResults();
    }

    public Task SaveFirstSetup(FirstSetupAnswers answers, ToolSet tools)
    {
        if (!IsDemo) return WriteFirstRulesAsync(answers.RulesText + "\n", tools);
        Answers = answers;
        SetupItems =
        [
            new SetupItem("personal-rules", "Personal rules", AssetKind.Rules, "Made from your answers", AITool.AllCases, tools),
            .. SetupItems.Where(item => item.Id != "personal-rules")
        ];
        Record("Created your rules", [.. tools.Select(tool => tool.Name)], new HistoryAction.FirstSetup());
        Section = MainSection.ShowsDiscover ? MainSection.Discover : MainSection.Setup;
        OpenResults();
        return Task.CompletedTask;
    }

    private async Task WriteFirstRulesAsync(string text, ToolSet tools)
    {
        try
        {
            Make(personalRules.Actions(text, tools), "Wrote your first rules", SavedChange.FirstSetup);
        }
        catch (ChangeException error)
        {
            ChangeProblem = error.Problem;
            return;
        }
        Section = MainSection.Checkup;
        // The results page would say there is nothing here.
        await lastRefresh;
        OpenResults();
    }

    // MARK: Account

    /// <exception cref="ServiceException"/>
    public Task SendCodeAsync(string email) => IsDemo ? Task.CompletedTask : service.SendCodeAsync(email);

    /// <exception cref="ServiceException"/>
    public async Task SignInAsync(string email, string code)
    {
        if (Scenario is { } scenario)
        {
            Cloud = new CloudStore(new SampleBackupService(scenario, speed), SampleBackup.Home, null, null, post);
            AccountEmail = email;
        }
        else
        {
            await service.SignInAsync(email, code);
            UseAccountHere();
        }
        if (Cloud is { } cloud) await cloud.LoadAsync();
        // Someone with an empty PC signs in to get the setup back.
        if (Stage == AppStage.Summary && HasSetupInCloud) Sheet = new AppSheet.Restore(null);
    }

    public void SignOut()
    {
        if (!IsDemo) service.SignOut();
        ForgetAccount();
    }

    private void ForgetAccount()
    {
        AccountEmail = null;
        Cloud = null;
    }

    // MARK: Backup

    /// <summary>Looks at the account again, and asks about a computer that wants to be let in.</summary>
    public async Task CheckCloudAsync()
    {
        if (Cloud is not { } cloud) return;
        await cloud.LoadAsync();
        if (cloud != Cloud) return;
        if (cloud.Problem is ServiceProblem.SignedOut && !IsDemo)
        {
            ForgetAccount();
            return;
        }
        if (Sheet is null && Stage == AppStage.Main && cloud.NewRequest is { } request) Sheet = new AppSheet.Approve(request);
    }

    public Task PrepareBackupAsync() => Cloud?.PrepareAsync(scanned) ?? Task.CompletedTask;

    public async Task BackUpAsync()
    {
        if (Cloud is not { } cloud) return;
        // As it is now. The scan may be a while ago.
        await cloud.BackUpAsync(IsDemo ? SampleBackup.Scan : await ScanFilesAsync());
        if (cloud.RecoveryCode is not null) Sheet = new AppSheet.RecoveryCode();
    }

    /// <exception cref="ServiceException"/>
    public async Task<RestorePlan> RestorePlanAsync(BackupStatus.Saved backup)
    {
        if (Cloud is not { } cloud) throw new ServiceException(new ServiceProblem.SignedOut());
        return await cloud.PlanAsync(backup.Id, IsDemo ? SampleBackup.Scan : await ScanFilesAsync());
    }

    /// <summary>Brings over what the user chose. Returns what is left for them to do.</summary>
    /// <param name="chosen">IDs of entries.</param>
    /// <param name="keys">For each entry, the keys that were typed in.</param>
    /// <exception cref="ChangeException"/>
    public IReadOnlyList<RestoreTodo> Restore(
        RestorePlan plan, IReadOnlySet<string> chosen, IReadOnlyDictionary<string, Dictionary<string, string>> keys, BackupStatus.Saved backup)
    {
        var title = $"Restored from {backup.Device}";
        if (IsDemo)
        {
            if (FoundTools.Count == 0) FoundTools = [AITool.Claude, AITool.Codex];
            SetupItems = SampleSetup.Experienced;
            HasRestored = true;
            Record(title, [$"{chosen.Count} items"], new HistoryAction.Restore());
            return plan.Todos(chosen, keys, _ => false);
        }
        var actions = plan.Actions(chosen, keys, home);
        if (actions.Count > 0) Make(actions, title, SavedChange.Restore);
        var programs = launch.Scanner().Programs;
        return plan.Todos(chosen, keys, command => programs.IsMissing(command) == true);
    }

    public void FinishRestore()
    {
        Sheet = null;
        Section = IsDemo ? MainSection.Setup : MainSection.Checkup;
        OpenResults();
    }

    // MARK: History

    public void Undo(HistoryEntry entry)
    {
        var index = History.IndexOf(other => other.Id == entry.Id);
        if (index < 0 || History[index].IsUndone) return;
        if (entry.Action is HistoryAction.Files files)
        {
            try
            {
                var undone = changer.Undo(files.Change);
                Recount(undone.Steps.Select(step => step.Url).Where(url => url.Length > 0));
                Replace(index, HistoryEntry.Of(undone, home));
                SetState(undone.FindingID, open);
                Refresh();
            }
            catch (ChangeException error)
            {
                ChangeProblem = error.Problem;
            }
            return;
        }
        Replace(index, History[index] with { IsUndone = true });
        switch (entry.Action)
        {
            case HistoryAction.Finding finding: SetState(finding.Id, open); break;
            case HistoryAction.Install install: SetupItems = [.. SetupItems.Where(item => item.Id != install.Id)]; break;
            case HistoryAction.Toggle toggle: SetTool(toggle.ItemID, toggle.Tool, toggle.WasOn); break;
            case HistoryAction.FirstSetup: SetupItems = [.. SetupItems.Where(item => item.Id != "personal-rules")]; break;
            case HistoryAction.Restore:
                SetupItems = [];
                HasRestored = false;
                break;
        }
    }

    private void Replace(int index, HistoryEntry entry) => History = [.. History.Select((other, at) => at == index ? entry : other)];

    private void Record(string title, IReadOnlyList<string> files, HistoryAction action, ContextEffect? effect = null) =>
        History = [new HistoryEntry(DateTimeOffset.Now, title, files, action) { Effect = effect, Planned = effect is null ? null : Shown(effect) }, .. History];

    private Task PauseAsync(double seconds, CancellationToken stop) => Task.Delay(TimeSpan.FromSeconds(seconds * speed), stop);
}
