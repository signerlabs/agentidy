namespace AgenTidy.Core;

/// <summary>What the server has for this account, and what this PC may do with it.</summary>
/// <param name="NeedsApproval">True when another computer has to agree before this one gets anything.</param>
/// <param name="Backups">Newest first.</param>
public sealed record BackupStatus(
    BackupStatus.Standing Device, bool NeedsApproval, IReadOnlyList<BackupStatus.Saved> Backups,
    IReadOnlyList<BackupStatus.Computer> Devices, IReadOnlyList<BackupStatus.Request> Waiting)
{
    public enum Standing { Approved, Waiting, Unknown }

    /// <param name="CreatedAt">Seconds since 1970, like every time from the server.</param>
    public sealed record Saved(string Id, double CreatedAt, string Device, bool IsThisDevice, IReadOnlyDictionary<string, int> Counts)
    {
        public DateTimeOffset Date => CreatedAt.AsDate();

        /// <summary>Such as "3 rules, 12 skills, and 1 plugin".</summary>
        public string Contents => AssetKind.AllCases.Select(kind => (Kind: kind, Count: Counts.GetValueOrDefault(kind.RawValue))).Where(part => part.Count > 0).Select(part =>
        {
            var (kind, count) = part;
            var name = kind switch
            {
                AssetKind.Rules => count == 1 ? "rule" : "rules",
                AssetKind.Mcp => count == 1 ? "MCP server" : "MCP servers",
                _ => (count == 1 ? kind.Name : kind.PluralName).ToLowerInvariant()
            };
            return $"{count} {name}";
        }).Listed();
    }

    public sealed record Computer(string Id, string Name, bool IsCurrent, double? LastBackupAt);

    public sealed record Request(string Id, string Name, double AskedAt);

    public Saved? Latest => Backups.Count > 0 ? Backups[0] : null;

    /// <exception cref="FormatException">It isn't what the server says.</exception>
    internal static BackupStatus Read(JsonTable table) => new(
        table.Need<string>("device") switch { "approved" => Standing.Approved, "waiting" => Standing.Waiting, "unknown" => Standing.Unknown, _ => throw new FormatException() },
        table.Need<bool>("needsApproval"),
        [.. table.NeedList<JsonTable>("backups").Select(one => new Saved(
            one.Need<string>("id"), one.NeedNumber("createdAt"), one.Need<string>("device"), one.Need<bool>("isThisDevice"),
            one.Need<JsonTable>("counts").Keys.ToDictionary(key => key, one.Need<JsonTable>("counts").NeedWhole)))],
        [.. table.NeedList<JsonTable>("devices").Select(one => new Computer(one.Need<string>("id"), one.Need<string>("name"), one.Need<bool>("isCurrent"), one.Number("lastBackupAt")))],
        [.. table.NeedList<JsonTable>("waiting").Select(one => new Request(one.Need<string>("id"), one.Need<string>("name"), one.NeedNumber("askedAt")))]);
}

public static class ServerTime
{
    /// <summary>The server counts in seconds since 1970.</summary>
    public static DateTimeOffset AsDate(this double seconds) => DateTimeOffset.UnixEpoch.AddSeconds(seconds);
}
