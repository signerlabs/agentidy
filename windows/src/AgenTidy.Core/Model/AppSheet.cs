namespace AgenTidy.Core;

public abstract record AppSheet
{
    private AppSheet() { }

    public sealed record AISetup : AppSheet;
    public sealed record SignIn : AppSheet;
    public sealed record Account : AppSheet;
    public sealed record FixAll : AppSheet;
    public sealed record ForCatalogItem(CatalogItem Item) : AppSheet;
    /// <summary>Shows what a first backup holds before anything is sent.</summary>
    public sealed record BackUp : AppSheet;
    public sealed record RecoveryCode : AppSheet;
    /// <summary>Null for the newest backup.</summary>
    public sealed record Restore(BackupStatus.Saved? Backup) : AppSheet;
    /// <summary>Another computer wants to be let in.</summary>
    public sealed record Approve(BackupStatus.Request Request) : AppSheet;

    public string Id => this switch
    {
        ForCatalogItem sheet => $"item.{sheet.Item.Id}",
        Restore sheet => $"restore.{sheet.Backup?.Id ?? "newest"}",
        Approve sheet => $"approve.{sheet.Request.Id}",
        _ => GetType().Name
    };
}
