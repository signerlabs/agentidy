using System.Security.Cryptography;

namespace AgenTidy.Core;

public enum BackupFreshness { Never, Changed, Current }

/// <summary>The backups of the account that is signed in, and what this PC may do with them.</summary>
public sealed class CloudStore : Observed
{
    private readonly IBackupService service;
    private readonly HomeFolder home;
    private readonly SettingsFile? settings;
    private readonly string? markKey;
    private readonly bool isSample;

    /// <summary>`account` tells apart what this PC remembers for each one. Without it nothing is remembered, and the backup is a sample.</summary>
    public CloudStore(IBackupService service, HomeFolder home, string? account, SettingsFile? settings, Action<Action> post) : base(post)
    {
        this.service = service;
        this.home = home;
        this.settings = settings;
        isSample = account is null;
        markKey = account is null ? null : $"backup {account} {home.Url}";
        mark = markKey is null ? null : settings?.Text(markKey);
    }

    /// <summary>Null until the server has answered.</summary>
    public BackupStatus? Status { get; private set => SetProperty(ref field, value); }
    public ServiceProblem? Problem { get; set => SetProperty(ref field, value); }
    public bool IsBackingUp { get; private set => SetProperty(ref field, value); }
    /// <summary>Shown once, right after it was made.</summary>
    public string? RecoveryCode { get; set => SetProperty(ref field, value); }
    /// <summary>What a backup would hold right now.</summary>
    public Backup? Draft { get; private set => SetProperty(ref field, value); }
    /// <summary>Requests the user has seen, so opening the app again doesn't ask twice.</summary>
    public IReadOnlySet<string> SeenRequests { get; private set => SetProperty(ref field, value); } = new HashSet<string>();

    /// <summary>What the last backup from this PC looked like.</summary>
    private string? mark;

    private void Remember(string? value)
    {
        mark = value;
        if (markKey is not null) settings?.Set(markKey, value);
        OnPropertyChanged(nameof(Freshness));
    }

    // MARK: Derived

    public BackupStatus.Saved? Latest => Status?.Latest;
    public bool IsApproved => Status?.Device == BackupStatus.Standing.Approved;
    /// <summary>True when this PC has to be let in before it gets anything.</summary>
    public bool NeedsApproval => Status?.NeedsApproval == true;
    public IReadOnlyList<BackupStatus.Request> Waiting => Status?.Waiting ?? [];
    /// <summary>The next computer to ask the user about.</summary>
    public BackupStatus.Request? NewRequest => Waiting.FirstOrDefault(request => !SeenRequests.Contains(request.Id));

    /// <summary>Compares what is here with the last backup from this PC.</summary>
    public BackupFreshness Freshness =>
        mark is null || Status?.Backups.Any(backup => backup.IsThisDevice) != true ? BackupFreshness.Never
            : Draft is { } draft && Mark(draft) == mark ? BackupFreshness.Current : BackupFreshness.Changed;

    private static string Mark(Backup backup) => Convert.ToHexStringLower(SHA256.HashData(backup.Data));

    // MARK: Loading

    public Task LoadAsync() => TryAsync(async () =>
    {
        Status = await service.BackupStatusAsync();
        Problem = null;
    });

    /// <summary>Works out what would be backed up.</summary>
    public async Task PrepareAsync(ScanResult scan) => Draft = isSample ? SampleBackup.Backup : await Task.Run(() => new BackupMaker(home, scan).Backup());

    private async Task TryAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (ServiceException error)
        {
            Problem = error.Problem;
        }
    }

    // MARK: Backing up

    public async Task BackUpAsync(ScanResult scan)
    {
        if (IsBackingUp) return;
        IsBackingUp = true;
        try
        {
            await PrepareAsync(scan);
            if (Draft is not { } draft) return;
            await TryAsync(async () =>
            {
                var isFirst = Status is not { Devices.Count: > 0 };
                // The answer with the code may have been lost on an earlier try.
                var code = await service.SaveAsync(draft.Data) ?? (isFirst ? await service.NewRecoveryCodeAsync() : null);
                Remember(Mark(draft));
                await LoadAsync();
                RecoveryCode = code;
            });
        }
        finally
        {
            IsBackingUp = false;
        }
    }

    public Task MakeRecoveryCodeAsync() => TryAsync(async () => RecoveryCode = await service.NewRecoveryCodeAsync());

    public Task DeleteEverythingAsync() => TryAsync(async () =>
    {
        await service.DeleteBackupsAsync();
        Remember(null);
        await LoadAsync();
    });

    // MARK: Computers

    public async Task AnswerAsync(BackupStatus.Request request, bool allow)
    {
        PutOff(request);
        try
        {
            await service.AnswerAsync(request.Id, allow);
        }
        catch (ServiceException error)
        {
            if (error.Problem is not ServiceProblem.NotFound) Problem = error.Problem;
        }
        await LoadAsync();
    }

    public void PutOff(BackupStatus.Request request) => SeenRequests = SeenRequests.Append(request.Id).ToHashSet();

    public Task RemoveAsync(BackupStatus.Computer computer) => TryAsync(async () =>
    {
        await service.RemoveDeviceAsync(computer.Id);
        await LoadAsync();
    });

    // MARK: Restoring

    /// <exception cref="ServiceException"/>
    public async Task AskForApprovalAsync()
    {
        await service.AskForApprovalAsync();
        await LoadAsync();
    }

    /// <exception cref="ServiceException"/>
    public async Task RecoverAsync(string code)
    {
        await service.RecoverAsync(code);
        await LoadAsync();
    }

    /// <exception cref="ServiceException"/>
    public async Task<RestorePlan> PlanAsync(string id, ScanResult scan)
    {
        var backup = await service.BackupAsync(id);
        return await Task.Run(() => new RestorePlan(backup, home, scan));
    }
}
