namespace AgenTidy.Core;

/// <summary>
/// Keeps backups of a setup for one account, and decides which computers get them.
/// Everything here may throw a <see cref="ServiceException"/>.
/// </summary>
public interface IBackupService
{
    /// <summary>What other computers see when this one asks for the setup.</summary>
    string DeviceName { get; }

    Task<BackupStatus> BackupStatusAsync();
    /// <summary>The first backup of an account also brings its recovery code, which is never shown again.</summary>
    Task<string?> SaveAsync(byte[] backup);
    Task<Backup> BackupAsync(string id);
    Task DeleteBackupsAsync();
    Task AskForApprovalAsync();
    Task AnswerAsync(string request, bool allow);
    Task RemoveDeviceAsync(string id);
    Task RecoverAsync(string code);
    Task<string> NewRecoveryCodeAsync();
}
