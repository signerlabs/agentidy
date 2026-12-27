namespace AgenTidy.Core;

/// <summary>What happens once a day while the app is closed. Reads, and changes nothing but its own notes.</summary>
public static class DailyCheck
{
    private const string Told = "news in notifications";

    public static async Task RunAsync(Launch launch, INotifier notifier)
    {
        if (!notifier.IsAllowed) return;
        if (await MessageAsync(launch) is var (title, body)) notifier.Show(title, body);
    }

    /// <summary>Null when there is nothing worth an interruption.</summary>
    public static async Task<(string Title, string Body)?> MessageAsync(Launch launch, AgenTidyService? service = null)
    {
        var scan = await Task.Run(() => launch.Scanner().Scan());
        var known = new KnownFindings(launch);
        var skipped = launch.Settings.Texts(AppStore.SkippedKey(launch.Home)) ?? [];
        // Hints can wait until the user is here.
        var fresh = known.New(scan.Findings.Where(finding => !finding.IsHint)).Except(skipped).ToHashSet();
        List<Finding> problems = [.. scan.Findings.Where(finding => fresh.Contains(finding.Id))];

        var guidance = new GuidanceStore(launch);
        await guidance.RefreshAsync(service ?? new AgenTidyService(launch));
        var before = launch.Settings.Texts(Told) ?? [];
        List<Guidance.News> news = [.. NewsFilter.Unseen(guidance.Current.AllNews, scan.Tools, launch.Settings).Where(item => !before.Contains(item.Id))];

        // Said once. The app still shows them as new.
        if (problems.Count > 0) known.Add(problems);
        launch.Settings.Set(Told, before.Union(news.Select(item => item.Id)).Order(StringComparer.Ordinal));

        if (problems.Count > 0) return (problems.Count == 1 ? "1 new thing to fix" : $"{problems.Count} new things to fix", problems[0].Title);
        return news.Count > 0 ? (news[0].Title, news[0].Summary) : null;
    }
}
