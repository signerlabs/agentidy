namespace AgenTidy.Core;

/// <summary>Stands in for the server when the app shows sample data.</summary>
public sealed class SampleBackupService : IBackupService
{
    public string DeviceName => "This PC";

    private readonly double speed;
    private BackupStatus.Standing standing = BackupStatus.Standing.Unknown;
    private readonly List<BackupStatus.Saved> backups = [];
    private readonly List<BackupStatus.Computer> devices = [];
    private readonly List<BackupStatus.Request> waiting = [];
    private int looks;

    public SampleBackupService(DemoScenario scenario, double speed)
    {
        this.speed = speed;
        if (scenario != DemoScenario.NewPC) return;
        var yesterday = Now - 90_000;
        backups.Add(Saved("studio", "Studio PC", yesterday));
        devices.Add(new("studio", "Studio PC", false, yesterday));
    }

    private static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    private static BackupStatus.Saved Saved(string id, string device, double date, bool isThisDevice = false) =>
        new(id, date, device, isThisDevice, SampleBackup.Backup.Items.GroupBy(item => item.Kind.RawValue).ToDictionary(group => group.Key, group => group.Count()));

    public async Task<BackupStatus> BackupStatusAsync()
    {
        await PauseAsync(0.4);
        if (standing == BackupStatus.Standing.Waiting && ++looks > 2) Approve();
        var isApproved = standing == BackupStatus.Standing.Approved;
        return new(standing, devices.Count > 0 && !isApproved, [.. backups], isApproved ? [.. devices] : [], isApproved ? [.. waiting] : []);
    }

    public async Task<string?> SaveAsync(byte[] backup)
    {
        await PauseAsync(1.2);
        var isFirst = devices.Count == 0;
        Approve();
        backups.Insert(0, Saved(Guid.NewGuid().ToString(), DeviceName, Now, true));
        if (!isFirst) return null;
        // So there is something to approve.
        waiting.Clear();
        waiting.Add(new("air", "MacBook Air", Now));
        return SampleBackup.RecoveryCode;
    }

    public async Task<Backup> BackupAsync(string id)
    {
        await PauseAsync(0.5);
        return SampleBackup.Backup;
    }

    public Task DeleteBackupsAsync()
    {
        backups.Clear();
        devices.Clear();
        waiting.Clear();
        standing = BackupStatus.Standing.Unknown;
        return Task.CompletedTask;
    }

    public Task AskForApprovalAsync()
    {
        if (standing != BackupStatus.Standing.Approved) standing = BackupStatus.Standing.Waiting;
        return Task.CompletedTask;
    }

    public Task AnswerAsync(string request, bool allow)
    {
        if (waiting.FirstOrDefault(one => one.Id == request) is { } asked)
        {
            waiting.Remove(asked);
            if (allow) devices.Add(new(asked.Id, asked.Name, false, null));
        }
        return Task.CompletedTask;
    }

    public Task RemoveDeviceAsync(string id)
    {
        devices.RemoveAll(device => device.Id == id);
        return Task.CompletedTask;
    }

    public Task RecoverAsync(string code)
    {
        Approve();
        return Task.CompletedTask;
    }

    public Task<string> NewRecoveryCodeAsync() => Task.FromResult(SampleBackup.RecoveryCode);

    private void Approve()
    {
        if (standing == BackupStatus.Standing.Approved) return;
        standing = BackupStatus.Standing.Approved;
        devices.Insert(0, new("this", DeviceName, true, null));
    }

    private Task PauseAsync(double seconds) => Task.Delay(TimeSpan.FromSeconds(seconds * speed));
}
