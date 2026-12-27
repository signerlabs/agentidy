namespace AgenTidy.Core;

/// <summary>Remembers which problems the last scan saw, so new ones stand out.</summary>
public sealed class KnownFindings(Launch launch)
{
    private readonly string key = $"known {launch.Home.Url}";
    /// <summary>The ones only a notification has mentioned so far.</summary>
    private readonly string toldKey = $"told {launch.Home.Url}";

    /// <summary>None after the very first scan, when everything would be new. `isOpen` is true when the user is looking.</summary>
    public IReadOnlySet<string> New(IEnumerable<Finding> findings, bool isOpen = false)
    {
        if (launch.Settings.Texts(key) is not { } known) return new HashSet<string>();
        var fresh = findings.Select(finding => finding.Id).ToHashSet();
        fresh.ExceptWith(known);
        if (!isOpen) fresh.ExceptWith(launch.Settings.Texts(toldKey) ?? []);
        return fresh;
    }

    public void Save(IEnumerable<Finding> findings)
    {
        launch.Settings.Set(key, findings.Select(finding => finding.Id).Order(StringComparer.Ordinal));
        launch.Settings.Set(toldKey, (IEnumerable<string>?)null);
    }

    public void Add(IEnumerable<Finding> findings) =>
        launch.Settings.Set(toldKey, (launch.Settings.Texts(toldKey) ?? []).Union(findings.Select(finding => finding.Id)).Order(StringComparer.Ordinal));
}
