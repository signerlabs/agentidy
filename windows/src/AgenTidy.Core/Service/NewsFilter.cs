namespace AgenTidy.Core;

/// <summary>Picks the news that matters to this user: about their agents, recent, and not seen yet.</summary>
public static class NewsFilter
{
    private const string Seen = "seen news";
    private const int Days = 30;

    public static IReadOnlyList<Guidance.News> Unseen(IEnumerable<Guidance.News> news, ToolSet tools, SettingsFile settings, DateTimeOffset? now = null)
    {
        var seen = settings.Texts(Seen) ?? [];
        return [.. news.Where(item => !seen.Contains(item.Id) && item.Day is { } day && item.Agents.Overlaps(tools) && (now ?? DateTimeOffset.UtcNow) - day < TimeSpan.FromDays(Days))];
    }

    public static void MarkSeen(Guidance.News item, SettingsFile settings) => settings.Set(Seen, (settings.Texts(Seen) ?? []).Append(item.Id));
}
