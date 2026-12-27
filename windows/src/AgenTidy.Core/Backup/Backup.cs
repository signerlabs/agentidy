using System.Text;

namespace AgenTidy.Core;

/// <summary>A setup as it is kept in the cloud. One computer makes it, another one reads it, on Windows or on a Mac.</summary>
/// <param name="Home">The home folder it came from, with forward slashes, for the paths that rules mention.</param>
public sealed record Backup(string Home, IReadOnlyList<BackupItem> Items)
{
    /// <summary>Stands for the home folder in settings, which has another name on another PC.</summary>
    public const string HomeMark = "{{home}}";

    public const int Version = 1;

    public byte[] Data => Encoding.UTF8.GetBytes(Json.Write(new JsonTable { ["home"] = Home, ["items"] = new JsonList(Items.Select(item => item.Table)), ["version"] = (long)Version }));

    /// <exception cref="FormatException"/>
    public static Backup Read(JsonTable table) => new(table.Need<string>("home"), [.. table.NeedList<JsonTable>("items").Select(BackupItem.Read)]);
}
